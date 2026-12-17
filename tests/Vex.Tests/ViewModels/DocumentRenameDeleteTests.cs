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

    public DocumentRenameDeleteTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-rename-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string TempPath(string name) => Path.Combine(_root, name);

    private WorkbenchViewModel CreateVm()
    {
        return new WorkbenchViewModel(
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
}
