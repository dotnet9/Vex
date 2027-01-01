using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class DocumentHistoryStoreTests : IDisposable
{
    private readonly string _root;
    private readonly List<WorkbenchViewModel> _sessions = [];

    public DocumentHistoryStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-document-history-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        foreach (var vm in _sessions) vm.StopWatching();
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateVm()
    {
        var vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService(),
            documentHistory: new DocumentHistoryStore(Path.Combine(_root, "history")));
        _sessions.Add(vm);
        return vm;
    }

    [Fact]
    public void RecordListReadRoundTrip()
    {
        var store = new DocumentHistoryStore(Path.Combine(_root, "history"));
        var path = Path.Combine(_root, "notes.md");
        store.Record(path, "first");
        store.Record(path, "second");
        var entries = store.List(path);
        Assert.Equal(2, entries.Count);
        Assert.Equal("second", store.Read(path, entries[0]));
        Assert.Equal("first", store.Read(path, entries[1]));
    }

    [Fact]
    public void DuplicateTimestampIsSkipped()
    {
        var store = new DocumentHistoryStore(Path.Combine(_root, "history"));
        var path = Path.Combine(_root, "notes.md");
        var stamp = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Local);
        store.Record(path, "same", stamp);
        store.Record(path, "overwritten-content-never-lands", stamp);
        var entries = store.List(path);
        Assert.Single(entries);
        Assert.Equal("same", store.Read(path, entries[0]));
    }

    [Fact]
    public void PruneKeepsNewestFifty()
    {
        var store = new DocumentHistoryStore(Path.Combine(_root, "history"));
        var path = Path.Combine(_root, "churn.md");
        var directory = store.EntryDirectory(path);
        Directory.CreateDirectory(directory);
        for (var index = 0; index < 55; index++)
        {
            var stamp = DateTime.UtcNow.AddMinutes(index - 60).ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture);
            File.WriteAllText(Path.Combine(directory, stamp + ".md"), "v" + index);
        }
        store.Record(path, "latest");
        var entries = store.List(path);
        Assert.Equal(DocumentHistoryStore.MaxEntriesPerFile, entries.Count);
        Assert.Equal("latest", store.Read(path, entries[0]));
    }

    [Fact]
    public void ClearRemovesAllEntries()
    {
        var store = new DocumentHistoryStore(Path.Combine(_root, "history"));
        var path = Path.Combine(_root, "notes.md");
        store.Record(path, "one");
        store.Clear(path);
        Assert.Empty(store.List(path));
    }

    [Fact]
    public void DiffLinesMarksCommonAndChangedRegions()
    {
        var diff = DocumentHistoryDiff.DiffLines("a\nb\nc\nd", "a\nb\nX\nd");
        Assert.Contains(diff, line => line.Kind == "del" && line.Text == "c");
        Assert.Contains(diff, line => line.Kind == "add" && line.Text == "X");
        Assert.Equal("a", diff[0].Text);
        Assert.Equal("ctx", diff[0].Kind);
        Assert.Equal("d", diff[^1].Text);
    }

    [Fact]
    public void DiffLinesIdenticalContentHasNoMarks()
    {
        var diff = DocumentHistoryDiff.DiffLines("same\ntext", "same\ntext");
        Assert.All(diff, line => Assert.Equal("ctx", line.Kind));
        Assert.Equal(2, diff.Count);
    }

    [Fact]
    public async Task OpenDocumentHistoryRequiresPathAndListsAfterSave()
    {
        var vm = CreateVm();
        vm.OpenDocumentHistory();
        Assert.False(vm.IsHistoryVisible);

        var path = Path.Combine(_root, "story.md");
        await File.WriteAllTextAsync(path, "v1", TestContext.Current.CancellationToken);
        var history = new DocumentHistoryStore(Path.Combine(_root, "history"));
        history.Record(path, "v1");
        await vm.OpenPathAsync(path);
        vm.Markdown = "v2 draft";
        await vm.SaveAsync();
        vm.OpenDocumentHistory();
        Assert.True(vm.IsHistoryVisible);
        Assert.Equal(2, vm.HistoryEntries.Count);
        Assert.NotNull(vm.SelectedHistoryEntry);
        Assert.NotEmpty(vm.HistoryDiffLines);

        vm.RestoreHistoryEntry(vm.HistoryEntries[^1]);
        Assert.False(vm.IsHistoryVisible);
        Assert.Equal("v1", vm.Markdown);
    }

    [Fact]
    public async Task SwitchingDocumentsSnapshotsUnsavedContentOnce()
    {
        var vm = CreateVm();
        var first = Path.Combine(_root, "first.md");
        var second = Path.Combine(_root, "second.md");
        await File.WriteAllTextAsync(first, "saved", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(second, "other", TestContext.Current.CancellationToken);
        await vm.OpenPathAsync(first);
        var history = new DocumentHistoryStore(Path.Combine(_root, "history"));
        Assert.Empty(history.List(first));

        vm.Markdown = "unsaved edits";
        await vm.OpenPathAsync(second);
        var entries = history.List(first);
        Assert.Single(entries);
        Assert.Equal("unsaved edits", history.Read(first, entries[0]));

        await vm.OpenPathAsync(first);
        Assert.Single(history.List(second));
    }

    [Fact]
    public void PeriodicSnapshotThrottlesToFiveMinutesAndDedupesContent()
    {
        var vm = CreateVm();
        var history = new DocumentHistoryStore(Path.Combine(_root, "history"));
        var path = Path.Combine(_root, "diary.md");
        File.WriteAllText(path, "v1");
        var openTask = vm.OpenPathAsync(path);
        openTask.GetAwaiter().GetResult();

        vm.Markdown = "v2 draft";
        var now = DateTime.UtcNow.AddMinutes(10);
        vm.MaybeSnapshotPeriodicHistory(now);
        Assert.Single(history.List(path));

        vm.MaybeSnapshotPeriodicHistory(now.AddMinutes(1));
        Assert.Single(history.List(path));

        vm.Markdown = "v3 draft";
        vm.MaybeSnapshotPeriodicHistory(now.AddMinutes(1));
        Assert.Single(history.List(path));

        vm.MaybeSnapshotPeriodicHistory(now.AddMinutes(6));
        Assert.Equal(2, history.List(path).Count);
        Assert.Contains("v3 draft", history.Read(path, history.List(path)[0]), StringComparison.Ordinal);
    }
}
