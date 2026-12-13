using CodeWF.Avalonia.Markdown.Streaming;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownStreamPacerTests
{
    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    [Fact]
    public void FirstTickOnlyEstablishesTimeline()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('a', 300), Ms(0));
        Assert.Equal(string.Empty, pacer.Tick(Ms(16)));
        Assert.Equal(300, pacer.BacklogLength);
    }

    [Fact]
    public void PushThenTickReleasesSmoothlyInsteadOfBursting()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('a', 300), Ms(0));
        pacer.Push(new string('b', 300), Ms(100));
        pacer.Push(new string('c', 300), Ms(200));
        pacer.Tick(Ms(200)); 

        
        
        var first = pacer.Tick(Ms(216));
        Assert.True(first.Length > 0 && first.Length < 900, $"first={first.Length}");
        Assert.True(pacer.BacklogLength > 0);
    }

    [Fact]
    public void BacklogAboveBypassThresholdReleasesInOneTick()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('x', 5_000), Ms(0)); 

        var released = pacer.Tick(Ms(16));
        Assert.Equal(5_000, released.Length);
        Assert.Equal(0, pacer.BacklogLength);
        Assert.True(pacer.IsDrained);
    }

    [Fact]
    public void SlowArrivalStillDrainsByLagRateNotByArrivalRate()
    {
        
        
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('a', 1_200), Ms(0));
        pacer.Tick(Ms(16)); 
        pacer.Push(new string('b', 5), Ms(200));
        var released = pacer.Tick(Ms(216));
        Assert.True(released.Length >= 1_200, $"released={released.Length}");
    }

    [Fact]
    public void ChunksOlderThanMaxLagAreForcedIntoCurrentFrame()
    {
        
        
        var pacer = new MarkdownStreamPacer(Ms(1_000));
        pacer.Push("early", Ms(0));
        pacer.Tick(Ms(16));
        pacer.Tick(Ms(300));
        Assert.True(pacer.BacklogLength > 0);

        pacer.Tick(Ms(401));
        Assert.Equal(0, pacer.BacklogLength);
    }

    [Fact]
    public void FinishDrainsBacklogWithinDrainWindow()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('a', 1_000), Ms(0));
        pacer.Finish();
        pacer.Tick(Ms(0)); 

        
        var released = pacer.Tick(Ms(350));
        Assert.Equal(1_000, released.Length);
        Assert.True(pacer.IsDrained);
    }

    [Fact]
    public void PushAfterFinishIsIgnored()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Finish();
        pacer.Push("late", Ms(10));
        Assert.Equal(0, pacer.BacklogLength);
        Assert.Equal(string.Empty, pacer.Tick(Ms(26)));
    }

    [Fact]
    public void ReleaseNeverSplitsGraphemeClusters()
    {
        
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push("😀👍🏽ab", Ms(0));
        pacer.Finish();
        pacer.Tick(Ms(0)); 
        var released = pacer.Tick(Ms(350));
        Assert.Equal("😀👍🏽ab", released);
    }

    [Fact]
    public void TinyQuotaStillDeliversWholeCluster()
    {
        
        
        var pacer = new MarkdownStreamPacer(Ms(10_000));
        pacer.Push("😀" + new string('a', 699), Ms(0));
        pacer.Tick(Ms(16)); 

        var released = pacer.Tick(Ms(32)); 
        Assert.Equal("😀", released);
        Assert.Equal(2, pacer.RevealedLength); 
    }

    [Fact]
    public void PresetTargetLagControlsReleasePace()
    {
        
        var responsive = new MarkdownStreamPacer(Ms(40));
        responsive.Push(new string('a', 100), Ms(0));
        responsive.Tick(Ms(0));
        var smooth = new MarkdownStreamPacer(Ms(200));
        smooth.Push(new string('a', 100), Ms(0));
        smooth.Tick(Ms(0));

        var r1 = responsive.Tick(Ms(16));
        var s1 = smooth.Tick(Ms(16));
        Assert.True(r1.Length > s1.Length, $"responsive={r1.Length} smooth={s1.Length}");
    }

    [Fact]
    public void PresetEnumCoversThreeLevels()
    {
        Assert.NotNull(new MarkdownStreamPacer(MarkdownStreamPacer.PacingPreset.Responsive));
        Assert.NotNull(new MarkdownStreamPacer(MarkdownStreamPacer.PacingPreset.Balanced));
        Assert.NotNull(new MarkdownStreamPacer(MarkdownStreamPacer.PacingPreset.Smooth));
    }

    [Fact]
    public void RevealHistoryMapsOffsetsToTimes()
    {
        
        
        
        var pacer = new MarkdownStreamPacer(Ms(1_000));
        pacer.Push(new string('a', 1_000), Ms(0));
        pacer.Tick(Ms(16)); 
        var firstTickAt = Ms(350);
        var secondTickAt = Ms(366);
        var first = pacer.Tick(firstTickAt);
        Assert.Equal(334, first.Length);
        var second = pacer.Tick(secondTickAt);
        Assert.Equal(10, second.Length);

        Assert.True(pacer.TryGetRevealTime(0, out var firstAt));
        Assert.Equal(firstTickAt, firstAt);
        Assert.True(pacer.TryGetRevealTime(first.Length, out var secondAt));
        Assert.Equal(secondTickAt, secondAt);
        Assert.False(pacer.TryGetRevealTime(1_000, out _));
    }

    [Fact]
    public void ResetClearsContentButKeepsClockContinuity()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push("abc", Ms(0));
        pacer.Tick(Ms(16)); 
        pacer.Reset();

        Assert.Equal(0, pacer.BacklogLength);
        Assert.Equal(0, pacer.RevealedLength);
        Assert.False(pacer.IsFinished);

        
        
        pacer.Tick(Ms(1_000));
        pacer.Push("xyz", Ms(1_000));
        pacer.Finish();
        var released = pacer.Tick(Ms(1_350));
        Assert.Equal("xyz", released);
    }
}
