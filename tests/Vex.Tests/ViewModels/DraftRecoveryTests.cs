using System.Text.Json;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class DraftRecoveryTests : IDisposable
{
    private readonly string _root;

    public DraftRecoveryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-draft-recovery-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string TempPath(string name) => Path.Combine(_root, name);

    private (WorkbenchViewModel Vm, AutoSaveDraftService Drafts) CreateVm()
    {
        var drafts = new AutoSaveDraftService(Path.Combine(_root, "Drafts"));
        var vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            drafts,
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        return (vm, drafts);
    }

    [Fact]
    public async Task ReloadCleanFileDoesNotMistakeTheOldBaselineForARecoveryDraft()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("reload.md");
        await File.WriteAllTextAsync(path, "first");
        await vm.OpenPathAsync(path);
        await vm.FlushDraftNow();
        Assert.Null(drafts.TryReadDraft(path));
        await File.WriteAllTextAsync(path, "second");
        await vm.ReloadFromDiskAsync();
        Assert.Equal("second", vm.Markdown);
        Assert.Null(vm.DetectedDraft);
        Assert.Null(drafts.TryReadDraft(path));
        vm.StopWatching();
    }

    [Fact]
    public async Task OpenPath_WithDifferingDraft_SurfacesDetection()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("doc.md");
        await File.WriteAllTextAsync(path, "磁盘内容");
        await drafts.SaveDraftAsync(path, "未保存的草稿内容");

        await vm.OpenPathAsync(path);

        Assert.NotNull(vm.DetectedDraft);
        Assert.Equal("未保存的草稿内容", vm.DetectedDraft.Markdown);
        Assert.True(vm.HasDetectedDraft);
    }

    [Fact]
    public async Task OpenPath_WithMatchingDraft_DoesNotSurface()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("same.md");
        await File.WriteAllTextAsync(path, "磁盘内容");
        await drafts.SaveDraftAsync(path, "磁盘内容");

        await vm.OpenPathAsync(path);

        Assert.Null(vm.DetectedDraft);
        Assert.False(vm.HasDetectedDraft);
    }

    [Fact]
    public async Task DetectedDraft_SurvivesDetection_WindowKeepsDraftFile()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("keep.md");
        await File.WriteAllTextAsync(path, "磁盘内容");
        await drafts.SaveDraftAsync(path, "编辑中的内容");

        await vm.OpenPathAsync(path);

        Assert.NotNull(vm.DetectedDraft);
        Assert.Equal("编辑中的内容", drafts.TryReadDraft(path)?.Markdown);
    }

    [Fact]
    public async Task RestoreDetectedDraft_OpensAsUnsavedDocument()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("r.md");
        await File.WriteAllTextAsync(path, "磁盘内容");
        await drafts.SaveDraftAsync(path, "草稿正文");
        await vm.OpenPathAsync(path);

        vm.RestoreDetectedDraft();

        Assert.False(vm.HasPath);
        Assert.Equal("草稿正文", vm.Markdown);
        Assert.Null(drafts.TryReadDraft(path));
        Assert.Null(vm.DetectedDraft);
    }

    [Fact]
    public async Task DiscardDetectedDraft_ClearsDraftKeepsDisk()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("d.md");
        await File.WriteAllTextAsync(path, "磁盘内容");
        await drafts.SaveDraftAsync(path, "草稿正文");
        await vm.OpenPathAsync(path);

        vm.DiscardDetectedDraft();

        Assert.Null(drafts.TryReadDraft(path));
        Assert.Null(vm.DetectedDraft);
        Assert.Equal("磁盘内容", File.ReadAllText(path));
        Assert.Equal("磁盘内容", vm.Markdown);
    }

    [Fact]
    public async Task SaveClearsRecoveryDraft()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("s.md");
        await File.WriteAllTextAsync(path, "旧");
        await drafts.SaveDraftAsync(path, "未保存草稿");
        await vm.OpenPathAsync(path);

        await vm.SaveAsync();

        Assert.Null(drafts.TryReadDraft(path));
    }

    [Fact]
    public void RestoreDraftAsUnsaved_LoadsDraftAsNewDocument()
    {
        var (vm, drafts) = CreateVm();
        var entry = new DraftEntry(TempPath("来源.md"), "独立草稿内容", DateTime.Now);

        vm.RestoreDraftAsUnsaved(entry);

        Assert.False(vm.HasPath);
        Assert.Equal("独立草稿内容", vm.Markdown);
        Assert.True(vm.IsDirty);
        Assert.False(File.Exists(TempPath("来源.md")));
        Assert.Null(drafts.ListDrafts().FirstOrDefault(d => d.Markdown == "独立草稿内容"));
    }

    [Fact]
    public async Task ListDrafts_ReturnsSavedDrafts()
    {
        var (vm, drafts) = CreateVm();
        await drafts.SaveDraftAsync(TempPath("甲.md"), "甲草稿");
        await drafts.SaveDraftAsync(TempPath("乙.md"), "乙草稿");

        var draftsList = vm.ListDrafts();

        Assert.Equal(2, draftsList.Count);
    }
}
