using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using CodeWF.Toolkit.Logging;

namespace Vex.Core.Services;

public sealed record CrashDumpRecord(string Channel, bool IsTerminating, string FilePath, Exception? Exception);

public sealed class CrashDumpWriter
{
    public const int MaxDumps = 10;

    private readonly string _rootDirectory;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<int> _processId;

    public CrashDumpWriter(string? rootDirectory = null, Func<DateTimeOffset>? clock = null, Func<int>? processId = null)
    {
        _rootDirectory = rootDirectory ?? DefaultRoot();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _processId = processId ?? (() => Environment.ProcessId);
    }

    public static string DefaultRoot() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "crash");

    public CrashDumpRecord? Write(string channel, Exception? exception, bool isTerminating = false)
    {
        try
        {
            var timestamp = _clock().ToUniversalTime();
            Directory.CreateDirectory(_rootDirectory);
            var file = Path.Combine(_rootDirectory, BuildFileName(timestamp, _processId()));
            File.WriteAllText(file, BuildContent(channel, isTerminating, timestamp, exception), Encoding.UTF8);
            Prune();
            return new CrashDumpRecord(channel, isTerminating, file, exception);
        }
        catch (Exception error)
        {
            Logger.Warn("[CrashDump] " + error.Message, error);
            return null;
        }
    }

    public static string BuildFileName(DateTimeOffset timestampUtc, int processId) =>
        "crash-" + timestampUtc.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)
        + "-pid" + processId.ToString(CultureInfo.InvariantCulture) + ".log";

    public static string BuildContent(string channel, bool isTerminating, DateTimeOffset timestampUtc, Exception? exception)
    {
        var builder = new StringBuilder();
        builder.AppendLine("time-utc: " + timestampUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        builder.AppendLine("channel: " + channel);
        builder.AppendLine("terminating: " + (isTerminating ? "true" : "false"));
        builder.AppendLine("version: " + AppVersion());
        builder.AppendLine("process-id: " + Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        builder.AppendLine("thread: " + Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture));
        builder.AppendLine("os: " + RuntimeInformation.OSDescription);
        builder.AppendLine();
        builder.AppendLine(exception?.ToString() ?? "unknown non-exception failure");
        return builder.ToString();
    }

    private static string AppVersion()
    {
        var version = Assembly.GetEntryAssembly()?.GetName().Version
            ?? typeof(CrashDumpWriter).Assembly.GetName().Version;
        return version?.ToString() ?? "?";
    }

    private void Prune()
    {
        var directory = new DirectoryInfo(_rootDirectory);
        if (directory.Exists is false) return;
        foreach (var file in directory.GetFiles("crash-*.log")
                     .OrderByDescending(candidate => candidate.Name, StringComparer.Ordinal)
                     .Skip(MaxDumps))
        {
            try
            {
                file.Delete();
            }
            catch (Exception error)
            {
                Logger.Warn("[CrashDump] prune failed: " + error.Message, error);
            }
        }
    }
}

public static class CrashLog
{
    private static readonly object Gate = new();
    private static bool _installed;
    private static CrashDumpWriter? _writer;

    public static string Directory => CrashDumpWriter.DefaultRoot();

    public static event Action<CrashDumpRecord>? DumpWritten;

    public static void Install(string? rootDirectory = null)
    {
        lock (Gate)
        {
            if (_installed) return;
            _installed = true;
            _writer = new CrashDumpWriter(rootDirectory);
        }
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var exception = args.ExceptionObject as Exception
                ?? new Exception(args.ExceptionObject?.ToString() ?? "unknown non-exception failure");
            Write(args.IsTerminating ? "terminating" : "background", exception, args.IsTerminating);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Write("unobserved-task", args.Exception);
            args.SetObserved();
        };
    }

    internal static CrashDumpRecord? Write(string channel, Exception? exception, bool isTerminating = false)
    {
        CrashDumpRecord? dump;
        lock (Gate)
        {
            dump = _writer?.Write(channel, exception, isTerminating);
        }
        Raise(dump);
        return dump;
    }

    internal static void ResetForTests()
    {
        lock (Gate)
        {
            _installed = false;
            _writer = null;
        }
    }

    private static void Raise(CrashDumpRecord? dump)
    {
        if (dump is null) return;
        try
        {
            DumpWritten?.Invoke(dump);
        }
        catch (Exception error)
        {
            Logger.Warn("[CrashDump] notify failed: " + error.Message, error);
        }
    }
}
