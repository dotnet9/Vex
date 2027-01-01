using System;
using System.Diagnostics;
using System.Globalization;
using CodeWF.Toolkit.Logging;

namespace Vex.Core.Services;

public sealed class StartupBenchmark
{
    private long _startTimestamp;

    public void Begin() => _startTimestamp = Stopwatch.GetTimestamp();

    public TimeSpan Elapsed() => _startTimestamp == 0
        ? TimeSpan.Zero
        : Stopwatch.GetElapsedTime(_startTimestamp);

    public string Mark(string phase) => Mark(phase, Elapsed());

    public string Mark(string phase, TimeSpan elapsed)
    {
        var line = StartupReport.Format(phase, elapsed);
        Logger.Info(line);
        return line;
    }
}

public static class StartupReport
{
    public static string Format(string phase, TimeSpan elapsed) =>
        "[Startup] " + phase + "=" + elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + "ms";
}
