using System;
using System.IO;
using System.Threading;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;

namespace Vex.Modules.Workspace.Services;

public sealed class WorkspaceFileWatcher : IDisposable
{
    private const int DebounceMilliseconds = 600;

    private readonly string _rootPath;
    private readonly FileSystemWatcher _watcher;
    private readonly object _gate = new();
    private readonly Timer _debounceTimer;
    private bool _pending;
    private bool _disposed;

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
        _watcher.Renamed += OnFileSystemEvent;
        _debounceTimer = new Timer(Flush, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _watcher.EnableRaisingEvents = true;
    }

    private void OnFileSystemEvent(object sender, FileSystemEventArgs e)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _pending = true;
            _debounceTimer.Change(DebounceMilliseconds, Timeout.Infinite);
        }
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

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _watcher.Dispose();
        _debounceTimer.Dispose();
    }
}
