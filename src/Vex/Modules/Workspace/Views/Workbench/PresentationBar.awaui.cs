using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class PresentationBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private string T(string key) => Vm.T(key);

    private string SectionText()
    {
        return Vm.T(VexL.PresentationSectionOf, (Vm.PresentationIndex + 1).ToString(), Vm.PresentationSections.Count.ToString());
    }
}
