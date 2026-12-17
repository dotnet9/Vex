using System;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class NavigationRail
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? FileListToggleRequested { get; set; }

    public Action? GitToggleRequested { get; set; }

    public Action? SettingsRequested { get; set; }

    private State<bool>? _fileListVisible;

    protected override void OnMount()
    {
        _fileListVisible = new State<bool>(true);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _fileListVisible = null;
    }
}
