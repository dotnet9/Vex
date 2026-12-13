using System.Diagnostics;
using Avalonia.Threading;
using Vex.Core.Motion;

internal static class LayoutSettle
{
        public static void Run()
    {
        var deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
        while (WidthAnimator.RunningCount > 0 && Stopwatch.GetTimestamp() < deadline)
        {
            Thread.Sleep(10);
            Dispatcher.UIThread.RunJobs();
        }
        Dispatcher.UIThread.RunJobs();
    }
}
