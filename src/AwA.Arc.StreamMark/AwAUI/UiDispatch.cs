using System.Diagnostics;
using AwAUI.Threading;
using AwAUI.UI;

namespace StreamMark.AwAUI;

/// <summary>单调时钟，用于流式节拍、渐显动画和防抖。</summary>
internal static class StreamClock
{
    private static readonly long s_start = Stopwatch.GetTimestamp();

    public static TimeSpan Now => Stopwatch.GetElapsedTime(s_start);
}

/// <summary>从后台线程回到 AwAUI UI 线程的统一调度助手。</summary>
internal static class StreamUiDispatch
{
    public static void Post(UIRoot? root, Action action)
    {
        var dispatcher = Reactive.CurrentThreadDispatcher ?? Reactive.DefaultDispatcher;
        if (dispatcher is not null)
        {
            if (dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                dispatcher.Post(action);
            }
            return;
        }
        if (root?.Clock is { } clock)
        {
            clock.Schedule(TimeSpan.Zero, action);
            return;
        }
        action();
    }

    public static bool CheckAccess()
    {
        var dispatcher = Reactive.CurrentThreadDispatcher ?? Reactive.DefaultDispatcher;
        return dispatcher is null || dispatcher.CheckAccess();
    }
}
