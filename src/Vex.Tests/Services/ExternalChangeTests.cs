using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ExternalChangeTests : IDisposable
{
    private readonly string _root;
    private WorkbenchViewModel? _vm;

    public ExternalChangeTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-external-tests", Guid.NewGuid().ToString("N"));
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

    [Fact]
    public async Task ExternalModification_CleanBufferAutoReloads()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "doc.md");
        await File.WriteAllTextAsync(path, "基线");
        await vm.OpenPathAsync(path);

        await File.WriteAllTextAsync(path, "外部改写");
        vm.Handle(new Vex.Core.Messaging.WorkspaceFilesChangedCommand(_root));

        Assert.True(vm.HasExternalChanges);
        await vm.ReloadFromDiskAsync();
        Assert.Equal("外部改写", vm.Markdown);
        Assert.Contains("重新加载", vm.StatusText);
    }

    [Fact]
    public async Task DirtyBuffer_RaisesConflictForChoice()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "dirty.md");
        await File.WriteAllTextAsync(path, "基线");
        await vm.OpenPathAsync(path);
        vm.Markdown = "编辑中";

        await File.WriteAllTextAsync(path, "外部改写");
        vm.Handle(new Vex.Core.Messaging.WorkspaceFilesChangedCommand(_root));

        Assert.True(vm.HasExternalChanges);
        Assert.True(vm.IsDirty);
        Assert.Equal("编辑中", vm.Markdown);
    }

    [Fact]
    public async Task Save_RequiresReloadBeforeReplacingAnExternalBaseline()
    {
        var vm = CreateViewModel();
        var path = Path.Combine(_root, "save.md");
        await File.WriteAllTextAsync(path, "基线");
        await vm.OpenPathAsync(path);
        await File.WriteAllTextAsync(path, "外部改写");
        vm.Handle(new Vex.Core.Messaging.WorkspaceFilesChangedCommand(_root));

        vm.Markdown = "我的新版本";
        await Assert.ThrowsAsync<DocumentConflictException>(() => vm.SaveAsync());
        Assert.Equal("外部改写", await File.ReadAllTextAsync(path));
        Assert.Equal("我的新版本", vm.Markdown);
        await vm.ReloadFromDiskAsync();
        Assert.False(vm.HasExternalChanges);
        vm.Markdown = "我的新版本";
        await vm.SaveAsync();
        vm.Handle(new Vex.Core.Messaging.WorkspaceFilesChangedCommand(_root));

        Assert.DoesNotContain("外部", vm.StatusText);
        Assert.Equal("我的新版本", await File.ReadAllTextAsync(path));
    }
}
