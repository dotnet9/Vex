using Vex.Core.Ai;
using Xunit;

namespace Vex.Core.Tests;

public sealed class SseParserTests
{
    [Fact]
    public void FeedExtractsSingleDataEvent()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "hello" }, parser.Feed("data: hello\n\n"));
    }

    [Fact]
    public void FlushEmitsPendingDataWithoutTrailingBlankLine()
    {
        var parser = new SseParser();
        Assert.Empty(parser.Feed("data: hello"));
        Assert.Equal(new[] { "hello" }, parser.Flush());
    }

    [Fact]
    public void LineSplitAcrossFeedsStaysIntact()
    {
        var parser = new SseParser();
        Assert.Empty(parser.Feed("data: he"));
        Assert.Equal(new[] { "hello" }, parser.Feed("llo\n\n"));
    }

    [Fact]
    public void CrlfPairsAreConsumedAsSingleTerminator()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "a\nb" }, parser.Feed("data: a\r\ndata: b\r\n\r\n"));
    }

    [Fact]
    public void LoneCarriageReturnActsAsLineTerminator()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "a\nb" }, parser.Feed("data: a\rdata: b\r\r"));
    }

    [Fact]
    public void CarriageReturnNewlinePairSplitAcrossFeedsIsConsumed()
    {
        var parser = new SseParser();
        Assert.Empty(parser.Feed("data: a\r"));
        Assert.Equal(new[] { "a", "b" }, parser.Feed("\ndata: b\n\n"));
    }

    [Fact]
    public void MultiLineDataIsJoinedWithNewline()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "a\nb" }, parser.Feed("data: a\ndata: b\n\n"));
    }

    [Fact]
    public void CommentEventAndIdLinesAreIgnored()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "v" }, parser.Feed(": ping\nevent: add\nid: 1\ndata: v\n\n"));
    }

    [Fact]
    public void BareDataFieldWithoutColonIsIgnored()
    {
        var parser = new SseParser();
        Assert.Empty(parser.Feed("data\n\n"));
        Assert.Equal(new[] { "v" }, parser.Feed("data: v\n\n"));
    }

    [Fact]
    public void SpaceAfterColonIsOptional()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "v" }, parser.Feed("data:v\n\n"));
    }

    [Fact]
    public void MultipleEventsInOneFeedAreReturnedInOrder()
    {
        var parser = new SseParser();
        Assert.Equal(new[] { "1", "2" }, parser.Feed("data: 1\n\ndata: 2\n\n"));
    }

    [Fact]
    public void BlankLinesWithoutDataProduceNoEvents()
    {
        var parser = new SseParser();
        Assert.Empty(parser.Feed("\n\n\n"));
        Assert.Empty(parser.Flush());
    }
}
