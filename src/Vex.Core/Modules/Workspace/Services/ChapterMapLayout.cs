using System.Globalization;

namespace Vex.Modules.Workspace.Services;

public enum ChapterMapLayoutMode
{
    Right,
    Balanced,
    Radial,
    Down,
    Outline,
    Fishbone,
}

public static class ChapterMapLayoutModeCatalog
{
    public static readonly (ChapterMapLayoutMode Mode, string Key)[] Items =
    [
        (ChapterMapLayoutMode.Right, "right"),
        (ChapterMapLayoutMode.Balanced, "balanced"),
        (ChapterMapLayoutMode.Radial, "radial"),
        (ChapterMapLayoutMode.Down, "down"),
        (ChapterMapLayoutMode.Outline, "outline"),
        (ChapterMapLayoutMode.Fishbone, "fishbone"),
    ];

    public static bool TryParse(string key, out ChapterMapLayoutMode mode)
    {
        foreach (var item in Items)
        {
            if (item.Key == key)
            {
                mode = item.Mode;
                return true;
            }
        }
        mode = ChapterMapLayoutMode.Right;
        return false;
    }
}

public static class ChapterMapLayout
{
    public const float Gap = 24f;
    public const float DefaultWidth = 224f;
    public const float DefaultHeight = 64f;
    private const float MarginLeft = 40f;
    private const float MarginTop = 48f;

    public sealed class Item
    {
        public ChapterMapTree.Node Node { get; }
        public List<Item> Children { get; } = [];
        public Item? Parent { get; internal set; }
        public int Depth { get; internal set; }
        public float Width { get; }
        public float Height { get; }
        public float Cx { get; internal set; }
        public float Cy { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public string Side { get; internal set; } = "right";
        public float? FishAnchorX { get; internal set; }
        internal float Breadth { get; set; }

        internal Item(ChapterMapTree.Node node, float width, float height)
        {
            Node = node;
            Width = width > 0 ? width : DefaultWidth;
            Height = height > 0 ? height : DefaultHeight;
        }
    }

    public sealed class Link
    {
        public Item Parent { get; }
        public Item Child { get; }
        public string Path { get; }
        public bool IsSpine { get; }

        internal Link(Item parent, Item child, string path, bool isSpine = false)
        {
            Parent = parent;
            Child = child;
            Path = path;
            IsSpine = isSpine;
        }
    }

    public sealed class Graph
    {
        public IReadOnlyList<Item> Items { get; }
        public IReadOnlyList<Link> Links { get; }
        public float Width { get; }
        public float Height { get; }

        internal Graph(IReadOnlyList<Item> items, IReadOnlyList<Link> links, float width, float height)
        {
            Items = items;
            Links = links;
            Width = width;
            Height = height;
        }
    }

    public static Graph Layout(ChapterMapTree tree, ChapterMapLayoutMode mode,
        Func<ChapterMapTree.Node, (float Width, float Height)>? measure = null)
    {
        var items = new List<Item>();
        var root = BuildItems(tree.Root, null, 0, items, measure);
        var step = items.Max(item => item.Width) + 72f;
        float? spineX = null;
        switch (mode)
        {
            case ChapterMapLayoutMode.Balanced:
                LayoutBalanced(root, step);
                break;
            case ChapterMapLayoutMode.Radial:
                LayoutRadial(root, step);
                break;
            case ChapterMapLayoutMode.Down:
                LayoutDown(root);
                break;
            case ChapterMapLayoutMode.Outline:
                LayoutOutline(root);
                break;
            case ChapterMapLayoutMode.Fishbone:
                spineX = LayoutFishbone(root);
                break;
            default:
                ArrangeBranches(root);
                Visit(root, item =>
                {
                    item.Cx = item.Depth * step;
                    item.Cy = item.Breadth;
                });
                break;
        }

        var minX = items.Min(item => item.Cx - item.Width / 2);
        var minY = items.Min(item => item.Cy - item.Height / 2);
        var dx = MarginLeft - minX;
        var dy = MarginTop - minY;
        foreach (var item in items)
        {
            item.Cx += dx;
            item.Cy += dy;
            item.X = item.Cx - item.Width / 2;
            item.Y = item.Cy - item.Height / 2;
        }

        return new Graph(items, BuildLinks(root, mode, spineX, dx, dy),
            items.Max(item => item.X + item.Width) + MarginLeft,
            items.Max(item => item.Y + item.Height) + MarginTop);
    }

    private static List<(float Top, float Bottom)> ArrangeBranches(Item parent)
    {
        var levels = new List<(float Top, float Bottom)>();
        foreach (var child in parent.Children)
        {
            var branch = ArrangeBranches(child);
            var offset = levels.Count == 0 ? 0f : float.NegativeInfinity;
            for (var depth = 0; depth < Math.Min(branch.Count, levels.Count); depth++)
            {
                offset = MathF.Max(offset, levels[depth].Bottom + Gap - branch[depth].Top);
            }
            if (offset != 0) Visit(child, item => item.Breadth += offset);
            for (var depth = 0; depth < branch.Count; depth++)
            {
                var (top, bottom) = branch[depth];
                if (depth == levels.Count) levels.Add((top + offset, bottom + offset));
                else levels[depth] = (levels[depth].Top, bottom + offset);
            }
        }
        if (parent.Children.Count > 0)
        {
            parent.Breadth = (parent.Children[0].Breadth + parent.Children[^1].Breadth) / 2;
        }
        levels.Insert(0, (parent.Breadth - parent.Height / 2, parent.Breadth + parent.Height / 2));
        return levels;
    }

    private sealed class BreadthAssigner
    {
        private float _cursor;
        private readonly Func<Item, float> _size;

        public BreadthAssigner(Func<Item, float> size) => _size = size;

        public float Assign(Item item)
        {
            if (item.Children.Count == 0)
            {
                var center = _cursor + _size(item) / 2;
                _cursor += _size(item) + Gap;
                item.Breadth = center;
                return center;
            }
            var first = 0f;
            var last = 0f;
            for (var i = 0; i < item.Children.Count; i++)
            {
                var center = Assign(item.Children[i]);
                if (i == 0) first = center;
                last = center;
            }
            item.Breadth = (first + last) / 2;
            return item.Breadth;
        }
    }

    private static Item BuildItems(ChapterMapTree.Node node, Item? parent, int depth, List<Item> items,
        Func<ChapterMapTree.Node, (float Width, float Height)>? measure)
    {
        var (width, height) = measure?.Invoke(node) ?? (DefaultWidth, DefaultHeight);
        var item = new Item(node, width, height) { Parent = parent, Depth = depth };
        items.Add(item);
        parent?.Children.Add(item);
        foreach (var child in node.Children)
        {
            BuildItems(child, item, depth + 1, items, measure);
        }
        return item;
    }

    private static void Visit(Item item, Action<Item> place)
    {
        place(item);
        foreach (var child in item.Children)
        {
            Visit(child, place);
        }
    }

    private static List<Item> Flatten(Item root)
    {
        var items = new List<Item>();
        Visit(root, items.Add);
        return items;
    }

    private static void LayoutBalanced(Item root, float step)
    {
        var sides = new List<Item>[2] { [], [] };
        var loads = new float[2];
        foreach (var child in root.Children)
        {
            var side = loads[0] <= loads[1] ? 0 : 1;
            sides[side].Add(child);
            loads[side] += SubtreeLoad(child);
        }
        for (var side = 0; side < 2; side++)
        {
            if (sides[side].Count == 0)
            {
                continue;
            }
            var sign = side == 0 ? 1f : -1f;
            var assigner = new BreadthAssigner(item => item.Height);
            var firstBreadth = 0f;
            var lastBreadth = 0f;
            for (var i = 0; i < sides[side].Count; i++)
            {
                var breadth = assigner.Assign(sides[side][i]);
                if (i == 0) firstBreadth = breadth;
                lastBreadth = breadth;
            }
            var rootBreadth = (firstBreadth + lastBreadth) / 2;
            foreach (var child in sides[side])
            {
                Visit(child, item =>
                {
                    item.Cx = sign * item.Depth * step;
                    item.Cy = item.Breadth - rootBreadth;
                    item.Side = sign < 0 ? "left" : "right";
                });
            }
        }
        root.Cx = 0f;
        root.Cy = 0f;
        root.Side = "right";
    }

    private static float SubtreeLoad(Item item)
    {
        var load = item.Height + Gap;
        foreach (var child in item.Children)
        {
            load += SubtreeLoad(child);
        }
        return load;
    }

    private static void LayoutRadial(Item root, float step)
    {
        var items = Flatten(root);
        var maxDepth = 0;
        CollectDepth(root, ref maxDepth);
        var angles = new Dictionary<Item, float>();
        var cursor = 0f;
        var stepAngle = 2f * MathF.PI / MathF.Max(1, CountLeaves(root));
        AssignAngle(root, angles, ref cursor, stepAngle);
        var radius = MathF.Max(1, maxDepth) * step;
        foreach (var item in items)
        {
            var angle = angles[item];
            var r = item.Depth * radius;
            item.Cx = MathF.Cos(angle - MathF.PI / 2) * r;
            item.Cy = MathF.Sin(angle - MathF.PI / 2) * r;
            item.Side = "radial";
        }
        ExpandRadial(items);
    }

    private static float AssignAngle(Item item, Dictionary<Item, float> angles, ref float cursor, float stepAngle)
    {
        float angle;
        if (item.Children.Count == 0)
        {
            angle = cursor * stepAngle;
            cursor += 1f;
        }
        else
        {
            var first = 0f;
            var last = 0f;
            for (var i = 0; i < item.Children.Count; i++)
            {
                var child = AssignAngle(item.Children[i], angles, ref cursor, stepAngle);
                if (i == 0) first = child;
                last = child;
            }
            angle = (first + last) / 2;
        }
        angles[item] = angle;
        return angle;
    }

    private static void ExpandRadial(List<Item> items)
    {
        var expansion = 1f;
        for (var i = 0; i < items.Count; i++)
        {
            for (var j = i + 1; j < items.Count; j++)
            {
                var a = items[i];
                var b = items[j];
                var dx = MathF.Abs(a.Cx - b.Cx);
                var dy = MathF.Abs(a.Cy - b.Cy);
                var required = MathF.Min(
                    dx > 1e-8f ? ((a.Width + b.Width) / 2 + Gap) / dx : float.PositiveInfinity,
                    dy > 1e-8f ? ((a.Height + b.Height) / 2 + Gap) / dy : float.PositiveInfinity);
                if (!float.IsInfinity(required))
                {
                    expansion = MathF.Max(expansion, required);
                }
            }
        }
        if (expansion > 1f)
        {
            foreach (var item in items)
            {
                item.Cx *= expansion;
                item.Cy *= expansion;
            }
        }
    }

    private static void LayoutDown(Item root)
    {
        var assigner = new BreadthAssigner(item => item.Width);
        assigner.Assign(root);
        var rootBreadth = root.Breadth;
        var heights = new Dictionary<int, float>();
        Visit(root, item =>
        {
            heights[item.Depth] = MathF.Max(heights.TryGetValue(item.Depth, out var value) ? value : 0f, item.Height);
        });
        var levels = new Dictionary<int, float> { [0] = 0f };
        var maxDepth = heights.Keys.Count > 0 ? heights.Keys.Max() : 0;
        for (var depth = 1; depth <= maxDepth; depth++)
        {
            levels[depth] = levels[depth - 1] + heights[depth - 1] / 2 + heights[depth] / 2 + 80f;
        }
        Visit(root, item =>
        {
            item.Cx = item.Breadth - rootBreadth;
            item.Cy = levels[item.Depth];
            item.Side = "down";
        });
    }

    private static void LayoutOutline(Item root)
    {
        var cursor = 0f;
        VisitOutline(root, ref cursor);
    }

    private static void VisitOutline(Item item, ref float cursor)
    {
        item.Cx = item.Depth * 64f + item.Width / 2;
        item.Cy = cursor + item.Height / 2;
        item.Side = "outline";
        cursor += item.Height + 18f;
        foreach (var child in item.Children)
        {
            VisitOutline(child, ref cursor);
        }
    }

    private static float? LayoutFishbone(Item root)
    {
        var cursor = 0f;
        float? firstAnchor = null;
        for (var index = 0; index < root.Children.Count; index++)
        {
            var branch = root.Children[index];
            var assigner = new BreadthAssigner(item => item.Width);
            assigner.Assign(branch);
            var branchBreadth = branch.Breadth;
            var heights = new Dictionary<int, float>();
            Visit(branch, item =>
            {
                var localDepth = item.Depth - branch.Depth;
                heights[localDepth] = MathF.Max(heights.TryGetValue(localDepth, out var value) ? value : 0f, item.Height);
            });
            var levels = new Dictionary<int, float> { [0] = 0f };
            var maxDepth = heights.Keys.Count > 0 ? heights.Keys.Max() : 0;
            for (var depth = 1; depth <= maxDepth; depth++)
            {
                levels[depth] = levels[depth - 1] + heights[depth - 1] / 2 + heights[depth] / 2 + 80f;
            }
            var direction = index % 2 == 1 ? 1f : -1f;
            var basis = root.Height / 2 + branch.Height / 2 + 100f;
            var members = Flatten(branch);
            foreach (var item in members)
            {
                item.Cx = item.Breadth - branchBreadth;
                item.Cy = direction * (basis + levels[item.Depth - branch.Depth]);
                item.Side = direction < 0 ? "up" : "down";
            }
            var min = members.Min(item => item.Cx - item.Width / 2);
            var max = members.Max(item => item.Cx + item.Width / 2);
            foreach (var item in members)
            {
                item.Cx += cursor - min;
            }
            branch.FishAnchorX = branch.Cx + 64f;
            firstAnchor ??= branch.FishAnchorX;
            cursor += max - min + 100f;
        }
        root.Cx = cursor + root.Width / 2 + 40f;
        root.Cy = 0f;
        root.Side = "fishbone";
        return firstAnchor;
    }

    private static void CollectDepth(Item item, ref int maxDepth)
    {
        if (item.Depth > maxDepth)
        {
            maxDepth = item.Depth;
        }
        foreach (var child in item.Children)
        {
            CollectDepth(child, ref maxDepth);
        }
    }

    private static int CountLeaves(Item item)
    {
        if (item.Children.Count == 0)
        {
            return 1;
        }
        var count = 0;
        foreach (var child in item.Children)
        {
            count += CountLeaves(child);
        }
        return count;
    }

    private static IReadOnlyList<Link> BuildLinks(Item root, ChapterMapLayoutMode mode, float? spineX, float dx, float dy)
    {
        var links = new List<Link>();
        foreach (var item in Flatten(root))
        {
            if (item.Parent is null)
            {
                continue;
            }
            var parent = item.Parent;
            string path;
            if (mode == ChapterMapLayoutMode.Fishbone && parent == root && item.FishAnchorX is { } anchor)
            {
                var edge = item.Cy + (item.Cy < root.Cy ? item.Height / 2 : -item.Height / 2);
                path = $"M{P(anchor + dx)},{P(dy)} L{P(item.Cx)},{P(edge)}";
            }
            else if (mode == ChapterMapLayoutMode.Radial)
            {
                var vx = item.Cx - parent.Cx;
                var vy = item.Cy - parent.Cy;
                var start = Ray(parent, vx, vy);
                var end = Ray(item, -vx, -vy);
                path = $"M{P(start.X)},{P(start.Y)} L{P(end.X)},{P(end.Y)}";
            }
            else if (mode == ChapterMapLayoutMode.Down || mode == ChapterMapLayoutMode.Fishbone)
            {
                var sign = item.Cy < parent.Cy ? -1f : 1f;
                var y1 = parent.Cy + sign * parent.Height / 2;
                var y2 = item.Cy - sign * item.Height / 2;
                var middle = (y1 + y2) / 2;
                path = $"M{P(parent.Cx)},{P(y1)} C{P(parent.Cx)},{P(middle)} {P(item.Cx)},{P(middle)} {P(item.Cx)},{P(y2)}";
            }
            else if (mode == ChapterMapLayoutMode.Outline)
            {
                path = $"M{P(parent.X + 16f)},{P(parent.Y + parent.Height)} V{P(item.Cy)} H{P(item.X)}";
            }
            else
            {
                var sign = item.Cx < parent.Cx ? -1f : 1f;
                var x1 = parent.Cx + sign * parent.Width / 2;
                var x2 = item.Cx - sign * item.Width / 2;
                var middle = (x1 + x2) / 2;
                path = $"M{P(x1)},{P(parent.Cy)} C{P(middle)},{P(parent.Cy)} {P(middle)},{P(item.Cy)} {P(x2)},{P(item.Cy)}";
            }
            links.Add(new Link(parent, item, path));
        }
        if (mode == ChapterMapLayoutMode.Fishbone && spineX is { } spine)
        {
            links.Insert(0, new Link(root, root, $"M{P(spine + dx)},{P(dy)} H{P(root.X)}", isSpine: true));
        }
        return links;
    }

    private static (float X, float Y) Ray(Item item, float vx, float vy)
    {
        var kx = vx != 0 ? item.Width / 2 / MathF.Abs(vx) : float.PositiveInfinity;
        var ky = vy != 0 ? item.Height / 2 / MathF.Abs(vy) : float.PositiveInfinity;
        var k = MathF.Min(kx, ky);
        return (item.Cx + vx * k, item.Cy + vy * k);
    }

    private static readonly string[] Series = ["#7466e0", "#d9ad53", "#70a98b", "#c583b5", "#62a5c2"];
    public static int SeriesCount => Series.Length;
    public static string BranchColor(int index) => Series[index % SeriesCount];

    public static int BranchIndexOf(Item item)
    {
        if (item.Parent is null)
        {
            return -1;
        }
        var ancestor = item;
        while (ancestor.Parent is not null && ancestor.Parent.Parent is not null)
        {
            ancestor = ancestor.Parent;
        }
        var list = ancestor.Parent!.Children;
        for (var i = 0; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], ancestor))
            {
                return i % SeriesCount;
            }
        }
        return 0;
    }

    public static string MiniatureSvg(ChapterMapLayoutMode mode, string style)
    {
        var graph = Layout(ChapterMapTree.Sample(), mode);
        var builder = new System.Text.StringBuilder();
        builder.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-12 -12 ").Append(P(graph.Width + 24))
            .Append(' ').Append(P(graph.Height + 24)).Append("\" width=\"64\" height=\"44\">");
        foreach (var link in graph.Links)
        {
            var color = style == "colorful" && !link.IsSpine ? BranchColor(BranchIndexOf(link.Child)) : "currentColor";
            builder.Append("<path d=\"").Append(link.Path)
                .Append("\" fill=\"none\" stroke=\"").Append(color).Append("\" stroke-width=\"3\" opacity=\"")
                .Append(style == "mono" ? "0.8" : "0.6").Append("\"/>");
        }
        foreach (var item in graph.Items)
        {
            var isRoot = item.Parent is null;
            var stroke = !isRoot && style == "colorful" ? BranchColor(BranchIndexOf(item)) : "currentColor";
            var fill = isRoot && style != "outline" || style == "colorful" ? stroke : "none";
            if (!isRoot && style == "underline")
            {
                builder.Append("<path d=\"M").Append(P(item.X)).Append(' ').Append(P(item.Y + item.Height))
                    .Append("h").Append(P(item.Width)).Append("\" stroke=\"currentColor\" stroke-width=\"4\"/>");
                continue;
            }
            var opacity = isRoot && fill == "none" ? "1" : "0.75";
            builder.Append("<rect x=\"").Append(P(item.X)).Append("\" y=\"").Append(P(item.Y))
                .Append("\" width=\"").Append(P(item.Width)).Append("\" height=\"").Append(P(item.Height))
                .Append("\" rx=\"").Append(style == "capsule" ? "20" : "4").Append("\" fill=\"").Append(fill).Append("\" stroke=\"").Append(stroke)
                .Append("\" stroke-width=\"2\" opacity=\"").Append(opacity).Append("\"/>");
        }
        builder.Append("</svg>");
        return builder.ToString();
    }

    private static string P(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
