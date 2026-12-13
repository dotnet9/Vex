using System.Diagnostics;
using Avalonia.Threading;

namespace Vex.Core.Motion;

public sealed class WidthAnimator
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);
    private readonly Action _onFrame;
    private readonly DispatcherTimer _timer = new() { Interval = Frame };
    private readonly Stopwatch _elapsed = new();
    private double _from, _to;
    private TimeSpan _duration;
    private bool _running;

    public WidthAnimator(Action onFrame)
    {
        _onFrame = onFrame;
        _timer.Tick += (_, _) => Tick();
    }

        public double? Value { get; private set; }

        public static int RunningCount { get; private set; }

    public void Animate(double from, double to, TimeSpan duration)
    {
        if (!MotionResources.IsEnabled || Math.Abs(from - to) < .5)
        {
            Stop();
            return;
        }
        _from = from;
        _to = to;
        _duration = duration;
        Value = from;
        _elapsed.Restart();
        if (!_running)
        {
            _running = true;
            RunningCount++;
            _timer.Start();
        }
        _onFrame();
    }

    private void Tick()
    {
        var progress = Math.Clamp(_elapsed.ElapsedMilliseconds / _duration.TotalMilliseconds, 0, 1);
        
        Value = _from + (_to - _from) * (1 - Math.Pow(1 - progress, 3));
        if (progress >= 1) Stop();
        _onFrame();
    }

    private void Stop()
    {
        if (_running)
        {
            _running = false;
            RunningCount--;
        }
        _timer.Stop();
        _elapsed.Reset();
        Value = null;
    }
}
