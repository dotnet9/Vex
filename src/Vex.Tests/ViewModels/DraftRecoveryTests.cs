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
    private readonly List<WorkbenchViewModel> _sessions = [];

    public DraftRecoveryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-draft-recovery-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        foreach (var vm in _sessions) vm.StopWatching();
        TestDirectory.Delete(_root);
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
        _sessions.Add(vm);
        return (vm, drafts);
    }

    [Fact]
    public async Task MatchingDraftDoesNotHideASecondSessionAndRecoveryOffKeepsExistingDrafts()
    {
        var (vm, own) = CreateVm();
        var path = TempPath("shared.md");
        await File.WriteAllTextAsync(path, "saved", TestContext.Current.CancellationToken);
        var other = new AutoSaveDraftService(TempPath("Drafts"));
        await other.SaveDraftAsync(path, "unsaved");
        await own.SaveDraftAsync(path, "saved");
        vm.SetRecoveryDrafts(false);
        await vm.OpenPathAsync(path);
        Assert.Null(vm.DetectedDraft);
        Assert.Equal(2, own.ListDrafts().Count);
        vm.SetRecoveryDrafts(true);
        await vm.OpenPathAsync(path);
        Assert.Equal("unsaved", vm.DetectedDraft?.Markdown);
    }

    [Fact]
    public async Task LegacyNewDocumentEncodingAndLineEndingsReachTheFile()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var (vm, _) = CreateVm();
        vm.SetDocumentDefaults("GB18030", "CRLF");
        vm.ImportDocument("中文\n扩展𠀀");
        var path = TempPath("legacy.md");
        await vm.SaveAsAsync(path);
        Assert.Equal(System.Text.Encoding.GetEncoding("GB18030").GetBytes("中文\r\n扩展𠀀"), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.False(vm.Store.HasExternalChanges());
    }

    [Fact]
    public async Task WindowsShareRecoveryLocationWithoutSharingDocumentsOrWrites()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("shared.md");
        await File.WriteAllTextAsync(path, "disk");
        vm.SetDocumentDefaults("utf-8-bom", "system");
        var second = vm.CreateWindowSession();
        _sessions.Add(second);
        Assert.Equal("utf-8-bom", second.DefaultEncoding);
        await vm.OpenPathAsync(path);
        await second.OpenPathAsync(path);
        vm.SetMarkdown("first");
        second.SetMarkdown("second");
        await Task.WhenAll(vm.FlushDraftNow(), second.FlushDraftNow());
        Assert.Equal(2, drafts.ListDrafts().Count);
        await vm.SaveAsync();
        Assert.Equal("second", Assert.Single(drafts.ListDrafts()).Markdown);
        await Assert.ThrowsAsync<DocumentConflictException>(second.SaveAsync);
        Assert.True(second.IsDirty);
        Assert.Equal("first", await File.ReadAllTextAsync(path));
        vm.StopWatching();
        second.StopWatching();
    }

    [Fact]
    public async Task NewlineConversionDoesNotCauseFalseExternalConflictOrLossySave()
    {
        var path = TempPath("newlines.md");
        await File.WriteAllTextAsync(path, "one\r\ntwo");
        var store = new DocumentStore { NewlineMode = "lf" };
        await store.OpenAsync(path);
        Assert.False(store.HasExternalChanges());
        await store.SaveAsync(path, "one\r\nchanged");
        Assert.Equal("one\nchanged", await File.ReadAllTextAsync(path));
        Assert.False(store.HasExternalChanges());
        await Assert.ThrowsAsync<System.Text.EncoderFallbackException>(() => store.SaveAsync(path, "中文", System.Text.Encoding.ASCII));
        Assert.Equal("one\nchanged", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task GuidePreservesDirtyDocumentEncodingAndBothHistoryDirections()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("bom.md");
        await File.WriteAllTextAsync(path, "original", new System.Text.UTF8Encoding(true));
        await vm.OpenPathAsync(path);
        vm.SetMarkdown("first");
        vm.SetMarkdown("second");
        vm.Store.TryUndo();
        var saved = vm.Store.SavedAtUtc;
        vm.StartGuide();
        vm.StartGuide();
        vm.SetMarkdown("demo");
        await vm.FlushDraftNow();
        await vm.SaveAsAsync(path);
        Assert.Empty(drafts.ListDrafts());
        Assert.Equal("original", await File.ReadAllTextAsync(path));
        vm.ExitGuide();
        vm.ExitGuide();
        Assert.Equal(path, vm.FilePath);
        Assert.Equal("first", vm.Markdown);
        Assert.Equal("original", vm.Store.SavedBaseline);
        Assert.Equal(saved, vm.Store.SavedAtUtc);
        Assert.True(vm.IsDirty);
        Assert.Equal("second", vm.Store.TryRedo()!.Markdown);
        Assert.Equal("first", vm.Store.TryUndo()!.Markdown);
        Assert.Equal("original", vm.Store.TryUndo()!.Markdown);
        Assert.False(vm.IsDirty);
        vm.SetMarkdown("changed");
        await vm.SaveAsync();
        Assert.True((await File.ReadAllBytesAsync(path)).AsSpan().StartsWith(System.Text.Encoding.UTF8.Preamble));
        vm.StopWatching();
    }

    [Fact]
    public async Task ImportStartsDirtyAndNewFilesUseDefaultEncoding()
    {
        var (vm, _) = CreateVm();
        vm.SetDocumentDefaults("utf-8-bom", "system");
        vm.ImportDocument("# import");
        Assert.True(vm.IsDirty);
        Assert.False(vm.HasPath);
        Assert.Equal("", vm.Store.SavedBaseline);
        var path = TempPath("import.md");
        await vm.SaveAsAsync(path);
        Assert.False(vm.IsDirty);
        Assert.True((await File.ReadAllBytesAsync(path)).AsSpan().StartsWith(System.Text.Encoding.UTF8.Preamble));
        File.Delete(path);
        await Assert.ThrowsAsync<FileNotFoundException>(() => vm.ReopenAsync(path, System.Text.Encoding.Unicode));
        Assert.Equal("# import", vm.Markdown);
        Assert.Equal(65001, vm.Store.Encoding.CodePage);
        vm.StopWatching();
    }

    [Fact]
    public async Task FailedDraftCanRetryAndDisabledRecoveryDoesNotWrite()
    {
        var (vm, drafts) = CreateVm();
        vm.SetRecoveryDrafts(false);
        vm.SetMarkdown("first");
        await vm.FlushDraftNow();
        Assert.Empty(drafts.ListDrafts());
        var blocked = TempPath("Drafts");
        await File.WriteAllTextAsync(blocked, "");
        vm.SetRecoveryDrafts(true);
        await Assert.ThrowsAnyAsync<IOException>(vm.FlushDraftNow);
        Assert.True(vm.DraftWriteFailed);
        File.Delete(blocked);
        await vm.FlushDraftNow();
        Assert.False(vm.DraftWriteFailed);
        vm.NewDocument();
        vm.SetMarkdown("second");
        await vm.FlushDraftNow();
        Assert.Equal(2, drafts.ListDrafts().Count);
        vm.SetRecoveryDrafts(false);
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
        Assert.NotNull(drafts.TryReadDraft(path));
        await vm.FlushDraftNow();
        Assert.Equal("草稿正文", drafts.TryReadDraft(null)?.Markdown);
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

    [Fact]
    public async Task TwoWindowSessionsRecoverTheirOwnUntitledDraftsIndependently()
    {
        var (vm, drafts) = CreateVm();
        var firstWindow = vm.CreateWindowSession();
        _sessions.Add(firstWindow);
        var secondWindow = vm.CreateWindowSession();
        _sessions.Add(secondWindow);
        firstWindow.NewDocument();
        firstWindow.SetMarkdown("甲的编辑");
        secondWindow.NewDocument();
        secondWindow.SetMarkdown("乙的编辑");
        await Task.WhenAll(firstWindow.FlushDraftNow(), secondWindow.FlushDraftNow());
        Assert.Equal(2, drafts.ListDrafts().Count);

        var restoredFirst = vm.CreateWindowSession();
        _sessions.Add(restoredFirst);
        var restoredSecond = vm.CreateWindowSession();
        _sessions.Add(restoredSecond);
        var entries = restoredFirst.ListDrafts();
        Assert.Equal(2, entries.Count);
        restoredFirst.RestoreDraftAsUnsaved(entries.Single(entry => entry.Markdown == "甲的编辑"));
        restoredSecond.RestoreDraftAsUnsaved(entries.Single(entry => entry.Markdown == "乙的编辑"));
        Assert.Equal("甲的编辑", restoredFirst.Markdown);
        Assert.True(restoredFirst.IsDirty);
        Assert.False(restoredFirst.HasPath);
        Assert.Equal("乙的编辑", restoredSecond.Markdown);
        Assert.Equal(2, drafts.ListDrafts().Count);

        var savedPath = TempPath("甲的成稿.md");
        await restoredFirst.SaveAsAsync(savedPath);
        Assert.Equal("甲的编辑", await File.ReadAllTextAsync(savedPath, TestContext.Current.CancellationToken));
        Assert.Equal("乙的编辑", Assert.Single(drafts.ListDrafts()).Markdown);

        var restoredAgain = vm.CreateWindowSession();
        _sessions.Add(restoredAgain);
        restoredAgain.RestoreDraftAsUnsaved(restoredAgain.ListDrafts().Single());
        Assert.Equal("乙的编辑", restoredAgain.Markdown);
        Assert.True(restoredAgain.IsDirty);
    }

    [Fact]
    public async Task RestoredDraftSurvivesImmediateWindowCloseAndRestoresAgain()
    {
        var (vm, drafts) = CreateVm();
        var path = TempPath("来源.md");
        await File.WriteAllTextAsync(path, "磁盘内容", TestContext.Current.CancellationToken);
        await drafts.SaveDraftAsync(path, "待恢复正文");
        await vm.OpenPathAsync(path);
        vm.RestoreDetectedDraft();
        Assert.Equal("待恢复正文", vm.Markdown);

        vm.EndWindowSession();

        Assert.Equal("待恢复正文", drafts.TryReadDraft(path)?.Markdown);
        var (reopened, reopenedDrafts) = CreateVm();
        var entry = reopenedDrafts.ListDrafts().Single(draft => draft.Markdown == "待恢复正文");
        reopened.RestoreDraftAsUnsaved(entry);
        Assert.Equal("待恢复正文", reopened.Markdown);
        Assert.True(reopened.IsDirty);
        Assert.False(reopened.HasPath);
        Assert.NotNull(reopenedDrafts.TryReadDraft(path));
    }
}
