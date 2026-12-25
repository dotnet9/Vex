using StreamMark.AwAUI.Selection;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

internal static class MarkdownMenuText
{
    internal static string? Resolve(WorkbenchViewModel? vm, MarkdownMenuCommand command) =>
        vm is null ? null : command switch
        {
            MarkdownMenuCommand.Copy => vm.T(Lang.WorkbenchView.Copy),
            MarkdownMenuCommand.CopyAsMarkdown => vm.T(Lang.InstantPane.ElementMenuCopyAsMarkdown),
            MarkdownMenuCommand.SelectAll => vm.T(Lang.EditorPane.SelectAll),
            MarkdownMenuCommand.Find => vm.T(Lang.FindBar.FindBarFind),
            _ => null
        };
}
