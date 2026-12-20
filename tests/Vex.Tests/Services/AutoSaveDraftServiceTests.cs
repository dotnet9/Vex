using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class AutoSaveDraftServiceTests : IDisposable
{
    private readonly string _drafts;

    public AutoSaveDraftServiceTests()
    {
        _drafts = Path.Combine(Path.GetTempPath(), "vex-draft-tests", Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_drafts)) Directory.Delete(_drafts, recursive: true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("same.md")]
    public async Task SessionsDoNotOverwriteOrClearEachOther(string? name)
    {
        var first = new AutoSaveDraftService(_drafts);
        var second = new AutoSaveDraftService(_drafts);
        var path = name is null ? null : Path.Combine(_drafts, name);
        await Task.WhenAll(first.SaveDraftAsync(path, "one"), second.SaveDraftAsync(path, "two"));
        Assert.Equal(2, first.ListDrafts().Count);
        Assert.Equal("one", first.TryReadDraft(path)?.Markdown);
        var stale = second.TryReadDraft(path)!;
        await second.SaveDraftAsync(path, "updated");
        first.DeleteEntry(stale);
        first.ClearDraft(path);
        Assert.Equal("updated", Assert.Single(second.ListDrafts()).Markdown);
    }

    [Fact]
    public async Task LegacyUntitledDraftSurvivesAnotherSessionsSave()
    {
        Directory.CreateDirectory(_drafts);
        var service = new AutoSaveDraftService(_drafts);
        var old = Path.Combine(_drafts, "old.draft.json");
        await File.WriteAllTextAsync(old, """{"SessionId":"old","FilePath":"","Markdown":"legacy","SavedAtTicks":1}""");
        var entry = service.TryReadDraft(null)!;
        Assert.Equal("legacy", entry.Markdown);
        await service.SaveDraftAsync(null, "now");
        service.DeleteEntry(entry);
        Assert.False(File.Exists(old));
        Assert.Equal("now", Assert.Single(service.ListDrafts()).Markdown);
    }

    [Fact]
    public async Task SaveDraftAsync_WritesRecoverableEntry()
    {
        var service = new AutoSaveDraftService(_drafts);
        var path = Path.Combine(_drafts, "doc.md");

        await service.SaveDraftAsync(path, "草稿正文");

        var entry = service.TryReadDraft(path);
        Assert.NotNull(entry);
        Assert.Equal(path, entry!.FilePath);
        Assert.Equal("草稿正文", entry.Markdown);
    }

    [Fact]
    public async Task SaveDraftAsync_UntitledUsesStableIdentity()
    {
        var service = new AutoSaveDraftService(_drafts);

        await service.SaveDraftAsync(null, "未命名草稿");

        var entry = service.TryReadDraft(null);
        Assert.NotNull(entry);
        Assert.Equal("未命名草稿", entry!.Markdown);
    }

    [Fact]
    public async Task SaveDraftAsync_SamePathOverwrites()
    {
        var service = new AutoSaveDraftService(_drafts);
        var path = Path.Combine(_drafts, "doc.md");

        await service.SaveDraftAsync(path, "第一版");
        await service.SaveDraftAsync(path, "第二版");

        var entries = service.ListDrafts();
        Assert.Equal(1, entries.Count);
        Assert.Equal("第二版", entries[0].Markdown);
    }

    [Fact]
    public void TryReadDraft_MissingReturnsNull()
    {
        var service = new AutoSaveDraftService(_drafts);
        Assert.Null(service.TryReadDraft(Path.Combine(_drafts, "never.md")));
        Assert.Null(service.TryReadDraft(null));
    }

    [Fact]
    public async Task ListDrafts_SkipsCorruptPayload()
    {
        var service = new AutoSaveDraftService(_drafts);
        var path = Path.Combine(_drafts, "doc.md");
        await service.SaveDraftAsync(path, "正文");
        var corrupt = Path.Combine(_drafts, "corrupt.draft.json");
        await File.WriteAllTextAsync(corrupt, "{ 不是 JSON ");

        var entries = service.ListDrafts();

        Assert.Equal(1, entries.Count);
        Assert.Equal("正文", entries[0].Markdown);
        var entry = service.TryReadDraft(path);
        Assert.NotNull(entry);
        Assert.Equal("正文", entry!.Markdown);
    }

    [Fact]
    public async Task ClearDraft_RemovesEntry()
    {
        var service = new AutoSaveDraftService(_drafts);
        var path = Path.Combine(_drafts, "doc.md");
        await service.SaveDraftAsync(path, "待清除");

        service.ClearDraft(path);

        Assert.Null(service.TryReadDraft(path));
        Assert.Empty(service.ListDrafts());
    }

    [Fact]
    public async Task ListDrafts_SeparatesSessionsByPath()
    {
        var service = new AutoSaveDraftService(_drafts);
        var pathA = Path.Combine(_drafts, "a.md");
        var pathB = Path.Combine(_drafts, "b.md");

        await service.SaveDraftAsync(pathA, "甲");
        await service.SaveDraftAsync(pathB, "乙");

        var entries = service.ListDrafts();
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Markdown == "甲");
        Assert.Contains(entries, e => e.Markdown == "乙");
    }

    [Fact]
    public async Task ListDrafts_OrdersNewestFirst()
    {
        var service = new AutoSaveDraftService(_drafts);

        await service.SaveDraftAsync(Path.Combine(_drafts, "a.md"), "较早");
        await Task.Delay(50);
        await service.SaveDraftAsync(Path.Combine(_drafts, "b.md"), "较新");

        var entries = service.ListDrafts();
        Assert.Equal(["较新", "较早"], entries.Select(e => e.Markdown).ToArray());
    }
}
