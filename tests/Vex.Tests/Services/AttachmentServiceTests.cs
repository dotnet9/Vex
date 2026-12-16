using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class AttachmentServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AttachmentService _service;

    public AttachmentServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-attachment-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _service = new AttachmentService();
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string DocumentPath => Path.Combine(_root, "doc.md");

    [Fact]
    public async Task SaveImage_CreatesAssetsDirectoryAndReturnsRelativePath()
    {
        var relative = await _service.SaveImageAsync(DocumentPath, [1, 2, 3], "截图.png");

        Assert.Equal("assets/截图.png", relative);
        Assert.True(File.Exists(Path.Combine(_root, "assets", "截图.png")));
    }

    [Fact]
    public async Task SaveImage_SameContentReusesFile()
    {
        var first = await _service.SaveImageAsync(DocumentPath, [1, 2, 3], "图.png");
        var second = await _service.SaveImageAsync(DocumentPath, [1, 2, 3], "图.png");

        Assert.Equal(first, second);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "assets")));
    }

    [Fact]
    public async Task SaveImage_DifferentContentDoesNotOverwrite()
    {
        var first = await _service.SaveImageAsync(DocumentPath, [1, 2, 3], "图.png");
        var second = await _service.SaveImageAsync(DocumentPath, [9, 9, 9], "图.png");

        Assert.NotEqual(first, second);
        Assert.Equal(2, Directory.GetFiles(Path.Combine(_root, "assets")).Length);
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(Path.Combine(_root, "assets", "图.png")));
    }

    [Fact]
    public async Task SaveImage_ExplicitConfirmOverwrites()
    {
        await _service.SaveImageAsync(DocumentPath, [1, 2, 3], "图.png");
        var second = await _service.SaveImageAsync(DocumentPath, [9, 9, 9], "图.png",
            confirmOverwrite: (_, _) => true);

        Assert.Equal("assets/图.png", second);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "assets")));
        Assert.Equal([9, 9, 9], await File.ReadAllBytesAsync(Path.Combine(_root, "assets", "图.png")));
    }

    [Fact]
    public async Task SaveImage_AddsExtensionWhenMissing()
    {
        var relative = await _service.SaveImageAsync(DocumentPath, [1], "无名");

        Assert.EndsWith(".png", relative);
        Assert.True(File.Exists(Path.Combine(_root, "assets", Path.GetFileName(relative))));
    }

    [Fact]
    public async Task SaveImage_EmptyBytesThrows()
    {
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await _service.SaveImageAsync(DocumentPath, [], "图.png"));
    }

    [Fact]
    public async Task SaveImage_KeepsDirectoryRelationPerDocument()
    {
        var docSub = Path.Combine(_root, "章节", "doc.md");
        Directory.CreateDirectory(Path.GetDirectoryName(docSub)!);
        await _service.SaveImageAsync(docSub, [1], "图.png");
        await _service.SaveImageAsync(DocumentPath, [2], "图.png");

        Assert.True(File.Exists(Path.Combine(_root, "章节", "assets", "图.png")));
        Assert.True(File.Exists(Path.Combine(_root, "assets", "图.png")));
    }
}
