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
        public bool IsRoot => Parent is null;

        internal Node(int start, int level, string title, Node? parent = null)
        {
            Start = start;
            Level = level;
            Title = title;
            Parent = parent;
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
}
