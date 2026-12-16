namespace Vex.Modules.Workspace.Services;

public sealed class ChapterMapTree
{
    public sealed class Node
    {
        public int Start { get; }
        public int Level { get; }
        public string Title { get; }
        public Node? Parent { get; }
        public List<Node> Children { get; } = [];
        public string Kind { get; }
        public string Label { get; }
        public string AlertKind { get; }
        public bool IsHeading => Kind is "heading" or "root";
        public bool IsRoot => Parent is null;

        internal Node(int start, int level, string title, Node? parent = null, string kind = "heading", string label = "", string alertKind = "")
        {
            Start = start;
            Level = level;
            Title = title;
            Parent = parent;
            Kind = kind;
            Label = label;
            AlertKind = alertKind;
        }
    }

    public Node Root { get; }

    public IReadOnlyList<Node> Nodes { get; }

    private ChapterMapTree(Node root, IReadOnlyList<Node> nodes)
    {
        Root = root;
        Nodes = nodes;
    }

    public static ChapterMapTree From(MarkdownChapterDocument document, string fallbackTitle)
    {
        var chapters = document.Chapters;
        var firstLevelOne = chapters.Count > 0 && chapters[0].Level == 1;
        var levelOneCount = firstLevelOne ? chapters.Count(item => item.Level == 1) : 0;
        var useFirst = firstLevelOne && levelOneCount == 1;
        var root = useFirst
            ? new Node(chapters[0].Start, 1, chapters[0].Title)
            : new Node(-1, 0, string.IsNullOrWhiteSpace(fallbackTitle) ? "Untitled" : fallbackTitle);
        var nodes = new List<Node> { root };
        var byStart = new Dictionary<int, Node>();
        var stack = new Stack<Node>();
        stack.Push(root);
        foreach (var chapter in chapters)
        {
            if (useFirst && chapter.Start == root.Start && chapter.Level == root.Level)
            {
                byStart[chapter.Start] = root;
                continue;
            }
            while (stack.Count > 1 && stack.Peek().Level >= chapter.Level) stack.Pop();
            var node = new Node(chapter.Start, chapter.Level, chapter.Title, stack.Peek());
            stack.Peek().Children.Add(node);
            stack.Push(node);
            nodes.Add(node);
            byStart[chapter.Start] = node;
        }
        return new ChapterMapTree(root, nodes);
    }

    public Node? Find(int start) => Nodes.FirstOrDefault(node => node.Start == start);

    internal static ChapterMapTree Sample()
    {
        var root = new Node(-1, 0, "root");
        var left = new Node(-2, 1, "a", root);
        var right = new Node(-3, 1, "b", root);
        root.Children.Add(left);
        root.Children.Add(right);
        left.Children.Add(new Node(-4, 2, "a1", left));
        left.Children.Add(new Node(-5, 2, "a2", left));
        right.Children.Add(new Node(-6, 2, "b1", right));
        var nodes = new List<Node>();
        void Collect(Node node)
        {
            nodes.Add(node);
            foreach (var child in node.Children)
            {
                Collect(child);
            }
        }
        Collect(root);
        return new ChapterMapTree(root, nodes);
    }

    public ChapterMapTree Prune(IReadOnlySet<int> collapsedStarts)
    {
        if (collapsedStarts.Count == 0)
        {
            return this;
        }
        var nodes = new List<Node>();
        Node Clone(Node node, Node? parent)
        {
            var copy = new Node(node.Start, node.Level, node.Title, parent, node.Kind, node.Label, node.AlertKind);
            nodes.Add(copy);
            if (collapsedStarts.Contains(node.Start))
            {
                return copy;
            }
            foreach (var child in node.Children)
            {
                copy.Children.Add(Clone(child, copy));
            }
            return copy;
        }
        var root = Clone(Root, null);
        return new ChapterMapTree(root, nodes);
    }

    public static ChapterMapTree FromBlocks(MarkdownChapterDocument document, string fallbackTitle, int summaryLength,
        bool showParagraphs, bool showLists, bool showBlocks)
    {
        var blocks = ChapterMapBlocks.Parse(document.Text);
        var rootKind = blocks.Count > 0 && blocks[0].Kind == "heading" && blocks[0].Level == 1
            && blocks.Count(item => item.Kind == "heading" && item.Level == 1) == 1;
        var root = rootKind
            ? new Node(document.Chapters[0].Start, 1, blocks[0].Plain, kind: "root")
            : new Node(-1, 0, string.IsNullOrWhiteSpace(fallbackTitle) ? "Untitled" : fallbackTitle, kind: "root");
        var nodes = new List<Node> { root };
        var stack = new Stack<Node>();
        stack.Push(root);
        var listStack = new Stack<Node>();
        foreach (var block in blocks.Skip(rootKind ? 1 : 0))
        {
            switch (block.Kind)
            {
                case "heading":
                    while (stack.Count > 1 && stack.Peek().Level >= block.Level) stack.Pop();
                    listStack.Clear();
                    var start = document.Chapters.FirstOrDefault(item => item.Line == block.Line)?.Start ?? -(block.Line);
                    var headingNode = Attach(stack.Peek(), nodes, block, block.Plain, start, block.Level);
                    stack.Push(headingNode);
                    break;
                case "list":
                    if (showLists is false)
                    {
                        continue;
                    }
                    while (listStack.Count > 0 && listStack.Peek().Level >= block.Indent) listStack.Pop();
                    var parent = listStack.Count > 0 ? listStack.Peek() : stack.Peek();
                    listStack.Push(Attach(parent, nodes, block, ChapterMapBlocks.Clip(block.Plain, summaryLength),
                        -(block.Line), block.Indent));
                    break;
                case "paragraph" or "quote" or "alert" when showParagraphs is false:
                    continue;
                case "code" or "table" or "math" or "frontmatter" when showBlocks is false:
                    continue;
                default:
                    listStack.Clear();
                    Attach(stack.Peek(), nodes, block, ChapterMapBlocks.Clip(block.Plain, summaryLength), -(block.Line));
                    break;
            }
        }
        return new ChapterMapTree(root, nodes);

        static Node Attach(Node parent, List<Node> nodes, ChapterMapBlock block, string title, int start, int? level = null)
        {
            var node = new Node(start, level ?? parent.Level + 1, title, parent, block.Kind, block.Label, block.AlertKind);
            parent.Children.Add(node);
            nodes.Add(node);
            return node;
        }
    }
}
