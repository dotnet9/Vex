using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ImageAttachmentTests : IDisposable
{
    private readonly string _root;

    public ImageAttachmentTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-image-attach-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private WorkbenchViewModel CreateViewModel()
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

    private string WriteSourceImage(string name, byte[] bytes)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string OpenDocument(WorkbenchViewModel vm, string name = "doc.md")
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, "# 标题\n\n正文。\n");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();
        return path;
    }

    [Fact]
    public async Task CopyImageFileAsync_CopiesIntoAssetsFolder()
    {
        var document = Path.Combine(_root, "doc.md");
        var source = WriteSourceImage("pic.png", [1, 2, 3]);
        var relative = await new AttachmentService().CopyImageFileAsync(document, source);
        Assert.Equal("assets/pic.png", relative);
        Assert.True(File.Exists(Path.Combine(_root, "assets", "pic.png")));
    }

    [Fact]
    public async Task CopyImageFileAsync_ReusesIdenticalCopy()
    {
        var document = Path.Combine(_root, "doc.md");
        var source = WriteSourceImage("pic.png", [1, 2, 3]);
        var service = new AttachmentService();
        var first = await service.CopyImageFileAsync(document, source);
        var second = await service.CopyImageFileAsync(document, source);
        Assert.Equal(first, second);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "assets")));
    }

    [Fact]
    public async Task CopyImageFileAsync_SuffixesDifferentContent()
    {
        var document = Path.Combine(_root, "doc.md");
        var source = WriteSourceImage("pic.png", [1, 2, 3]);
        var service = new AttachmentService();
        Assert.Equal("assets/pic.png", await service.CopyImageFileAsync(document, source));
        File.WriteAllBytes(source, [9, 9, 9]);
        Assert.Equal("assets/pic-1.png", await service.CopyImageFileAsync(document, source));
        File.WriteAllBytes(source, [8, 8, 8]);
        Assert.Equal("assets/pic-2.png", await service.CopyImageFileAsync(document, source));
        Assert.Equal(3, Directory.GetFiles(Path.Combine(_root, "assets")).Length);
    }

    [Fact]
    public async Task SaveImageReferenceAsync_ReturnsEscapedRelativeByDefault()
    {
        var vm = CreateViewModel();
        OpenDocument(vm);
        var source = WriteSourceImage("my pic.png", [1, 2, 3]);
        var reference = await vm.SaveImageReferenceAsync(source);
        Assert.Equal("assets/my%20pic.png", reference);
        Assert.True(File.Exists(Path.Combine(_root, "assets", "my pic.png")));
    }

    [Fact]
    public async Task SaveImageReferenceAsync_AbsoluteUriWhenCopyDisabled()
    {
        var vm = CreateViewModel();
        var document = OpenDocument(vm);
        vm.ConfigureWriting(new WritingPreferences().Normalize() with { ImageCopy = false });
        var source = WriteSourceImage("pic.png", [1, 2, 3]);
        var reference = await vm.SaveImageReferenceAsync(source);
        Assert.Equal(new Uri(source).AbsoluteUri, reference);
        Assert.False(Directory.Exists(Path.Combine(_root, "assets")));
        Assert.Equal(Path.Combine(_root, "doc.md"), document);
    }

    [Fact]
    public async Task SaveImageReferenceAsync_AbsoluteUriWhenRelativeDisabled()
    {
        var vm = CreateViewModel();
        OpenDocument(vm);
        vm.ConfigureWriting(new WritingPreferences().Normalize() with { ImageRelative = false });
        var source = WriteSourceImage("pic.png", [1, 2, 3]);
        var reference = await vm.SaveImageReferenceAsync(source);
        Assert.True(File.Exists(Path.Combine(_root, "assets", "pic.png")));
        Assert.Equal(new Uri(Path.Combine(_root, "assets", "pic.png")).AbsoluteUri, reference);
    }

    [Fact]
    public async Task SaveImageReferenceAsync_AbsoluteUriForUntitledDocument()
    {
        var vm = CreateViewModel();
        var source = WriteSourceImage("pic.png", [1, 2, 3]);
        var reference = await vm.SaveImageReferenceAsync(source);
        Assert.Equal(new Uri(source).AbsoluteUri, reference);
        Assert.False(Directory.Exists(Path.Combine(_root, "assets")));
    }

    [Fact]
    public void EscapeRelativePath_EscapesSegmentsKeepsSlashes()
    {
        Assert.Equal("assets/my%20pic.png", Vex.Core.Paste.ImageFiles.EscapeRelativePath("assets/my pic.png"));
        Assert.Equal("assets/pic.png", Vex.Core.Paste.ImageFiles.EscapeRelativePath("assets/pic.png"));
        Assert.Equal("assets/a%20b/c.png", Vex.Core.Paste.ImageFiles.EscapeRelativePath(@"assets\a b\c.png"));
    }

    [Fact]
    public void WritingPreferences_ImageTogglesRoundTrip()
    {
        var defaults = WritingPreferences.From(new Vex.Core.Models.AppSettings());
        Assert.True(defaults.ImageCopy);
        Assert.True(defaults.ImageRelative);
        var applied = new WritingPreferences().Normalize() with { ImageCopy = false, ImageRelative = false };
        var back = WritingPreferences.From(applied.Apply(new Vex.Core.Models.AppSettings()));
        Assert.False(back.ImageCopy);
        Assert.False(back.ImageRelative);
    }
}
