using System;
using System.Linq;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class GuideBar
{
    public sealed record GuideCardSpot(float X, float Y);

    public WorkbenchViewModel Vm { get; set; } = null!;
    public GuideCardSpot? Spot { get; set; }
    public int LanguageVersion { get; set; }

    private int[] DotIndexes => Enumerable.Range(0, Math.Max(0, Vm.GuideStepCount)).ToArray();

    private string T(string key) => Vm.T(key);

    private string TitleKey => Vm.GuideMode is "intro"
        ? VexL.GuideIntroTitle
        : WorkbenchViewModel.GuideSteps[Math.Max(0, Math.Min(Vm.GuideStep, Vm.GuideStepCount - 1))][0];

    private string DescriptionKey => Vm.GuideMode switch
    {
        "intro" => VexL.GuideIntroText,
        "result" or "final" => WorkbenchViewModel.GuideSteps[Math.Max(0, Math.Min(Vm.GuideStep, Vm.GuideStepCount - 1))][2],
        _ => WorkbenchViewModel.GuideSteps[Math.Max(0, Math.Min(Vm.GuideStep, Vm.GuideStepCount - 1))][1],
    };
}
