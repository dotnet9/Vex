using System;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class FormatToolbar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<int>? _headingLevel;

    protected override void OnMount()
    {
        _headingLevel = new State<int>(0);
    }

    protected override void OnUnmount()
    {
        _headingLevel = null;
    }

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

    private string[] HeadingItems() => new[]
    {
        T(VexL.BandHeadingBody),
        T(VexL.Heading1),
        T(VexL.Heading2),
        T(VexL.Heading3),
        T(VexL.Heading4),
        T(VexL.Heading5),
        T(VexL.Heading6),
    };

    private void OnHeadingLevelChanged(int level)
    {
        var selection = QuerySelection();
        Vm.ToggleHeading(selection.StartOffset, selection.Length, level);
        _headingLevel!.Value = 0;
    }

    private static EditorSelectionInfo QuerySelection()
    {
        var request = new EditorSelectionQuery();
        EventBus.Default.Query(request);
        return request.Result;
    }

    private string T(string key) => Vm.T(key);
}
