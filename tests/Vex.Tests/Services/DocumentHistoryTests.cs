using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class DocumentHistoryTests
{
    private sealed class FakeClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public void Advance(TimeSpan delta) => _now += delta;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private static DocumentHistory CreateClock(out FakeClock clock)
    {
        clock = new FakeClock(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        return new DocumentHistory(clock);
    }

    [Fact]
    public void Reset_SetsBaseline_DisablesUndoRedo()
    {
        var history = CreateClock(out _);
        history.Reset("基线");
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Null(history.TryUndo());
        Assert.Null(history.TryRedo());
    }

    [Fact]
    public void Record_WithoutReset_InitializesFromFirstRecord()
    {
        var history = CreateClock(out var clock);
        history.Record("第一版");
        clock.Advance(TimeSpan.FromSeconds(2));
        history.Record("第二版");
        Assert.True(history.CanUndo);
        Assert.Equal("第一版", history.TryUndo());
        Assert.Equal("第二版", history.TryRedo());
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void Record_CoalescesRapidTypingIntoSingleStep()
    {
        var history = CreateClock(out var clock);
        history.Reset("A");
        history.Record("AB");
        clock.Advance(TimeSpan.FromMilliseconds(100));
        history.Record("ABC");
        clock.Advance(TimeSpan.FromMilliseconds(100));
        history.Record("ABCD");
        Assert.True(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Equal("A", history.TryUndo());
    }

    [Fact]
    public void Record_SplittingPauseBetweenEdits()
    {
        var history = CreateClock(out var clock);
        history.Reset("A");
        history.Record("AB");
        clock.Advance(TimeSpan.FromSeconds(2));
        history.Record("ABC");
        Assert.Equal("AB", history.TryUndo());
        Assert.Equal("A", history.TryUndo());
    }

    [Fact]
    public void TryUndo_ReenablesRedoAndNewEditTruncatesRedoTail()
    {
        var history = CreateClock(out var clock);
        history.Reset("一");
        clock.Advance(TimeSpan.FromSeconds(2));
        history.Record("一二");
        clock.Advance(TimeSpan.FromSeconds(2));
        history.Record("一二三");
        Assert.Equal("一二", history.TryUndo());
        Assert.True(history.CanRedo);
        clock.Advance(TimeSpan.FromSeconds(2));
        history.Record("一二五");
        Assert.False(history.CanRedo);
        Assert.Null(history.TryRedo());
        Assert.Equal("一二", history.TryUndo());
    }

    [Fact]
    public void Record_AfterUndo_NeverCoalescesAcrossUndoBoundary()
    {
        var history = CreateClock(out var clock);
        history.Reset("一");
        clock.Advance(TimeSpan.FromSeconds(2));
        history.Record("一二");
        Assert.Equal("一", history.TryUndo());
        history.Record("一四");
        Assert.False(history.CanRedo);
        Assert.Equal("一", history.TryUndo());
    }

    [Fact]
    public void MaxStates_TrimsOldest()
    {
        var history = CreateClock(out var clock);
        history.Reset("0");
        for (var i = 1; i <= DocumentHistory.MaxStates + 5; i++)
        {
            clock.Advance(TimeSpan.FromSeconds(2));
            history.Record(i.ToString());
        }
        Assert.Equal((DocumentHistory.MaxStates + 4).ToString(), history.TryUndo());
        var count = 1;
        while (history.CanUndo)
        {
            Assert.NotNull(history.TryUndo());
            count++;
        }
        Assert.Equal(DocumentHistory.MaxStates - 1, count);
    }

    [Fact]
    public void Record_CoalescesAt650msBoundary_WithinCharBudget()
    {
        var history = CreateClock(out var clock);
        history.Reset("A");
        history.Record("AB");
        clock.Advance(TimeSpan.FromMilliseconds(650));
        history.Record("ABC");
        Assert.Equal("A", history.TryUndo());
    }

    [Fact]
    public void Record_SplitsPast650msWindow()
    {
        var history = CreateClock(out var clock);
        history.Reset("A");
        history.Record("AB");
        clock.Advance(TimeSpan.FromMilliseconds(651));
        history.Record("ABC");
        Assert.Equal("AB", history.TryUndo());
        Assert.Equal("A", history.TryUndo());
    }

    [Fact]
    public void Record_CoalescesAt32CharDeltaBoundary()
    {
        var history = CreateClock(out _);
        history.Reset("A");
        history.Record("AB");
        history.Record("AB" + new string('x', 32));
        Assert.Equal("A", history.TryUndo());
    }

    [Fact]
    public void Record_SplitsPast32CharDeltaBoundary()
    {
        var history = CreateClock(out _);
        history.Reset("A");
        history.Record("AB");
        history.Record("AB" + new string('x', 33));
        Assert.Equal("AB", history.TryUndo());
        Assert.True(history.CanRedo);
        Assert.Equal("AB" + new string('x', 33), history.TryRedo());
    }

    [Fact]
    public void Record_SelectionMetadata_RoundTripsThroughUndoRedo()
    {
        var history = CreateClock(out var clock);
        DocumentHistory.TakePendingRestore();
        DocumentHistory.SelectionProbe = _ => (2, 1);
        try
        {
            history.Reset("一");
            clock.Advance(TimeSpan.FromSeconds(2));
            history.Record("一二三");
            clock.Advance(TimeSpan.FromSeconds(2));
            history.Record("一二三四五");

            Assert.Equal("一二三", history.TryUndo());
            var undoRestore = DocumentHistory.TakePendingRestore();
            Assert.Equal("一二三", undoRestore!.Value.Markdown);
            Assert.Equal(2, undoRestore.Value.Start);
            Assert.Equal(1, undoRestore.Value.Length);
            Assert.Null(DocumentHistory.TakePendingRestore());

            Assert.Equal("一二三四五", history.TryRedo());
            var redoRestore = DocumentHistory.TakePendingRestore();
            Assert.Equal("一二三四五", redoRestore!.Value.Markdown);
            Assert.Equal(2, redoRestore.Value.Start);
            Assert.Equal(1, redoRestore.Value.Length);
        }
        finally
        {
            DocumentHistory.SelectionProbe = null;
        }
    }

    [Fact]
    public void Record_Coalesce_RefreshesSelectionMetadata()
    {
        var history = CreateClock(out _);
        DocumentHistory.TakePendingRestore();
        var selection = (2, 1);
        DocumentHistory.SelectionProbe = _ => selection;
        try
        {
            history.Reset("ab");
            history.Record("abc");
            selection = (1, 2);
            history.Record("abcd");
            Assert.Equal("ab", history.TryUndo());
            Assert.Null(DocumentHistory.TakePendingRestore());
            Assert.Equal("abcd", history.TryRedo());
            var redoRestore = DocumentHistory.TakePendingRestore();
            Assert.Equal(1, redoRestore!.Value.Start);
            Assert.Equal(2, redoRestore.Value.Length);
        }
        finally
        {
            DocumentHistory.SelectionProbe = null;
        }
    }

    [Fact]
    public void Record_DropsSelectionMetadata_OutOfRange()
    {
        var history = CreateClock(out var clock);
        DocumentHistory.TakePendingRestore();
        DocumentHistory.SelectionProbe = _ => (99, 4);
        try
        {
            history.Reset("一二三");
            clock.Advance(TimeSpan.FromSeconds(2));
            history.Record("一二三四五");
            Assert.Equal("一二三", history.TryUndo());
            Assert.Null(DocumentHistory.TakePendingRestore());
        }
        finally
        {
            DocumentHistory.SelectionProbe = null;
        }
    }

    [Fact]
    public void Record_SurvivesSelectionProbeFailure()
    {
        var history = CreateClock(out var clock);
        DocumentHistory.TakePendingRestore();
        DocumentHistory.SelectionProbe = _ => throw new InvalidOperationException("probe");
        try
        {
            history.Reset("一");
            clock.Advance(TimeSpan.FromSeconds(2));
            history.Record("一二");
            Assert.True(history.CanUndo);
            Assert.Equal("一", history.TryUndo());
            Assert.Null(DocumentHistory.TakePendingRestore());
        }
        finally
        {
            DocumentHistory.SelectionProbe = null;
        }
    }

    [Fact]
    public void LocateChange_FindsReplacedMiddle()
    {
        var change = DocumentHistory.LocateChange("前言旧词后记", "前言新词后记");
        Assert.Equal(2, change.Offset);
        Assert.Equal(1, change.Length);
    }

    [Fact]
    public void LocateChange_FindsTrailingInsert()
    {
        var change = DocumentHistory.LocateChange("正文", "正文新增");
        Assert.Equal(2, change.Offset);
        Assert.Equal(0, change.Length);
    }

    [Fact]
    public void LocateChange_FindsLeadingDelete()
    {
        var change = DocumentHistory.LocateChange("开头正文", "正文");
        Assert.Equal(0, change.Offset);
        Assert.Equal(2, change.Length);
    }
}

[Collection("VexSequential")]
public sealed class DocumentStoreHistoryTests : IDisposable
{
    private readonly string _root;

    public DocumentStoreHistoryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-store-history-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string TempPath(string name) => Path.Combine(_root, name);

    [Fact]
    public void UpdateContent_ThenUndo_RestoresPreviousAndRedoReapplies()
    {
        var store = new DocumentStore();
        store.LoadNew("初稿");
        store.UpdateContent("初稿改");

        Assert.True(store.CanUndo);
        var undo = store.TryUndo();
        Assert.NotNull(undo);
        Assert.Equal("初稿", store.Markdown);
        Assert.Equal(2, undo!.Offset);
        Assert.True(store.CanRedo);

        var redo = store.TryRedo();
        Assert.NotNull(redo);
        Assert.Equal("初稿改", store.Markdown);
    }

    [Fact]
    public void UpdateContent_SameValue_DoesNotCreateStep()
    {
        var store = new DocumentStore();
        store.LoadNew("正文");
        store.UpdateContent("正文");
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void Undo_ExposesSnapshotSelectionMetadata()
    {
        var store = new DocumentStore();
        DocumentHistory.TakePendingRestore();
        DocumentHistory.SelectionProbe = _ => (1, 1);
        try
        {
            store.LoadNew("初稿");
            store.UpdateContent("初稿二");
            store.CommitContent("初稿二三");
            Assert.NotNull(store.TryUndo());
            var restore = DocumentHistory.TakePendingRestore();
            Assert.Equal("初稿二", restore!.Value.Markdown);
            Assert.Equal(1, restore.Value.Start);
            Assert.Equal(1, restore.Value.Length);
        }
        finally
        {
            DocumentHistory.SelectionProbe = null;
        }
    }

    [Fact]
    public async Task OpenAsync_ResetsHistory()
    {
        var path = TempPath("note.md");
        await File.WriteAllTextAsync(path, "文件内容");
        var store = new DocumentStore();
        store.LoadNew("草稿");
        store.UpdateContent("草稿改");
        Assert.True(store.CanUndo);

        await store.OpenAsync(path);

        Assert.False(store.CanUndo);
        Assert.False(store.CanRedo);
    }

    [Fact]
    public async Task Save_KeepsUndoHistory()
    {
        var path = TempPath("save.md");
        var store = new DocumentStore();
        store.LoadNew("旧稿");
        store.UpdateContent("新稿");

        await store.SaveAsync(path, store.Markdown);

        Assert.True(store.CanUndo);
        var change = store.TryUndo();
        Assert.NotNull(change);
        Assert.Equal("旧稿", store.Markdown);
        Assert.Equal("旧稿", change!.Markdown);
    }

    [Fact]
    public async Task Save_UnchangedContent_DoesNotPushDuplicateStep()
    {
        var path = TempPath("dup.md");
        var store = new DocumentStore();
        store.LoadNew("旧稿");
        store.UpdateContent("新稿");

        await store.SaveAsync(path, store.Markdown);
        Assert.Equal("旧稿", store.TryUndo()!.Markdown);
        Assert.False(store.CanUndo);
    }
}
