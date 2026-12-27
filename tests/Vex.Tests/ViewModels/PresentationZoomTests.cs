using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class PresentationZoomTests : IDisposable
{
    private readonly string _root;

    public PresentationZoomTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-present-zoom", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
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

    private static void LoadSections(WorkbenchViewModel vm)
    {
        vm.NewDocument();
        vm.Markdown = "# 第一章\n\n内容甲。\n\n## 第一节\n\n细节。\n";
    }

    [Fact]
    public void ZoomBounds_ContentModeIs100To250()
    {
        var vm = CreateViewModel();
        Assert.Equal((100d, 250d, 10d), vm.PresentationZoomBounds);
    }

    [Fact]
    public void ZoomBounds_MapModeIs15To300()
    {
        var vm = CreateViewModel();
        vm.SetPresentationMapMode(true);
        Assert.True(vm.PresentationMapMode);
        Assert.Equal((15d, 300d, 5d), vm.PresentationZoomBounds);
    }

    [Fact]
    public void PresentationMapZoom_ClampsTo15And300()
    {
        var vm = CreateViewModel();
        vm.SetPresentationMapZoom(400);
        Assert.Equal(300, vm.MapZoom);
        vm.SetPresentationMapZoom(1);
        Assert.Equal(15, vm.MapZoom);
        vm.SetPresentationMapZoom(137);
        Assert.Equal(137, vm.MapZoom);
    }

    [Fact]
    public void MapZoom_NormalModeStillClampsTo200()
    {
        var vm = CreateViewModel();
        vm.SetMapZoom(350);
        Assert.Equal(200, vm.MapZoom);
        vm.SetMapZoom(0.2);
        Assert.Equal(1, vm.MapZoom);
    }

    [Fact]
    public void MapZoom_PresentingMapModeAcceptsUpTo300()
    {
        var vm = CreateViewModel();
        LoadSections(vm);
        vm.StartPresentation();
        vm.SetPresentationMapMode(true);
        vm.SetMapZoom(280);
        Assert.Equal(280, vm.MapZoom);
    }

    [Fact]
    public void StartPresentation_ResetsMapMode()
    {
        var vm = CreateViewModel();
        vm.SetPresentationMapMode(true);
        LoadSections(vm);
        vm.StartPresentation();
        Assert.False(vm.PresentationMapMode);
        Assert.Equal((100d, 250d, 10d), vm.PresentationZoomBounds);
    }
}
