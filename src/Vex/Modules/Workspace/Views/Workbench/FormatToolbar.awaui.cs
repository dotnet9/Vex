using System;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FormatToolbar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private void WrapBold() => EmitWrap("**");

    private void WrapItalic() => EmitWrap("*");

    private void WrapStrike() => EmitWrap("~~");

    private void WrapHighlight() => EmitWrap("==");

    private void WrapCode() => EmitWrap("`");

    private void QuoteLine() => QuoteAtSelection();

    private void EmitWrap(string marker)
    {
        var selection = QuerySelection();
        Vm.WrapSelection(selection.StartOffset, selection.Length, marker);
    }

    private void QuoteAtSelection()
    {
        var selection = QuerySelection();
        Vm.ToggleQuote(selection.StartOffset);
    }

    private static EditorSelectionInfo QuerySelection()
    {
        var request = new EditorSelectionQuery();
        EventBus.Default.Query(request);
        return request.Result;
    }
}
