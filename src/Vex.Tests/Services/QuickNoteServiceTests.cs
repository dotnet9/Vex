using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class QuickNoteServiceTests : IDisposable
{
    private readonly string _root;

    public QuickNoteServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-quick-note-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    [Fact]
    public void AppendSkipsBlankContent()
    {
        var service = new QuickNoteService(Path.Combine(_root, "notes.md"));
        Assert.False(service.Append("   "));
        Assert.False(service.Append(""));
        Assert.False(File.Exists(Path.Combine(_root, "notes.md")));
    }

    [Fact]
    public void AppendThenReadRoundTripsCards()
    {
        var service = new QuickNoteService(Path.Combine(_root, "notes.md"));
        service.Append("第一张卡片", new DateTime(2027, 1, 1, 9, 5, 0));
        service.Append("第二张\n多行内容", new DateTime(2027, 1, 1, 10, 30, 0));
        var cards = service.ReadAll();
        Assert.Equal(2, cards.Count);
        Assert.Equal("2027-01-01 09:05", cards[0].TimestampText);
        Assert.Equal("第一张卡片", cards[0].Content);
        Assert.Equal("2027-01-01 10:30", cards[1].TimestampText);
        Assert.Contains("多行内容", cards[1].Content);
    }

    [Fact]
    public void ParseCardsHandlesEmptyAndMalformedContent()
    {
        Assert.Empty(QuickNoteService.ParseCards(""));
        Assert.Empty(QuickNoteService.ParseCards("无卡片头的普通文本"));
        var cards = QuickNoteService.ParseCards("## 2027-01-01 08:00\n想法\n\n无头行\n## 2027-01-02 09:00\n后续");
        Assert.Equal(2, cards.Count);
        Assert.Contains("无头行", cards[0].Content);
        Assert.Equal("后续", cards[1].Content);
    }

    [Fact]
    public void ClearRemovesStorage()
    {
        var service = new QuickNoteService(Path.Combine(_root, "notes.md"));
        service.Append("临时");
        service.Clear();
        Assert.Empty(service.ReadAll());
    }

    [Fact]
    public void DraftRoundTripsAndClears()
    {
        var service = new QuickNoteService(Path.Combine(_root, "notes.md"));
        Assert.Empty(service.ReadDraft());
        service.SaveDraft("未提交的草稿");
        Assert.Equal("未提交的草稿", service.ReadDraft());
        service.ClearDraft();
        Assert.Empty(service.ReadDraft());
    }

    [Fact]
    public void ExistsReflectsAppendStorage()
    {
        var service = new QuickNoteService(Path.Combine(_root, "notes.md"));
        Assert.False(service.Exists);
        service.Append("第一条");
        Assert.True(service.Exists);
        service.Clear();
        Assert.False(service.Exists);
    }
}
