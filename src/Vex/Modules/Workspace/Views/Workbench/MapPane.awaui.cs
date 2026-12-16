using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class MapPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private string T(string key) => Vm.T(key);
}
