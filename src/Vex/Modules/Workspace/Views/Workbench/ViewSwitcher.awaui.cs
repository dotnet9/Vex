using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class ViewSwitcher
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }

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
            "read" => "read",
            "map" => "map",
            "three" or "source-render" or "source-map" or "instant-map" => "compare",
            _ => "edit",
        };
    }

    private void SwitchToEdit() => Vm.SetLayout(Vm.Layout is "source" or "source-render" or "source-map" or "three" ? "source" : "instant");

    private void SwitchToRead() => Vm.SetLayout("read");

    private void SwitchToMap() => Vm.SetLayout("map");
}
