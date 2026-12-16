using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchPresentationTests : IDisposable
{
    private readonly string _root;

    public WorkbenchPresentationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-present-tests", Guid.NewGuid().ToString("N"));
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

    private static void LoadSections(WorkbenchViewModel vm)
    {
        vm.NewDocument();
        vm.Markdown = "# 第一章\n\n内容甲。\n\n## 第一节\n\n细节。\n\n# 第二章\n\n内容乙。\n\n### 深层不进演示\n";
    }

    [Fact]
    public void StartPresentation_CollectsHeadingsUpToLevelTwo()
    {
        var vm = CreateViewModel();
        LoadSections(vm);

        vm.StartPresentation();

        Assert.True(vm.IsPresenting);
        Assert.Equal(3, vm.PresentationSections.Count);
        Assert.Equal(0, vm.PresentationIndex);
        Assert.Equal("第一章", vm.CurrentSection!.Title);
    }

    [Fact]
    public void NextAndPrevious_NavigateWithinBounds()
    {
        var vm = CreateViewModel();
        LoadSections(vm);
        vm.StartPresentation();

        vm.NextSection();
        Assert.Equal(1, vm.PresentationIndex);
        vm.NextSection();
        Assert.Equal(2, vm.PresentationIndex);
        vm.NextSection();
        Assert.Equal(2, vm.PresentationIndex);
        vm.PreviousSection();
        Assert.Equal(1, vm.PresentationIndex);
        vm.PreviousSection();
        Assert.Equal(0, vm.PresentationIndex);
        vm.PreviousSection();
        Assert.Equal(0, vm.PresentationIndex);
    }

    [Fact]
    public void ExitPresentation_ClearsState()
    {
        var vm = CreateViewModel();
        LoadSections(vm);
        vm.StartPresentation();
        vm.NextSection();

        vm.ExitPresentation();

        Assert.False(vm.IsPresenting);
        Assert.Empty(vm.PresentationSections);
        Assert.Null(vm.CurrentSection);
    }

    [Fact]
    public void StartPresentation_WithoutHeadingsDoesNotStart()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.Markdown = "没有标题的正文。";

        vm.StartPresentation();

        Assert.False(vm.IsPresenting);
    }

    [Fact]
    public void StartPresentation_TwiceIsIdempotent()
    {
        var vm = CreateViewModel();
        LoadSections(vm);
        vm.StartPresentation();
        vm.StartPresentation();

        Assert.Equal(0, vm.PresentationIndex);
        Assert.True(vm.IsPresenting);
    }

    [Fact]
    public void Presentation_DoesNotModifyMarkdownOrDirtyState()
    {
        var vm = CreateViewModel();
        LoadSections(vm);
        var before = vm.Markdown;
        vm.StartPresentation();
        vm.NextSection();
        vm.NextSection();
        vm.ExitPresentation();

        Assert.Equal(before, vm.Markdown);
        Assert.True(vm.IsDirty);
    }
}
