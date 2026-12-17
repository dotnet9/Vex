using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Core.Outline;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class OutlinePane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public Action? Closed { get; set; }
    public int LanguageVersion { get; set; }

    private ObservableStateAdapter<OutlineRow[]>? _rows;
    private ObservableStateAdapter<string>? _query;
    private readonly ScrollController _scroll = new();
    private Func<object?, Node> _template = null!;
    private static readonly Func<object?, object> RowKey = value => ((OutlineRow)value!).Item.SourceOffset;

    protected override void OnMount()
    {
        _rows = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.OutlineRows), x => x.OutlineRows);
        _query = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.OutlineQuery), x => x.OutlineQuery);
        _template = RenderRow;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _rows?.Dispose();
        _query?.Dispose();
    }

    private void Filter(string value)
    {
        Vm.FilterOutline(value);
        _scroll.JumpTo(0, 0);
    }

    private Node RenderRow(object? value)
    {
        var row = (OutlineRow)value!;
        return new OutlineEntry { Row = row, Vm = Vm };
    }
}
