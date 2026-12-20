using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.ViewModels;

[Collection("VexSequential")]
public sealed class DocumentRenameDeleteTests : IDisposable
{
    private readonly string _root;
    private WorkbenchViewModel? _vm;

    public DocumentRenameDeleteTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-rename-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        _vm?.StopWatching();
        TestDirectory.Delete(_root);
    }

    private string TempPath(string name) => Path.Combine(_root, name);

    private WorkbenchViewModel CreateVm()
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

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateNewFileName_EmptyReturnsError(string? name)
    {
        Assert.NotNull(WorkbenchViewModel.ValidateNewFileName(name));
    }

    [Theory]
    [InlineData("a\\b.md")]
    [InlineData("a/b.md")]
    [InlineData("a:b.md")]
    [InlineData("a*b.md")]
    [InlineData("a?b.md")]
    [InlineData("a\"b.md")]
    [InlineData("a<b.md")]
    [InlineData("a>b.md")]
    [InlineData("a|b.md")]
    public void ValidateNewFileName_IllegalCharsReturnError(string name)
    {
        Assert.NotNull(WorkbenchViewModel.ValidateNewFileName(name));
    }

    [Fact]
    public void ValidateNewFileName_ValidNameReturnsNull()
    {
        Assert.Null(WorkbenchViewModel.ValidateNewFileName("主题笔记.md"));
    }

    [Fact]
    public async Task RenameDocumentAsync_MovesFileAndKeepsContent()
    {
        var path = TempPath("旧名.md");
        await File.WriteAllTextAsync(path, "# 正文内容");
        var vm = CreateVm();
        await vm.OpenPathAsync(path);

        var error = await vm.RenameDocumentAsync("新名.md");

        Assert.Null(error);
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(TempPath("新名.md")));
        Assert.EndsWith("新名.md", vm.FilePath, StringComparison.Ordinal);
        Assert.Equal("# 正文内容", vm.Markdown);
    }

    [Fact]
    public async Task RenameDocumentAsync_DuplicateTargetReturnsError()
    {
        var path = TempPath("甲.md");
        await File.WriteAllTextAsync(path, "甲内容");
        await File.WriteAllTextAsync(TempPath("乙.md"), "乙内容");
        var vm = CreateVm();
        await vm.OpenPathAsync(path);

        var error = await vm.RenameDocumentAsync("乙.md");

        Assert.NotNull(error);
        Assert.True(File.Exists(path));
        Assert.Equal("甲内容", vm.Markdown);
    }

    [Fact]
    public async Task RenameDocumentAsync_UnsupportedExtensionReturnsError()
    {
        var path = TempPath("文档.md");
        await File.WriteAllTextAsync(path, "内容");
        var vm = CreateVm();
        await vm.OpenPathAsync(path);

        var error = await vm.RenameDocumentAsync("文档.docx");

        Assert.NotNull(error);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task DeleteDocument_RemovesFileAndResetsToNewDocument()
    {
        var path = TempPath("将删.md");
        await File.WriteAllTextAsync(path, "内容");
        var vm = CreateVm();
        await vm.OpenPathAsync(path);

        vm.DeleteDocument();

        Assert.False(File.Exists(path));
        Assert.False(vm.HasPath);
        Assert.Equal(string.Empty, vm.Markdown);
    }

    [Fact]
    public async Task DeleteDocument_WithoutPathIsNoOp()
    {
        var vm = CreateVm();
        vm.DeleteDocument();
        Assert.False(vm.HasPath);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task RenameFileAsync_NonCurrentFileMovesWithoutTouchingOpenDoc()
    {
        var openPath = TempPath("当前.md");
        await File.WriteAllTextAsync(openPath, "当前内容");
        var otherPath = TempPath("他人.md");
        await File.WriteAllTextAsync(otherPath, "他人内容");
        var vm = CreateVm();
        await vm.OpenPathAsync(openPath);

        var error = await vm.RenameFileAsync(otherPath, "改名.md");

        Assert.Null(error);
        Assert.False(File.Exists(otherPath));
        Assert.True(File.Exists(TempPath("改名.md")));
        Assert.Equal("当前内容", vm.Markdown);
        Assert.EndsWith("当前.md", vm.FilePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeleteFile_NonCurrentFileKeepsOpenDoc()
    {
        var openPath = TempPath("保留.md");
        await File.WriteAllTextAsync(openPath, "保留内容");
        var otherPath = TempPath("移除.md");
        await File.WriteAllTextAsync(otherPath, "移除内容");
        var vm = CreateVm();
        await vm.OpenPathAsync(openPath);

        vm.DeleteFile(otherPath);

        Assert.False(File.Exists(otherPath));
        Assert.True(File.Exists(openPath));
        Assert.Equal("保留内容", vm.Markdown);
        Assert.True(vm.HasPath);
    }

    [Fact]
    public async Task RenameFileAsync_MissingFileReturnsError()
    {
        var vm = CreateVm();
        var error = await vm.RenameFileAsync(TempPath("不存在.md"), "新名.md");
        Assert.NotNull(error);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task HasUnsavedDocumentsUnder_DetectsDirtyDocInRoot()
    {
        var path = TempPath("脏.md");
        await File.WriteAllTextAsync(path, "原文");
        var vm = CreateVm();
        await vm.OpenPathAsync(path);

        Assert.False(vm.HasUnsavedDocumentsUnder(_root));
        vm.SetMarkdown("改动");
        Assert.True(vm.HasUnsavedDocumentsUnder(_root));
    }

    [Fact]
    public async Task HasUnsavedDocumentsUnder_FalseForOtherRoot()
    {
        var outside = Path.Combine(_root, "外部");
        Directory.CreateDirectory(outside);
        var path = TempPath("外部.md");
        await File.WriteAllTextAsync(path, "原文");
        var vm = CreateVm();
        await vm.OpenPathAsync(path);
        vm.SetMarkdown("改动");

        Assert.False(vm.HasUnsavedDocumentsUnder(outside));
    }

    [Fact]
    public async Task RemoveRoot_CleansUpAndKeepsDisk()
    {
        var root = Path.Combine(_root, "被移除");
        Directory.CreateDirectory(root);
        var vm = CreateVm();
        vm.MountRoot(root);

        vm.RemoveRoot(root);

        Assert.DoesNotContain(root, vm.MountedRootPaths, StringComparer.OrdinalIgnoreCase);
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public async Task AssignFileToRoot_ChangesGroupingWithoutMovingOrReloadingTheFile()
    {
        var rootA = Path.Combine(_root, "根甲");
        var rootB = Path.Combine(_root, "根乙");
        Directory.CreateDirectory(rootA);
        Directory.CreateDirectory(rootB);
        var path = Path.Combine(rootA, "移动.md");
        await File.WriteAllTextAsync(path, "移动内容");
        var vm = CreateVm();
        vm.MountRoot(rootA);
        vm.MountRoot(rootB);

        await vm.OpenPathAsync(path);
        vm.SetMarkdown("编辑中的正文");
        var error = vm.AssignFileToRoot(path, rootB);

        Assert.Null(error);
        Assert.Equal("移动内容", File.ReadAllText(path));
        Assert.False(File.Exists(Path.Combine(rootB, "移动.md")));
        Assert.Equal(path, vm.FilePath);
        Assert.Equal("编辑中的正文", vm.Markdown);
        Assert.True(vm.CanUndo);
        Assert.True(vm.IsDirty);
        Assert.Empty(vm.MountedRoots[0].Tree);
        Assert.Equal(path, Assert.Single(vm.MountedRoots[1].Tree).FullPath);
        var restored = CreateVm();
        restored.MountRoot(rootA);
        restored.MountRoot(rootB);
        var assignments = System.Text.Json.JsonSerializer.Serialize(
            vm.WorkspaceAssignments, Vex.Serialization.VexJsonContext.Default.DictionaryStringString);
        restored.RestoreAssignments(
            System.Text.Json.JsonSerializer.Deserialize(assignments, Vex.Serialization.VexJsonContext.Default.DictionaryStringString)!);
        restored.RetryWatcher(rootA);
        Assert.Equal("根乙", restored.RootNameFor(path));
        Assert.Empty(restored.MountedRoots[0].Tree);
        Assert.Equal(path, Assert.Single(restored.MountedRoots[1].Tree).FullPath);
        restored.RemoveRoot(rootB);
        Assert.Equal(path, Assert.Single(restored.MountedRoots[0].Tree).FullPath);
        Assert.Empty(restored.WorkspaceAssignments);
        Assert.Null(vm.AssignFileToRoot(path, rootA));
        Assert.Empty(vm.WorkspaceAssignments);
        Assert.Equal(path, Assert.Single(vm.MountedRoots[0].Tree).FullPath);
        vm.StopWatching();
        restored.StopWatching();
    }

    [Fact]
    public async Task AssignFileToRoot_DuplicateNamesKeepDistinctPathsAndContent()
    {
        var rootA = Path.Combine(_root, "甲根");
        var rootB = Path.Combine(_root, "乙根");
        Directory.CreateDirectory(rootA);
        Directory.CreateDirectory(rootB);
        var path = Path.Combine(rootA, "同名.md");
        await File.WriteAllTextAsync(path, "内容");
        await File.WriteAllTextAsync(Path.Combine(rootB, "同名.md"), "已存在");
        var vm = CreateVm();

        vm.MountRoot(rootA);
        vm.MountRoot(rootB);
        var error = vm.AssignFileToRoot(path, rootB);

        Assert.Null(error);
        Assert.Equal(2, vm.MountedRoots[1].Tree.Select(file => file.FullPath).Distinct().Count());
        Assert.Equal("内容", File.ReadAllText(path));
        Assert.Equal("已存在", File.ReadAllText(Path.Combine(rootB, "同名.md")));
        Assert.Null(await vm.RenameFileAsync(path, "改名.md"));
        Assert.Equal("乙根", vm.RootNameFor(Path.Combine(rootA, "改名.md")));
        vm.StopWatching();
    }
}
