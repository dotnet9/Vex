using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchGuideTests : IDisposable
{
    private readonly string _root;

    public WorkbenchGuideTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-guide-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    [Fact]
    public void StartGuide_SwapsToTemporaryDocument()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "用户正文";
        var before = vm.Markdown;

        vm.StartGuide();

        Assert.True(vm.IsGuiding);
        Assert.Equal(0, vm.GuideStep);
        Assert.Equal("intro", vm.GuideMode);
        Assert.Equal(6, vm.GuideStepCount);
        Assert.Contains("引导", vm.Markdown);
        Assert.NotEqual(before, vm.Markdown);
    }

    [Fact]
    public void NextGuideStep_AdvancesAndFinishes()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "正文";
        vm.StartGuide();
        Assert.Equal("intro", vm.GuideMode);

        vm.NextGuideStep();
        Assert.Equal("live", vm.GuideMode);
        Assert.Equal(0, vm.GuideStep);

        for (var i = 0; i < 10; i++)
        {
            vm.SetGuideGateReady(true);
            vm.NextGuideStep();
        }
        Assert.Equal(5, vm.GuideStep);
        Assert.Equal("live", vm.GuideMode);
        Assert.True(vm.IsGuiding);

        vm.SetGuideGateReady(true);
        vm.NextGuideStep();
        Assert.Equal("final", vm.GuideMode);
        Assert.True(vm.IsGuiding);

        vm.NextGuideStep();
        Assert.False(vm.IsGuiding);
        Assert.Equal("正文", vm.Markdown);
    }

    [Fact]
    public void ExitGuide_RestoresUserContent()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "珍贵正文";
        vm.StartGuide();
        vm.Markdown = "引导中改写";

        vm.ExitGuide();

        Assert.False(vm.IsGuiding);
        Assert.Equal("珍贵正文", vm.Markdown);
    }

    [Fact]
    public void StartGuide_TwiceIsIdempotent()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "正文";
        vm.StartGuide();
        vm.StartGuide();

        Assert.Equal(0, vm.GuideStep);
        Assert.True(vm.IsGuiding);
    }

    [Fact]
    public void ExitGuide_WithoutGuideIsNoOp()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.ExitGuide();
        Assert.False(vm.IsGuiding);
    }
}
