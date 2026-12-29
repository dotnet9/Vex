using System;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class NavigationRail
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public bool GitVisible { get; set; }
    public bool AiVisible { get; set; }
    public bool McpRunning { get; set; }
    public int LanguageVersion { get; set; }
    public Action? FileListToggleRequested { get; set; }
    public Action? GitToggleRequested { get; set; }
    public Action? AiToggleRequested { get; set; }
    public Action? SettingsRequested { get; set; }
}
