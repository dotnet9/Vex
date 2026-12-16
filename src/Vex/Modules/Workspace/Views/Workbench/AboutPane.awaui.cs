using System;
using System.Reflection;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class AboutPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? Closed { get; set; }

    private string T(string key) => Vm.T(key);

    private string VersionText()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "dev" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
    }
}
