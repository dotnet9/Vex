using CodeWF.Avalonia.Markdown.Streaming;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 流式节奏器算法契约（时钟由调用方注入，全确定性）：EMA 释放速率、积压直通、
/// 滞留强制放行、Finish 排空、字素簇边界、三档位窗口。口径对齐 docs/流式规则.md §6。
/// 注意设计行为：首帧 Tick 只建立时间轴（delta=0）不释放，测试均先 prime 一帧。
/// </summary>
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
        pacer.Tick(Ms(200)); // prime：建立时间轴

        // 目标滞留 120ms：积压 900 字符 → 释放速率 ≥7.5 字符/ms，16ms 帧放约 120，
        // 而非一次 900 全量（直通阈值 4096 未触发）。
        var first = pacer.Tick(Ms(216));
        Assert.True(first.Length > 0 && first.Length < 900, $"first={first.Length}");
        Assert.True(pacer.BacklogLength > 0);
    }

    [Fact]
    public void BacklogAboveBypassThresholdReleasesInOneTick()
    {
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('x', 5_000), Ms(0)); // > 4096 直通阈值

        var released = pacer.Tick(Ms(16));
        Assert.Equal(5_000, released.Length);
        Assert.Equal(0, pacer.BacklogLength);
        Assert.True(pacer.IsDrained);
    }

    [Fact]
    public void SlowArrivalStillDrainsByLagRateNotByArrivalRate()
    {
        // 到达慢（5 字符/200ms），积压 1200 → 滞留速率 1200/120=10 字符/ms 更大，
        // 释放按滞留走：200ms 帧放 2000 → 全量排空，而非按到达率挤牙膏。
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push(new string('a', 1_200), Ms(0));
        pacer.Tick(Ms(16)); // prime
        pacer.Push(new string('b', 5), Ms(200));
        var released = pacer.Tick(Ms(216));
        Assert.True(released.Length >= 1_200, $"released={released.Length}");
    }

    [Fact]
    public void ChunksOlderThanMaxLagAreForcedIntoCurrentFrame()
    {
        // 目标滞留放大到 1000ms：早于 400ms 滞留上限的分片按滞留速率（很小）走；
        // 推进到 401ms 后超过 MaxLag 被强制纳入当帧。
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
        pacer.Tick(Ms(0)); // prime

        // 结束后积压在约 350ms 内排空：1000 字符 / 350ms ≈ 2.86 字符/ms。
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
        // 😀 代理对 + 👍🏽 组合序列：排空时必须整簇交付。
        var pacer = new MarkdownStreamPacer(Ms(120));
        pacer.Push("😀👍🏽ab", Ms(0));
        pacer.Finish();
        pacer.Tick(Ms(0)); // prime
        var released = pacer.Tick(Ms(350));
        Assert.Equal("😀👍🏽ab", released);
    }

    [Fact]
    public void TinyQuotaStillDeliversWholeCluster()
    {
        // 配额恰为 1（700 字符积压 × 10s 滞留 × 16ms 帧 = 1.12 字符）时，首簇 😀
        // （2 char 代理对）必须整簇交付——不按 char 劈成半个代理对。
        var pacer = new MarkdownStreamPacer(Ms(10_000));
        pacer.Push("😀" + new string('a', 699), Ms(0));
        pacer.Tick(Ms(16)); // prime

        var released = pacer.Tick(Ms(32)); // carry = 0.07 × 16 = 1.12 → 配额 1
        Assert.Equal("😀", released);
        Assert.Equal(2, pacer.RevealedLength); // 整簇计数（2 char），不是 1
    }

    [Fact]
    public void PresetTargetLagControlsReleasePace()
    {
        // 档位行为差异用可观测量断言：同积压同帧长下，目标滞留越短释放越多。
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
        // 大滞留目标（1000ms）：释放按「当前积压/目标滞留」走且随积压收缩衰减——
        // 334ms 帧放 334（积压 1000 → 1 字符/ms），16ms 帧放 10（积压 666 → 0.666/ms）。
        // 形成「偏移 0-334 → 350ms、偏移 334-344 → 366ms」两批登记。
        var pacer = new MarkdownStreamPacer(Ms(1_000));
        pacer.Push(new string('a', 1_000), Ms(0));
        pacer.Tick(Ms(16)); // prime：时间轴从 16ms 起算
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
        pacer.Tick(Ms(16)); // delta=0 首帧，仅建立时间轴
        pacer.Reset();

        Assert.Equal(0, pacer.BacklogLength);
        Assert.Equal(0, pacer.RevealedLength);
        Assert.False(pacer.IsFinished);

        // 重置保留节拍轴（lastTick 仍在 16）：先空转 prime 到 1000，再推入新流，
        // 排空速率 3/350ms 在 1350 处一步放完。
        pacer.Tick(Ms(1_000));
        pacer.Push("xyz", Ms(1_000));
        pacer.Finish();
        var released = pacer.Tick(Ms(1_350));
        Assert.Equal("xyz", released);
    }
}
