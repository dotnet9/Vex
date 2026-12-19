using System;
using AwAUI.UI;
using StreamMark.AwAUI;

namespace Vex.Services;

public static class MarkdownSelectionInterop
{
    public static void EndStalePress(MarkdownView? view, PointerEvent? press)
    {
        if (view is null) return;
        try
        {
            if (press is not null)
            {
                view.SelectionController.HandlePointerUp(press);
            }
            view.Selection.Clear();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownSelection] {error}", error);
        }
    }
}
