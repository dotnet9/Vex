using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;

namespace Vex.Modules.Workspace.Services;

public sealed class WorkspaceFileWatcher : IDisposable
{
    private const int DebounceMilliseconds = 400;

    private readonly string _rootPath;
    private readonly FileSystemWatcher _watcher;
    private readonly ConcurrentQueue<string> _pendingEvents = new();
    private readonly Timer _debounceTimer;
    private long _dirty;

    public WorkspaceFileWatcher(string rootPath)
    {
        _rootPath = rootPath;
        _watcher = new FileSystemWatcher(rootPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
        };
        _watcher.Created += OnFileSystemEvent;
        _watcher.Changed += OnFileSystemEvent;
        _watcher.Deleted += OnFileSystemEvent;
        _watcher.Renamed += OnRenamed;
        _debounceTimer = new Timer(Flush, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _watcher.EnableRaisingEvents = true;
    }

    private void OnFileSystemEvent(object sender, FileSystemEventArgs e)
    {
        _pendingEvents.Enqueue(e.FullPath);
        SignalDebounce();
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        _pendingEvents.Enqueue(e.OldFullPath);
        _pendingEvents.Enqueue(e.FullPath);
        SignalDebounce();
    }

    private void SignalDebounce()
    {
        if (Interlocked.Exchange(ref _dirty, 1) == 0)
        {
            _debounceTimer.Change(DebounceMilliseconds, Timeout.Infinite);
        }
    }

    private void Flush(object? state)
    {
        Interlocked.Exchange(ref _dirty, 0);
        var changed = false;
        while (_pendingEvents.TryDequeue(out _))
        {
            changed = true;
        }
        if (changed)
        {
            EventBus.Default.Publish(new WorkspaceFilesChangedCommand(_rootPath));
        }
        _pendingEvents.Clear();
    }

    public void Dispose()
    {
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _debounceTimer.Dispose();
    }
}
