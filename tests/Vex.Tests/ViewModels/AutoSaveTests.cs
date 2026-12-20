using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class AutoSaveTests : IDisposable
{
    private readonly string _root;
    private WorkbenchViewModel? _vm;

    public AutoSaveTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-autosave-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        _vm?.StopWatching();
        TestDirectory.Delete(_root);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        return _vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_root, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static (TaskCompletionSource Signal, IDisposable Attach) WatchSave(WorkbenchViewModel vm)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        System.CodeDom.Compiler.IndentedTextWriter _ = null!;
        IDisposable subscription = new SaveWatcher(vm, signal);
        return (signal, subscription);
    }

    private sealed class SaveWatcher : IDisposable
    {
        private readonly TaskCompletionSource _signal;
        public SaveWatcher(WorkbenchViewModel vm, TaskCompletionSource signal)
        {
            _signal = signal;
            vm.Saved += () => _signal.TrySetResult();
        }
        public void Dispose() { }
    }

    [Fact]
    public async Task RenamePreservesDirtyContentAndUndoAndUpdatesRecentFiles()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "old.md");
        await File.WriteAllTextAsync(path, "original");
        await vm.OpenPathAsync(path);
        vm.SetMarkdown("dirty");
        Assert.Null(await vm.RenameDocumentAsync("renamed.md"));
        Assert.True(vm.IsDirty);
        Assert.Equal("dirty", vm.Markdown);
        Assert.Equal("original", await File.ReadAllTextAsync(vm.FilePath!));
        Assert.DoesNotContain(path, vm.RecentPaths);
        Assert.Equal(vm.FilePath, vm.RecentPaths[0]);
        vm.Undo();
        Assert.Equal("original", vm.Markdown);
        vm.ClearRecent();
        Assert.Empty(vm.RecentPaths);
    }

    [Fact]
    public async Task AutoSaveNeverOverwritesAnExternalChange()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "external.md");
        await File.WriteAllTextAsync(path, "original");
        await vm.OpenPathAsync(path);
        vm.SetAutoSave(true, 500);
        vm.Markdown = "local";
        await File.WriteAllTextAsync(path, "remote");
        await Task.Delay(1200);
        Assert.Equal("remote", await File.ReadAllTextAsync(path));
        Assert.Equal("local", vm.Markdown);
        Assert.True(vm.IsDirty);
        Assert.True(vm.HasExternalChanges);
    }

    [Fact]
    public async Task AutoSaveEnabled_WritesExistingFileAfterDelay()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "doc.md");
        await File.WriteAllTextAsync(path, "基线");
        await vm.OpenPathAsync(path);
        vm.SetAutoSave(true, 800);
        var (signal, _) = WatchSave(vm);

        vm.Markdown = "自动保存正文";
        var done = await Task.WhenAny(signal.Task, Task.Delay(4000));
        Assert.Equal(signal.Task, done);
        Assert.Equal("自动保存正文", await File.ReadAllTextAsync(path));
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public async Task AutoSaveDisabled_DoesNotWrite()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "off.md");
        await File.WriteAllTextAsync(path, "基线");
        await vm.OpenPathAsync(path);
        vm.SetAutoSave(false, 500);

        vm.Markdown = "不应落盘";
        await Task.Delay(1200);

        Assert.Equal("基线", await File.ReadAllTextAsync(path));
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public async Task AutoSave_WithoutPathDoesNothing()
    {
        var vm = CreateViewModel();
        vm.NewDocument();
        vm.SetAutoSave(true, 500);

        vm.Markdown = "无路径草稿";
        await Task.Delay(1200);

        Assert.True(vm.IsDirty);
    }
}
