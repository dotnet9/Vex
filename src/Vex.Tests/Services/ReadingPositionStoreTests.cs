using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ReadingPositionStoreTests : IDisposable
{
    private readonly string _root;
    private readonly List<WorkbenchViewModel> _sessions = [];

    public ReadingPositionStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-reading-position-tests", Guid.NewGuid().ToString("N"));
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
            recentFolders: new Vex.Core.Services.RecentFolderStore(),
            readingPositions: new ReadingPositionStore(Path.Combine(_root, "reading-positions.json")),
            documentHistory: new DocumentHistoryStore(Path.Combine(_root, "history")),
            quickNotes: new Vex.Core.Services.QuickNoteService(Path.Combine(_root, "quick-notes.md")));
        _sessions.Add(vm);
        return vm;
    }

    [Fact]
    public void RecordThenReadRoundTripsPerFile()
    {
        var store = new ReadingPositionStore(Path.Combine(_root, "positions.json"));
        var first = Path.Combine(_root, "a.md");
        var second = Path.Combine(_root, "b.md");
        store.Record(first, 420);
        store.Record(second, 7);
        store.Flush();

        Assert.Equal(420, store.TryRead(first));
        Assert.Equal(7, store.TryRead(second));

        var reloaded = new ReadingPositionStore(Path.Combine(_root, "positions.json"));
        Assert.Equal(420, reloaded.TryRead(first));
        Assert.Null(reloaded.TryRead(Path.Combine(_root, "missing.md")));
    }

    [Fact]
    public void PathCaseIsNormalizedOnWindows()
    {
        var store = new ReadingPositionStore(Path.Combine(_root, "case.json"));
        var path = Path.Combine(_root, "Doc.md");
        store.Record(path, 12);
        Assert.Equal(12, store.TryRead(path.ToLowerInvariant()));
    }

    [Fact]
    public void RemoveDropsEntryAndPersists()
    {
        var path = Path.Combine(_root, "Doc.md");
        var store = new ReadingPositionStore(Path.Combine(_root, "removed.json"));
        store.Record(path, 3);
        store.Remove(path);
        store.Flush();
        Assert.Null(store.TryRead(path));
    }

    [Fact]
    public void CapacityEvictsOldestEntries()
    {
        var store = new ReadingPositionStore(Path.Combine(_root, "cap.json"));
        for (var index = 0; index < 220; index++)
        {
            store.Record(Path.Combine(_root, $"f{index}.md"), index);
        }
        store.Flush();
        Assert.Null(store.TryRead(Path.Combine(_root, "f0.md")));
        Assert.Equal(219, store.TryRead(Path.Combine(_root, "f219.md")));
    }

    [Fact]
    public async Task OpeningDocumentLoadsRecordedOffsetAsPending()
    {
        var vm = CreateVm();
        var path = Path.Combine(_root, "notes.md");
        await File.WriteAllTextAsync(path, "one\ntwo\nthree", TestContext.Current.CancellationToken);
        vm.ReadingPositions.Record(path, 8);

        await vm.OpenPathAsync(path);
        Assert.Equal(8, vm.ConsumePendingReadingOffset());
        Assert.Null(vm.ConsumePendingReadingOffset());

        await vm.OpenPathAsync(path);
        Assert.Equal(8, vm.ConsumePendingReadingOffset());
    }

    [Fact]
    public async Task RecordReadingPositionRequiresPathAndClampsOffset()
    {
        var vm = CreateVm();
        vm.RecordReadingPosition(50);
        Assert.Null(vm.ConsumePendingReadingOffset());

        var path = Path.Combine(_root, "clamp.md");
        await File.WriteAllTextAsync(path, "short", TestContext.Current.CancellationToken);
        await vm.OpenPathAsync(path);
        vm.RecordReadingPosition(9999);
        vm.ReadingPositions.Flush();
        Assert.Equal(5, vm.ReadingPositions.TryRead(path));
    }
}
