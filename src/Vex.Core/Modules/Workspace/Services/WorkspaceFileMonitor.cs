using System.Diagnostics;
using System.Runtime.CompilerServices;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class WorkspaceFileMonitor : IDisposable
{
    public const int MergeDelayMilliseconds = 500;
    public const int MaximumDelayMilliseconds = 2000;
    private readonly object _gate = new();
    private readonly string _rootPath;
    private readonly Func<string, bool> _isKnownDirectory;
    private readonly Action<IReadOnlyList<WorkspacePathChange>, bool, Exception?> _notify;
    private readonly Dictionary<string, WorkspacePathChange> _pending = new(WorkspaceFileEnumeration.PathComparer);
    private readonly Timer _timer;
    private readonly Timer? _availabilityTimer;
    private readonly Timer? _rescanTimer;
    private FileSystemWatcher? _watcher;
    private long _firstEvent;
    private bool _recovery;
    private Exception? _error;
    private bool _disposed;
    private bool _rootUnavailable;

    internal WorkspaceFileMonitor(string rootPath, Func<string, bool> isKnownDirectory,
        Action<IReadOnlyList<WorkspacePathChange>, bool, Exception?> notify)
    {
        _rootPath = rootPath;
        _isKnownDirectory = isKnownDirectory;
        _notify = notify;
        _timer = new Timer(Flush);
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            
            
            
            
            _rescanTimer = new Timer(RescanTick, null, RescanIntervalMs, RescanIntervalMs);
            return;
        }
        try
        {
            AttachWatcher();
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkspaceFileMonitor] {ex}", ex);
            _timer.Dispose();
            _watcher?.Dispose();
            throw;
        }
        _availabilityTimer = new Timer(CheckRootAvailability, null, 1000, 1000);
    }

        public void ReportChange(string path, string? oldPath = null, bool? isDirectory = null,
        WatcherChangeTypes changeType = WatcherChangeTypes.Created)
    {
        QueuePath(path, isDirectory, changeType);
        if (!string.IsNullOrWhiteSpace(oldPath))
        {
            QueuePath(oldPath, isDirectory, WatcherChangeTypes.Deleted);
        }
    }

    private const int RescanIntervalMs = 10_000;
    private string? _lastFingerprint;

        private void RescanTick(object? state)
    {
        lock (_gate)
        {
            if (_disposed || _rootUnavailable) return;
        }
        
        var fingerprint = ComputeFingerprint();
        if (fingerprint == _lastFingerprint) return;
        _lastFingerprint = fingerprint;
        lock (_gate)
        {
            if (_disposed) return;
            _recovery = true;
            Schedule();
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
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { CodeWF.Toolkit.Logging.Logger.Warn($"[FileMonitor.Read] {ex.Message}", ex); }
            }
            return $"{count}:{latestWrite}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
        {
            return null;
        }
    }

        public void ReportError(Exception? error = null)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _recovery = true;
            _error = error;
            Schedule();
        }
    }

    internal void RetryWatching()
    {
        lock (_gate)
        {
            if (_disposed) return;
            DetachWatcher();
            AttachWatcher();
        }
    }

    private void AttachWatcher()
    {
        var watcher = new FileSystemWatcher(_rootPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            InternalBufferSize = 32 * 1024
        };
        watcher.Created += OnCreated;
        watcher.Deleted += OnDeleted;
        watcher.Changed += OnChanged;
        watcher.Renamed += OnRenamed;
        watcher.Error += OnError;
        _watcher = watcher;
        watcher.EnableRaisingEvents = true;
    }

    private void OnCreated(object sender, FileSystemEventArgs e) => GuardCrash(() => ReportChange(e.FullPath, changeType: WatcherChangeTypes.Created));
    private void OnDeleted(object sender, FileSystemEventArgs e) => GuardCrash(() => ReportChange(e.FullPath, changeType: WatcherChangeTypes.Deleted));
    private void OnChanged(object sender, FileSystemEventArgs e) => GuardCrash(() => ReportChange(e.FullPath, changeType: WatcherChangeTypes.Changed));
    private void OnRenamed(object sender, RenamedEventArgs e) => GuardCrash(() => ReportChange(e.FullPath, e.OldFullPath,
        Directory.Exists(e.FullPath) || _isKnownDirectory(e.OldFullPath), WatcherChangeTypes.Renamed));
    private void OnError(object sender, ErrorEventArgs e) => GuardCrash(() => ReportError(e.GetException()));

        private void GuardCrash(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WorkspaceFileMonitor] {ex}", ex);
            var dump = "MONITOR THREAD CRASH thread=" + Environment.CurrentManagedThreadId + " " + ex;
            Console.WriteLine(dump);
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "crash");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "monitor-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".log"), dump);
            }
            catch (Exception writeError) { CodeWF.Toolkit.Logging.Logger.Warn($"[FileMonitor.Dump] {writeError.Message}", writeError); }
            throw;
        }
    }

    private void CheckRootAvailability(object? state)
    {
        var unavailable = !Directory.Exists(_rootPath);
        lock (_gate)
        {
            if (_disposed || _rootUnavailable == unavailable) return;
            _rootUnavailable = unavailable;
        }
        ReportError(unavailable ? new DirectoryNotFoundException(_rootPath) : null);
    }

    private void QueuePath(string path, bool? directoryHint, WatcherChangeTypes changeType)
    {
        try
        {
            QueuePathCore(path, directoryHint, changeType);
        }
        catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException)
        {
            var dump = "MONITOR QUEUEPATH CRASH thread=" + Environment.CurrentManagedThreadId + " " + ex;
            Console.WriteLine(dump);
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex", "crash");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "monitor-queue-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".log"), dump);
            }
            catch (Exception writeError) { CodeWF.Toolkit.Logging.Logger.Warn($"[FileMonitor.Queue] {writeError.Message}", writeError); }
            throw;
        }
    }

    private void QueuePathCore(string path, bool? directoryHint, WatcherChangeTypes changeType)
    {
        path = Path.GetFullPath(path);
        var isDirectory = directoryHint ?? (Directory.Exists(path) || _isKnownDirectory(path));
        lock (_gate)
        {
            if (_pending.TryGetValue(path, out var pending)) isDirectory |= pending.IsDirectory;
        }
        if (!WorkspaceFileEnumeration.IsVisiblePath(_rootPath, path)
            || isDirectory && Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal)
            || !isDirectory && !WorkspaceFileEnumeration.IsSupportedDocumentPath(path)
            || isDirectory && changeType == WatcherChangeTypes.Changed)
        {
            return;
        }

        
        if (changeType != WatcherChangeTypes.Deleted && HasReparsePoint(path)) return;
        var structural = changeType != WatcherChangeTypes.Changed;
        lock (_gate)
        {
            if (_disposed) return;
            if (_pending.TryGetValue(path, out var previous))
            {
                structural |= previous.IsStructural;
                isDirectory |= previous.IsDirectory;
            }
            _pending[path] = new WorkspacePathChange(path, isDirectory, structural);
            Schedule();
        }
    }

    private bool HasReparsePoint(string path)
    {
        for (var current = path; !WorkspaceFileEnumeration.PathComparer.Equals(current, _rootPath); current = Path.GetDirectoryName(current)!)
        {
            if (string.IsNullOrEmpty(current)) return true;
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[FileMonitor.Path] {ex.Message}", ex);
            }
        }
        return false;
    }

    private void Schedule()
    {
        if (_firstEvent == 0) _firstEvent = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_firstEvent).TotalMilliseconds;
        var due = (int)Math.Max(0, Math.Min(MergeDelayMilliseconds, MaximumDelayMilliseconds - elapsed));
        _timer.Change(due, Timeout.Infinite);
    }

    private void Flush(object? state)
    {
        WorkspacePathChange[] changes;
        bool recovery;
        Exception? error;
        lock (_gate)
        {
            if (_disposed) return;
            changes = _pending.Values.ToArray();
            recovery = _recovery;
            error = _error;
            _pending.Clear();
            _firstEvent = 0;
            _recovery = false;
            _error = null;
        }
        _notify(changes, recovery, error);
    }

    private void DetachWatcher()
    {
        if (_watcher is not { } watcher) return;
        _watcher = null;
        watcher.EnableRaisingEvents = false;
        watcher.Created -= OnCreated;
        watcher.Deleted -= OnDeleted;
        watcher.Changed -= OnChanged;
        watcher.Renamed -= OnRenamed;
        watcher.Error -= OnError;
        watcher.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _pending.Clear();
            _timer.Dispose();
            _availabilityTimer?.Dispose();
            _rescanTimer?.Dispose();
            DetachWatcher();
        }
    }

    internal sealed record WorkspacePathChange(string Path, bool IsDirectory, bool IsStructural);
}
