using System.Collections.Concurrent;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class WorkspaceFileWatcherTests : IDisposable
{
    private readonly string _root;

    public WorkspaceFileWatcherTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-watcher-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_root);
    }

    [Fact]
    public async Task FileChange_PublishesCommandWithRootPath()
    {
        var probe = new FilesChangedProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root);
        watcher.Start();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(_root, "changed.md"), "监视正文");

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Last is null && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }

            Assert.NotNull(probe.Last);
            Assert.Equal(_root, probe.Last!.RootPath);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task BurstChanges_AreDebouncedToSingleCommand()
    {
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root);
        watcher.Start();
        try
        {
            for (var index = 0; index < 10; index++)
            {
                await File.WriteAllTextAsync(Path.Combine(_root, "burst" + index + ".md"), "批量" + index);
            }

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }
            var lastCount = 0;
            var quietFor = TimeSpan.Zero;
            var drained = DateTime.UtcNow.AddSeconds(8);
            while (DateTime.UtcNow < drained && quietFor < TimeSpan.FromMilliseconds(650))
            {
                await Task.Delay(50);
                quietFor = probe.Count == lastCount ? quietFor + TimeSpan.FromMilliseconds(50) : TimeSpan.Zero;
                lastCount = probe.Count;
            }

            Assert.True(probe.Count >= 1, "至少应收到一次通知");
            Assert.True(probe.Count <= 15, "限流窗口不应逐事件轰炸（原始约 20 事件）：" + probe.Count);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task WatcherError_RebuildsWithinBoundedRetriesAndResumes()
    {
        var fakes = new List<FakeFileSystemWatcher>();
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new WorkspaceFileWatcherOptions
        {
            WatcherFactory = _ =>
            {
                var fake = new FakeFileSystemWatcher(_root);
                fakes.Add(fake);
                return fake;
            },
            DebounceInterval = TimeSpan.FromMilliseconds(30),
            RestartBaseDelay = TimeSpan.FromMilliseconds(10),
            RestartMaxDelay = TimeSpan.FromSeconds(30),
            HealthProbeEnabled = false,
            OnRestarted = () => restarted.TrySetResult(),
        };
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root, options);
        watcher.Start();
        try
        {
            Assert.Single(fakes).RaiseError();

            await restarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(2, fakes.Count);
            Assert.True(fakes[0].Disposed);
            Assert.Equal(1, fakes[1].StartCount);

            fakes[1].RaiseChanged("resumed.md");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(20);
            }
            Assert.Equal(1, probe.Count);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task StaleInstanceEvents_AreIgnoredDuringRestart()
    {
        var fakes = new List<FakeFileSystemWatcher>();
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var schedule = new ConcurrentQueue<(int Attempt, TimeSpan Delay)>();
        var options = new WorkspaceFileWatcherOptions
        {
            WatcherFactory = _ =>
            {
                var fake = new FakeFileSystemWatcher(_root);
                fakes.Add(fake);
                return fake;
            },
            DebounceInterval = TimeSpan.FromMilliseconds(30),
            RestartBaseDelay = TimeSpan.FromMilliseconds(60),
            HealthProbeEnabled = false,
            OnRestartScheduled = (attempt, delay) => schedule.Enqueue((attempt, delay)),
            OnRestarted = () => restarted.TrySetResult(),
        };
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root, options);
        watcher.Start();
        try
        {
            fakes[0].RaiseError();
            fakes[0].RaiseChanged("stale.md");
            fakes[0].RaiseError();

            await Task.Delay(30);
            Assert.Equal(0, probe.Count);
            Assert.Single(schedule);

            await restarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(30);
            Assert.Equal(0, probe.Count);
            Assert.Equal(2, fakes.Count);
            Assert.True(fakes[0].Disposed);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task RepeatedRestartFailures_BackOffThenFallBackToPolling()
    {
        var fakes = new List<FakeFileSystemWatcher>();
        var created = 0;
        var schedule = new ConcurrentQueue<(int Attempt, TimeSpan Delay)>();
        var fallback = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new WorkspaceFileWatcherOptions
        {
            WatcherFactory = _ =>
            {
                if (Interlocked.Increment(ref created) > 1) throw new IOException("watcher unavailable");
                var fake = new FakeFileSystemWatcher(_root);
                fakes.Add(fake);
                return fake;
            },
            MaxRestartAttempts = 5,
            RestartBaseDelay = TimeSpan.FromMilliseconds(10),
            RestartMaxDelay = TimeSpan.FromMilliseconds(35),
            PollingInterval = TimeSpan.FromMilliseconds(10),
            DebounceInterval = TimeSpan.FromMilliseconds(30),
            HealthProbeEnabled = false,
            OnRestartScheduled = (attempt, delay) => schedule.Enqueue((attempt, delay)),
            OnFallbackToPolling = reason => fallback.TrySetResult(reason),
        };
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root, options);
        watcher.Start();
        try
        {
            fakes[0].RaiseError();

            var reason = await fallback.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains("restart attempts exhausted", reason);
            var expected = new (int Attempt, TimeSpan Delay)[]
            {
                (1, TimeSpan.FromMilliseconds(10)),
                (2, TimeSpan.FromMilliseconds(20)),
                (3, TimeSpan.FromMilliseconds(35)),
                (4, TimeSpan.FromMilliseconds(35)),
                (5, TimeSpan.FromMilliseconds(35)),
            };
            Assert.Equal(expected, schedule.ToArray());

            await Task.Delay(60);
            await File.WriteAllTextAsync(Path.Combine(_root, "after-fallback.md"), "兜底");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(20);
            }
            Assert.Equal(1, probe.Count);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task PollingMode_DetectsCreatedAndDeletedFiles()
    {
        var options = new WorkspaceFileWatcherOptions
        {
            Polling = true,
            PollingInterval = TimeSpan.FromMilliseconds(10),
            DebounceInterval = TimeSpan.FromMilliseconds(30),
            HealthProbeEnabled = false,
        };
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root, options);
        watcher.Start();
        try
        {
            await Task.Delay(60);
            var created = Path.Combine(_root, "polled.md");
            await File.WriteAllTextAsync(created, "轮询");
            var firstDeadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count == 0 && DateTime.UtcNow < firstDeadline)
            {
                await Task.Delay(20);
            }
            Assert.True(probe.Count >= 1, "轮询应发现新建文件");

            File.Delete(created);
            var secondDeadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count < 2 && DateTime.UtcNow < secondDeadline)
            {
                await Task.Delay(20);
            }
            Assert.True(probe.Count >= 2, "轮询应发现删除文件");
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task RapidChangesInPollingMode_MergeIntoSameDebounceWindow()
    {
        var options = new WorkspaceFileWatcherOptions
        {
            Polling = true,
            PollingInterval = TimeSpan.FromMilliseconds(10),
            DebounceInterval = TimeSpan.FromMilliseconds(300),
            HealthProbeEnabled = false,
        };
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root, options);
        watcher.Start();
        try
        {
            await Task.Delay(60);
            for (var index = 0; index < 8; index++)
            {
                await File.WriteAllTextAsync(Path.Combine(_root, "merged" + index + ".md"), "合并" + index);
                await Task.Delay(10);
            }

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(20);
            }
            var lastCount = 0;
            var quietFor = TimeSpan.Zero;
            var drained = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < drained && quietFor < TimeSpan.FromMilliseconds(400))
            {
                await Task.Delay(50);
                quietFor = probe.Count == lastCount ? quietFor + TimeSpan.FromMilliseconds(50) : TimeSpan.Zero;
                lastCount = probe.Count;
            }

            Assert.True(probe.Count >= 1, "至少应收到一次通知");
            Assert.True(probe.Count <= 3, "去重窗口不应逐轮询逐条轰炸：" + probe.Count);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public async Task SilentWatcherWithTreeChanges_FallsBackToPolling()
    {
        var fallback = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new WorkspaceFileWatcherOptions
        {
            WatcherFactory = _ => new FakeFileSystemWatcher(_root),
            HealthProbeEnabled = true,
            HealthCheckInterval = TimeSpan.FromMilliseconds(10),
            HealthStaleAfter = TimeSpan.FromMilliseconds(30),
            PollingInterval = TimeSpan.FromMilliseconds(10),
            DebounceInterval = TimeSpan.FromMilliseconds(30),
            OnFallbackToPolling = reason => fallback.TrySetResult(reason),
        };
        var probe = new CountingProbe(_root);
        EventBus.Default.Subscribe(probe);
        using var watcher = new WorkspaceFileWatcher(_root, options);
        watcher.Start();
        try
        {
            await Task.Delay(100);
            await File.WriteAllTextAsync(Path.Combine(_root, "silent.md"), "静默变更");

            var reason = await fallback.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.StartsWith("no watcher events", reason);

            await Task.Delay(60);
            await File.WriteAllTextAsync(Path.Combine(_root, "after-probe.md"), "切换后");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (probe.Count == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(20);
            }
            Assert.Equal(1, probe.Count);
        }
        finally
        {
            EventBus.Default.Unsubscribe(probe);
        }
    }

    [Fact]
    public void PollingEnvironmentSwitch_IsRespected()
    {
        Environment.SetEnvironmentVariable("VEX_WATCH_POLLING", null);
        Assert.False(WorkspaceFileWatcher.IsPollingEnvironmentEnabled());
        Environment.SetEnvironmentVariable("VEX_WATCH_POLLING", "1");
        try
        {
            Assert.True(WorkspaceFileWatcher.IsPollingEnvironmentEnabled());
        }
        finally
        {
            Environment.SetEnvironmentVariable("VEX_WATCH_POLLING", null);
        }
    }

    private sealed class FilesChangedProbe(string root)
    {
        private readonly string _root = root;

        public WorkspaceFilesChangedCommand? Last;

        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(WorkspaceFilesChangedCommand command)
        {
            if (command.RootPath == _root)
            {
                Last = command;
            }
        }
    }

    private sealed class CountingProbe(string root)
    {
        private readonly string _root = root;

        public int Count;

        [CodeWF.Toolkit.EventBus.EventHandler]
        public void Handle(WorkspaceFilesChangedCommand command)
        {
            if (command.RootPath == _root)
            {
                Interlocked.Increment(ref Count);
            }
        }
    }

    private sealed class FakeFileSystemWatcher(string root) : IFileSystemWatcher
    {
        private readonly string _root = root;

        public event FileSystemEventHandler? Changed;
        public event ErrorEventHandler? Error;

        event FileSystemEventHandler? IFileSystemWatcher.Created { add { } remove { } }
        event FileSystemEventHandler? IFileSystemWatcher.Deleted { add { } remove { } }
        event RenamedEventHandler? IFileSystemWatcher.Renamed { add { } remove { } }

        public int StartCount;
        public bool Disposed;

        public void Start() => Interlocked.Increment(ref StartCount);

        public void RaiseError() => Error?.Invoke(this, new ErrorEventArgs(new IOException("buffer overflow simulated")));

        public void RaiseChanged(string fileName) => Changed?.Invoke(this,
            new FileSystemEventArgs(WatcherChangeTypes.Changed, _root, fileName));

        public void Dispose() => Disposed = true;
    }
}
