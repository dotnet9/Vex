using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class ViewSwitcher
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<string>? _layoutAdapter;
    private State<string>? _layout;

    protected override void OnMount()
    {
        _layoutAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.Layout), x => x.Layout);
        _layout = _layoutAdapter.State;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _layoutAdapter?.Dispose();
        _layoutAdapter = null;
        _layout = null;
    }

    private string ActiveKey()
    {
        return _layout?.Value switch
        {
            "read" or "source-render" => "read",
            "map" or "source-map" or "instant-map" => "map",
            _ => "edit",
        };
    }

    private void SwitchToEdit() => Vm.SetLayout("instant");

    private void SwitchToRead() => Vm.SetLayout("read");

    private void SwitchToMap() => Vm.SetLayout("map");
}
