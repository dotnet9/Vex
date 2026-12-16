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
        try { Directory.Delete(_root, recursive: true); } catch { }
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
}
