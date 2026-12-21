using System.Linq;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;

namespace Vex.Modules.Workspace.Services;

internal static class RenderedSelectionHighlights
{
    internal static void Apply(MarkdownView view, bool inRange)
    {
        if (!inRange || view.Snapshot is not { } snapshot || snapshot.Blocks.ToArray() is not { Length: > 0 } blocks)
        {
            if (!view.Selection.IsEmpty) view.Selection.Clear();
            return;
        }
        var lastSegments = BlockText.Segments(blocks[^1], ((ISelectionHost)view).Plugins);
        if (lastSegments.Count == 0)
        {
            if (!view.Selection.IsEmpty) view.Selection.Clear();
            return;
        }
        view.Selection.Set(
            new TextPoint(0, blocks[0].Key, 0, 0),
            new TextPoint(0, blocks[^1].Key, lastSegments.Count - 1, int.MaxValue));
    }
}
