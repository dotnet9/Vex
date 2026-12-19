using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CodeWF.Toolkit.EventBus;
using CodeWF.Toolkit.Logging;
using Vex.Core.Messaging;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public interface IFileSystemWatcher : IDisposable
{
    void Start();
    event FileSystemEventHandler Created;
    event FileSystemEventHandler Changed;
    event FileSystemEventHandler Deleted;
    event RenamedEventHandler Renamed;
    event ErrorEventHandler Error;
}

public sealed record WorkspaceFileWatcherOptions
{
    public bool? Polling { get; init; }
    public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(3);
    public TimeSpan DebounceInterval { get; init; } = TimeSpan.FromMilliseconds(600);
    public int MaxRestartAttempts { get; init; } = 5;
    public TimeSpan RestartBaseDelay { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan RestartMaxDelay { get; init; } = TimeSpan.FromSeconds(30);
    public bool HealthProbeEnabled { get; init; } = true;
    public TimeSpan HealthCheckInterval { get; init; } = TimeSpan.FromMinutes(1);
    public TimeSpan HealthStaleAfter { get; init; } = TimeSpan.FromMinutes(3);
    public Func<string, IFileSystemWatcher>? WatcherFactory { get; init; }
    public Action<int, TimeSpan>? OnRestartScheduled { get; init; }
    public Action? OnRestarted { get; init; }
    public Action<string>? OnFallbackToPolling { get; init; }
}

public sealed class WorkspaceFileWatcher : IDisposable
{
    private const string PollingEnvironmentVariable = "VEX_WATCH_POLLING";

    private readonly string _rootPath;
    private readonly WorkspaceFileWatcherOptions _options;
    private readonly bool _pollingRequested;
    private readonly object _gate = new();
    private readonly Timer _debounceTimer;
    private readonly Timer _pollTimer;
    private readonly Timer _healthTimer;
    private readonly Timer _restartTimer;
    private readonly Dictionary<string, (bool IsDirectory, long Length, long Ticks)> _pollSnapshot =
        new(WorkspaceFileEnumeration.PathComparer);
    private IFileSystemWatcher? _current;
    private DateTime _lastEventUtc = DateTime.UtcNow;
    private string? _healthFingerprint;
    private int _restartAttempt = 1;
    private bool _pollBaselineSet;
    private bool _pending;
    private bool _started;
    private bool _pollingActive;
    private bool _restartQueued;
    private bool _disposed;

    public WorkspaceFileWatcher(string rootPath) : this(rootPath, new WorkspaceFileWatcherOptions()) { }

    public WorkspaceFileWatcher(string rootPath, WorkspaceFileWatcherOptions options)
    {
        _rootPath = rootPath;
        _options = options;
        _pollingRequested = options.Polling ?? IsPollingEnvironmentEnabled();
        _debounceTimer = new Timer(Flush, null, Timeout.Infinite, Timeout.Infinite);
        _pollTimer = new Timer(PollTick, null, Timeout.Infinite, Timeout.Infinite);
        _healthTimer = new Timer(HealthTick, null, Timeout.Infinite, Timeout.Infinite);
        _restartTimer = new Timer(RestartTick, null, Timeout.Infinite, Timeout.Infinite);
    }

    public static bool IsPollingEnvironmentEnabled()
    {
        var value = Environment.GetEnvironmentVariable(PollingEnvironmentVariable);
        return value is "1" or "true";
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _started) return;
            _started = true;
        }
        if (_pollingRequested)
        {
            EnablePolling("polling mode requested", warn: false);
            return;
        }
        IFileSystemWatcher watcher;
        try
        {
            watcher = CreateWatcher();
            watcher.Start();
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WorkspaceFileWatcher] start failed on {_rootPath}: {ex.Message}", ex);
            throw;
        }
        ReplaceCurrent(watcher);
        if (_options.HealthProbeEnabled)
        {
            _healthTimer.Change(_options.HealthCheckInterval, Timeout.InfiniteTimeSpan);
        }
    }

    private IFileSystemWatcher CreateWatcher()
    {
        var watcher = _options.WatcherFactory is { } factory ? factory(_rootPath) : new FileSystemWatcherAdapter(_rootPath);
        watcher.Created += OnFileSystemEvent;
        watcher.Changed += OnFileSystemEvent;
        watcher.Deleted += OnFileSystemEvent;
        watcher.Renamed += OnFileSystemEvent;
        watcher.Error += OnWatcherError;
        return watcher;
    }

    private void OnFileSystemEvent(object sender, FileSystemEventArgs e)
    {
        lock (_gate)
        {
            if (_disposed || _pollingActive || !ReferenceEquals(sender, _current)) return;
            _lastEventUtc = DateTime.UtcNow;
            ScheduleDebounce();
        }
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        lock (_gate)
        {
            if (_disposed || _pollingActive || !ReferenceEquals(sender, _current)) return;
        }
        var exception = e.GetException() ?? new IOException("watcher error without exception");
        Logger.Warn($"[WorkspaceFileWatcher] watcher error on {_rootPath}: {exception.Message}", exception);
        BeginRestart();
    }

    private void BeginRestart()
    {
        lock (_gate)
        {
            if (_disposed || _restartQueued) return;
            _restartQueued = true;
            _restartAttempt = 1;
        }
        ReplaceCurrent(null);
        ScheduleRestart(1);
    }

    private void ScheduleRestart(int attempt)
    {
        var delay = BackoffDelay(attempt);
        _options.OnRestartScheduled?.Invoke(attempt, delay);
        _restartTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private TimeSpan BackoffDelay(int attempt)
    {
        var delay = _options.RestartBaseDelay;
        for (var index = 1; index < attempt; index++)
        {
            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, _options.RestartMaxDelay.Ticks));
        }
        return delay < TimeSpan.FromMilliseconds(1) ? TimeSpan.FromMilliseconds(1) : delay;
    }

    private void RestartTick(object? state)
    {
        lock (_gate)
        {
            if (_disposed) return;
        }
        IFileSystemWatcher? watcher = null;
        try
        {
            watcher = CreateWatcher();
            watcher.Start();
        }
        catch (Exception ex)
        {
            watcher?.Dispose();
            var attempt = _restartAttempt;
            var exhausted = attempt >= _options.MaxRestartAttempts;
            lock (_gate)
            {
                if (_disposed) return;
                if (exhausted)
                {
                    _restartQueued = false;
                    _restartAttempt = 1;
                }
                else
                {
                    _restartAttempt = attempt + 1;
                }
            }
            Logger.Warn($"[WorkspaceFileWatcher] restart attempt {attempt} failed on {_rootPath}: {ex.Message}", ex);
            if (exhausted)
            {
                EnablePolling("restart attempts exhausted");
                return;
            }
            ScheduleRestart(attempt + 1);
            return;
        }
        ReplaceCurrent(watcher);
        IFileSystemWatcher? orphaned = null;
        lock (_gate)
        {
            if (_disposed) orphaned = watcher;
            else
            {
                _restartQueued = false;
                _restartAttempt = 1;
                _lastEventUtc = DateTime.UtcNow;
                _healthFingerprint = null;
            }
        }
        if (orphaned is not null)
        {
            Detach(orphaned);
            return;
        }
        Logger.Debug($"[WorkspaceFileWatcher] watcher restarted on {_rootPath}");
        _options.OnRestarted?.Invoke();
    }

    private void EnablePolling(string reason, bool warn = true)
    {
        lock (_gate)
        {
            if (_disposed || _pollingActive) return;
            _pollingActive = true;
            _restartQueued = false;
            _restartAttempt = 1;
            _pollBaselineSet = false;
            _pollSnapshot.Clear();
        }
        _restartTimer.Change(Timeout.Infinite, Timeout.Infinite);
        _healthTimer.Change(Timeout.Infinite, Timeout.Infinite);
        ReplaceCurrent(null);
        _pollTimer.Change(_options.PollingInterval, Timeout.InfiniteTimeSpan);
        var message = $"[WorkspaceFileWatcher] polling mode active on {_rootPath} ({reason})";
        if (warn) Logger.Warn(message); else Logger.Debug(message);
        _options.OnFallbackToPolling?.Invoke(reason);
    }

    private void PollTick(object? state)
    {
        var changed = false;
        try
        {
            var snapshot = TakeSnapshot();
            lock (_gate)
            {
                if (_disposed || !_pollingActive) return;
                if (_pollBaselineSet && !SnapshotsEqual(_pollSnapshot, snapshot)) changed = true;
                _pollBaselineSet = true;
                _pollSnapshot.Clear();
                foreach (var entry in snapshot) _pollSnapshot[entry.Key] = entry.Value;
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WorkspaceFileWatcher] polling scan failed on {_rootPath}: {ex.Message}", ex);
        }
        if (changed)
        {
            lock (_gate)
            {
                if (_disposed || !_pollingActive) return;
                ScheduleDebounce();
            }
        }
        lock (_gate)
        {
            if (_disposed || !_pollingActive) return;
            _pollTimer.Change(_options.PollingInterval, Timeout.InfiniteTimeSpan);
        }
    }

    private Dictionary<string, (bool IsDirectory, long Length, long Ticks)> TakeSnapshot()
    {
        var snapshot = new Dictionary<string, (bool IsDirectory, long Length, long Ticks)>(WorkspaceFileEnumeration.PathComparer);
        var directories = new List<string>();
        foreach (var path in WorkspaceFileEnumeration.EnumerateFiles(_rootPath, directoryFound: directories.Add))
        {
            var info = new FileInfo(path);
            if (!info.Exists) continue;
            snapshot[path] = (false, info.Length, info.LastWriteTimeUtc.Ticks);
        }
        foreach (var directory in directories)
        {
            var info = new DirectoryInfo(directory);
            if (!info.Exists) continue;
            snapshot[directory] = (true, 0, info.LastWriteTimeUtc.Ticks);
        }
        return snapshot;
    }

    private static bool SnapshotsEqual(
        Dictionary<string, (bool IsDirectory, long Length, long Ticks)> left,
        Dictionary<string, (bool IsDirectory, long Length, long Ticks)> right)
    {
        if (left.Count != right.Count) return false;
        foreach (var entry in left)
        {
            if (!right.TryGetValue(entry.Key, out var value) || value != entry.Value) return false;
        }
        return true;
    }

    private void HealthTick(object? state)
    {
        try
        {
            lock (_gate)
            {
                if (_disposed || !_started || _pollingActive) return;
            }
            var stale = DateTime.UtcNow - _lastEventUtc >= _options.HealthStaleAfter;
            var fingerprint = ComputeFingerprint();
            var changed = !string.Equals(fingerprint, _healthFingerprint, StringComparison.Ordinal);
            _healthFingerprint = fingerprint;
            if (stale && changed)
            {
                EnablePolling($"no watcher events for {_options.HealthStaleAfter.TotalSeconds:0}s while tree changed");
                return;
            }
            lock (_gate)
            {
                if (_disposed || _pollingActive) return;
                _healthTimer.Change(_options.HealthCheckInterval, Timeout.InfiniteTimeSpan);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[WorkspaceFileWatcher] health probe failed on {_rootPath}: {ex.Message}", ex);
        }
    }

    private string? ComputeFingerprint()
    {
        try
        {
            var latestWrite = 0L;
            var count = 0L;
            foreach (var path in WorkspaceFileEnumeration.EnumerateFiles(_rootPath))
            {
                count++;
                try
                {
                    var write = File.GetLastWriteTimeUtc(path).Ticks;
                    if (write > latestWrite) latestWrite = write;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Debug($"[WorkspaceFileWatcher] fingerprint stat failed for {path}: {ex.Message}");
                }
            }
            return $"{count}:{latestWrite}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
        {
            Logger.Debug($"[WorkspaceFileWatcher] fingerprint scan failed on {_rootPath}: {ex.Message}");
            return null;
        }
    }

    private void ScheduleDebounce()
    {
        _pending = true;
        _debounceTimer.Change(_options.DebounceInterval, Timeout.InfiniteTimeSpan);
    }

    private void Flush(object? state)
    {
        lock (_gate)
        {
            if (_disposed || !_pending) return;
            _pending = false;
        }
        EventBus.Default.Publish(new WorkspaceFilesChangedCommand(_rootPath));
    }

    private void ReplaceCurrent(IFileSystemWatcher? next)
    {
        IFileSystemWatcher? previous;
        lock (_gate)
        {
            previous = _current;
            _current = next;
        }
        if (previous is not null) Detach(previous);
    }

    private void Detach(IFileSystemWatcher watcher)
    {
        watcher.Created -= OnFileSystemEvent;
        watcher.Changed -= OnFileSystemEvent;
        watcher.Deleted -= OnFileSystemEvent;
        watcher.Renamed -= OnFileSystemEvent;
        watcher.Error -= OnWatcherError;
        watcher.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _debounceTimer.Dispose();
        _pollTimer.Dispose();
        _healthTimer.Dispose();
        _restartTimer.Dispose();
        ReplaceCurrent(null);
    }
}

internal sealed class FileSystemWatcherAdapter : IFileSystemWatcher
{
    private readonly FileSystemWatcher _watcher;

    public FileSystemWatcherAdapter(string rootPath)
    {
        _watcher = new FileSystemWatcher(rootPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
        };
        _watcher.Created += (sender, e) => Created?.Invoke(this, e);
        _watcher.Changed += (sender, e) => Changed?.Invoke(this, e);
        _watcher.Deleted += (sender, e) => Deleted?.Invoke(this, e);
        _watcher.Renamed += (sender, e) => Renamed?.Invoke(this, e);
        _watcher.Error += (sender, e) => Error?.Invoke(this, e);
    }

    public event FileSystemEventHandler? Created;
    public event FileSystemEventHandler? Changed;
    public event FileSystemEventHandler? Deleted;
    public event RenamedEventHandler? Renamed;
    public event ErrorEventHandler? Error;

    public void Start() => _watcher.EnableRaisingEvents = true;

    public void Dispose() => _watcher.Dispose();
}
