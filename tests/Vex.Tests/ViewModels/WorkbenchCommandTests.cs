using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class WorkbenchCommandTests : IDisposable
{
    private readonly string _root;

    public WorkbenchCommandTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-command-tests", Guid.NewGuid().ToString("N"));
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
    public void ShellActionMethods_ToggleModesAndGit()
    {
        var vm = CreateViewModel();
        vm.ToggleFocusMode();
        Assert.True(vm.IsFocusMode);
        vm.ToggleTypewriterMode();
        Assert.True(vm.IsTypewriterMode);
        vm.ToggleGit();
        Assert.True(vm.IsGitVisible);
        vm.ToggleGit();
        Assert.False(vm.IsGitVisible);
    }

    [Fact]
    public void SetTypography_UnknownKeyIgnored()
    {
        var vm = CreateViewModel();
        vm.SetTypography("不存在的主题");
        Assert.Equal("Simple", vm.TypographyKey);
    }

    [Fact]
    public void SetTypography_ValidKeyApplies()
    {
        var vm = CreateViewModel();
        vm.SetTypography("InkBlack");
        Assert.Equal("InkBlack", vm.TypographyKey);
    }

    [Fact]
    public void SetAutoSave_ClampsDelayBounds()
    {
        var vm = CreateViewModel();
        vm.SetAutoSave(true, 100);
        Assert.Equal(1000, vm.AutoSaveDelayMilliseconds);
        vm.SetAutoSave(true, 120000);
        Assert.Equal(60000, vm.AutoSaveDelayMilliseconds);
    }

    [Fact]
    public void SetEditorPreferences_ClampsFontSize()
    {
        var vm = CreateViewModel();
        vm.SetEditorPreferences(5, null);
        Assert.Equal(11, vm.EditorFontSize);
        vm.SetEditorPreferences(40, null);
        Assert.Equal(24, vm.EditorFontSize);
    }

    [Fact]
    public void SetEditorPreferences_KeepsFontWhenBlank()
    {
        var vm = CreateViewModel();
        var before = vm.EditorFontFamily;
        vm.SetEditorPreferences(15, "  ");
        Assert.Equal(before, vm.EditorFontFamily);
    }
}
