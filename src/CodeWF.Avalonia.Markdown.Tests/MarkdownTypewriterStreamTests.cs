using CodeWF.Avalonia.Markdown.Streaming;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 打字机包装的接线契约（手动泵模式，确定性）：AppendDelta→Pacer→Document 链、
/// Finish 排空自动终局、Abort 放弃积压立即终局、Finish 后到达分片忽略。
/// </summary>
public sealed class MarkdownTypewriterStreamTests
{
    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    [Fact]
    public void BypassSizedDeltaFlowsToTargetInOneTick()
    {
        var document = new MarkdownStreamingDocument();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(120));
        var big = new string('x', 5_000); // > 4096 直通阈值

        stream.AppendDelta(big);
        stream.Tick();

        // 释放直通进文档，但文档解析在后台线程——轮询等待快照落地。
        Assert.True(SpinWait.SpinUntil(() => document.Latest.Source == big, TimeSpan.FromSeconds(5)));
        Assert.False(stream.IsCompleted);
    }

    [Fact]
    public void SmallDeltasArePacedNotFlushed()
    {
        var document = new MarkdownStreamingDocument();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(120));
        stream.AppendDelta(new string('a', 200));
        stream.AppendDelta(new string('b', 200));

        stream.Tick(); // prime：建立时间轴
        Thread.Sleep(16);
        stream.Tick(); // 释放速率 ≈ 400/120*16 ≈ 53 字符，远小于全量
        Assert.True(SpinWait.SpinUntil(() => document.Latest.Source.Length > 0, TimeSpan.FromSeconds(5)));
        Assert.True(document.Latest.Source.Length < 400, $"len={document.Latest.Source.Length}");
    }

    [Fact]
    public void FinishDrainsThenCompletesAutomatically()
    {
        var document = new MarkdownStreamingDocument();
        var completed = new TaskCompletionSource();
        document.Completed += (_, _) => completed.TrySetResult();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(120));
        stream.AppendDelta(new string('a', 600));
        stream.Finish();

        // 排空速率 600/350ms ≈ 1.7 字符/ms：连续泵帧至排空（时间轴真实推进）。
        var deadline = Environment.TickCount64 + 5_000;
        while (!stream.IsCompleted && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(30);
            stream.Tick();
        }

        Assert.True(stream.IsCompleted);
        Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5)));
        // 终局快照经后台解析线程发布——轮询等待收敛后再比长度。
        Assert.True(SpinWait.SpinUntil(
            () => document.Latest.Source.Length == 600 && document.Latest.IsComplete,
            TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void DeltasAfterFinishDoNotArrive()
    {
        var document = new MarkdownStreamingDocument();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(1));
        stream.AppendDelta("kept");
        // 小滞留（1ms）下排空速率极高，但需持续泵帧（后台解析也要轮询等待）。
        var deadline = Environment.TickCount64 + 5_000;
        while (document.Latest.Source.Length == 0 && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(5);
            stream.Tick();
        }

        Assert.Equal("kept", document.Latest.Source);
        stream.Finish();
        stream.AppendDelta("late"); // Finish 后到达：被忽略
        stream.Abort();

        Assert.Equal("kept", document.Latest.Source);
        Assert.True(stream.IsCompleted);
    }

    [Fact]
    public void AbortDropsBacklogAndCompletesImmediately()
    {
        var document = new MarkdownStreamingDocument();
        var completed = new TaskCompletionSource();
        document.Completed += (_, _) => completed.TrySetResult();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(120));
        stream.AppendDelta(new string('a', 800)); // 未 Tick，积压在 Pacer
        stream.Abort();

        Assert.True(stream.IsCompleted);
        // 终局经后台解析线程发布——轮询等待事件/快照收敛。
        Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5)));
        Assert.True(SpinWait.SpinUntil(() => document.Latest.IsComplete, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void AttachBindsTargetInstance()
    {
        var document = new MarkdownStreamingDocument();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(120));
        Assert.Same(document, stream.Target);
        Assert.False(stream.IsFinished);
        Assert.False(stream.IsCompleted);
    }
}
