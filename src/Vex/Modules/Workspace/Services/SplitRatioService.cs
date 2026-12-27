using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace Vex.Modules.Workspace.Services;

public sealed class SplitRatioService : IDisposable
{
    public const double Minimum = 0.22;
    public const double Maximum = 0.78;
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(500);

    private readonly Timer _flush;
    private (string Key, double Ratio)? _pending;

    public SplitRatioService()
    {
        _flush = new Timer(FlushPending, null, Timeout.Infinite, Timeout.Infinite);
    }

    public double InitialFor(string key, double fallback)
    {
        var saved = ReadRatio(Vex.Core.Services.AppSettingsStore.Shared.Current.ViewSplitRatios, key);
        return saved ?? Math.Clamp(fallback, Minimum, Maximum);
    }

    public void Save(string key, double ratio)
    {
        _pending = (key, Math.Clamp(ratio, Minimum, Maximum));
        _flush.Change(Debounce, Timeout.InfiniteTimeSpan);
    }

    public void Flush() => FlushPending(null);

    public void Dispose()
    {
        Flush();
        _flush.Dispose();
    }

    private void FlushPending(object? state)
    {
        var pending = _pending;
        _pending = null;
        if (pending is not { } entry) return;
        try
        {
            Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with
            {
                ViewSplitRatios = WriteRatio(settings.ViewSplitRatios, entry.Key, entry.Ratio),
            });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[SplitRatio] {error.Message}", error);
        }
    }

    internal static double? ReadRatio(string? blob, string key)
    {
        if (string.IsNullOrWhiteSpace(blob)) return null;
        foreach (var part in blob.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0] == key
                && double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ratio))
            {
                return Math.Clamp(ratio, Minimum, Maximum);
            }
        }
        return null;
    }

    internal static string WriteRatio(string? blob, string key, double ratio)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(blob))
        {
            foreach (var part in blob.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!part.StartsWith(key + "=", StringComparison.Ordinal)) parts.Add(part);
            }
        }
        parts.Add(FormattableString.Invariant($"{key}={ratio:0.####}"));
        return string.Join(';', parts);
    }
}
