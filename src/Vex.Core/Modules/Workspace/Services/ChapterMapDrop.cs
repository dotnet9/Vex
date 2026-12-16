namespace Vex.Modules.Workspace.Services;

public static class ChapterMapDrop
{
    public sealed record Decision(ChapterMapLayout.Item? Target, string Position, bool Valid, int NewLevel)
    {
        public static readonly Decision None = new(null, string.Empty, false, 0);
    }

    public static Decision Resolve(IReadOnlyList<ChapterMapLayout.Item> items, ChapterMapLayout.Item dragging,
        float x, float y)
    {
        var target = HitTest(items, dragging, x, y);
        if (target is null)
        {
            return Decision.None;
        }
        var position = target.Node.IsRoot ? "child" : PositionOf(target, y);
        var newLevel = target.Node.Level + (position == "child" ? 1 : 0);
        if (IsDescendant(target, dragging) || newLevel is < 1 or > 6)
        {
            return new Decision(target, position, false, newLevel);
        }
        var delta = newLevel - dragging.Node.Level;
        foreach (var descendant in Subtree(dragging))
        {
            var level = descendant.Node.Level + delta;
            if (level is < 1 or > 6)
            {
                return new Decision(target, position, false, newLevel);
            }
        }
        return new Decision(target, position, true, newLevel);
    }

    private static ChapterMapLayout.Item? HitTest(IReadOnlyList<ChapterMapLayout.Item> items,
        ChapterMapLayout.Item dragging, float x, float y)
    {
        for (var i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            if (item == dragging)
            {
                continue;
            }
            if (x >= item.X && x < item.X + item.Width && y >= item.Y && y < item.Y + item.Height)
            {
                return item;
            }
        }
        return null;
    }

    private static string PositionOf(ChapterMapLayout.Item target, float y)
    {
        var ratio = (y - target.Y) / target.Height;
        if (ratio < 0.25f)
        {
            return "before";
        }
        return ratio > 0.75f ? "after" : "child";
    }

    private static bool IsDescendant(ChapterMapLayout.Item target, ChapterMapLayout.Item dragging)
    {
        for (var current = target; current.Parent is not null; current = current.Parent)
        {
            if (current == dragging)
            {
                return true;
            }
        }
        return false;
    }

    private static IEnumerable<ChapterMapLayout.Item> Subtree(ChapterMapLayout.Item item)
    {
        var stack = new Stack<ChapterMapLayout.Item>();
        stack.Push(item);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            yield return current;
            for (var i = current.Children.Count - 1; i >= 0; i--)
            {
                stack.Push(current.Children[i]);
            }
        }
    }
}
