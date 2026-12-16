using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class OutlinePane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<System.Collections.Generic.IReadOnlyList<Vex.Core.Outline.OutlineItem>>? _items;

    protected override void OnMount()
    {
        _items = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.OutlineItems), x => x.OutlineItems);
    }

    protected override void OnUnmount()
    {
        _items = null;
    }

    private string T(string key) => Vm.T(key);
}
