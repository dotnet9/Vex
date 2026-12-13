using CodeWF.Avalonia.Markdown.Streaming;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownTypewriterStreamTests
{
    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    [Fact]
    public void BypassSizedDeltaFlowsToTargetInOneTick()
    {
        var document = new MarkdownStreamingDocument();
        using var stream = MarkdownTypewriterStream.AttachManual(document, Ms(120));
        var big = new string('x', 5_000); 

        stream.AppendDelta(big);
        stream.Tick();

        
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

        stream.Tick(); 
        Thread.Sleep(16);
        stream.Tick(); 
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

        
        var deadline = Environment.TickCount64 + 5_000;
        while (!stream.IsCompleted && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(30);
            stream.Tick();
        }

        Assert.True(stream.IsCompleted);
        Assert.True(completed.Task.Wait(TimeSpan.FromSeconds(5)));
        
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
        
        var deadline = Environment.TickCount64 + 5_000;
        while (document.Latest.Source.Length == 0 && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(5);
            stream.Tick();
        }

        Assert.Equal("kept", document.Latest.Source);
        stream.Finish();
        stream.AppendDelta("late"); 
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
        stream.AppendDelta(new string('a', 800)); 
        stream.Abort();

        Assert.True(stream.IsCompleted);
        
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
