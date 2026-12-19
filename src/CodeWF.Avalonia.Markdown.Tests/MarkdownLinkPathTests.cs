using CodeWF.Avalonia.Markdown.Editor.Services;
using CodeWF.Avalonia.Markdown.Helpers;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownLinkPathTests : IDisposable
{
    private readonly string _root;

    public MarkdownLinkPathTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-link-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "get-started", "hello_world"));
        File.WriteAllText(Path.Combine(_root, "README.md"), "# demo");
        File.WriteAllText(Path.Combine(_root, "with space.md"), "demo");
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void RelativeFileLink_ResolvesAgainstDocumentDirectory()
    {
        var document = Path.Combine(_root, "README_CN.md");
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath("./README.md", document, out var resolved);
        Assert.True(ok);
        Assert.Equal(Path.Combine(_root, "README.md"), resolved);
    }

    [Fact]
    public void ParentDirectoryLink_ResolvesCorrectly()
    {
        var document = Path.Combine(_root, "get-started", "hello_world", "README.md");
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath("../../README.md", document, out var resolved);
        Assert.True(ok);
        Assert.Equal(Path.Combine(_root, "README.md"), resolved);
    }

    [Fact]
    public void DirectoryLink_TrailingSlash_ResolvesToDirectory()
    {
        var document = Path.Combine(_root, "README_CN.md");
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath("./get-started/hello_world/", document, out var resolved);
        Assert.True(ok);
        Assert.Equal(Path.Combine(_root, "get-started", "hello_world"), resolved);
        Assert.True(Directory.Exists(resolved));
    }

    [Fact]
    public void EncodedSpaceLink_DecodesAndResolves()
    {
        var document = Path.Combine(_root, "README_CN.md");
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath("./with%20space.md", document, out var resolved);
        Assert.True(ok);
        Assert.Equal(Path.Combine(_root, "with space.md"), resolved);
    }

    [Fact]
    public void FileUri_ResolvesToLocalPath()
    {
        var target = Path.Combine(_root, "README.md");
        var uri = new Uri(target);
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath(uri.ToString(), null, out var resolved);
        Assert.True(ok);
        Assert.Equal(target, resolved);
    }

    [Fact]
    public void AbsolutePath_ResolvesDirectly()
    {
        var target = Path.Combine(_root, "README.md");
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath(target, null, out var resolved);
        Assert.True(ok);
        Assert.Equal(target, resolved);
    }

    [Theory]
    [InlineData("https://example.com/page")]
    [InlineData("http://example.com")]
    [InlineData("mailto:a@b.com")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#anchor")]
    public void NonLocalTargets_ReturnFalse(string? url)
    {
        Assert.False(MarkdownLinkPathResolver.TryResolveLocalPath(url, null, out _));
    }

    [Fact]
    public void MissingTarget_StillResolvesFullPath()
    {
        var document = Path.Combine(_root, "README_CN.md");
        var ok = MarkdownLinkPathResolver.TryResolveLocalPath("./no-such-file.md", document, out var resolved);
        Assert.True(ok);
        Assert.Equal(Path.Combine(_root, "no-such-file.md"), resolved);
        Assert.False(MarkdownLinkPathResolver.Exists(resolved!));
    }
}

public sealed class MarkdownLinkLocatorTests
{
    [Fact]
    public void InlineLink_HitOnUrl_ReturnsUrl()
    {
        const string line = "先看 [Hello World](./get-started/hello_world/) 再说";
        var start = line.IndexOf('(', StringComparison.Ordinal) + 1;
        Assert.Equal("./get-started/hello_world/", MarkdownLinkLocator.FindLinkAtColumn(line, start + 2));
    }

    [Fact]
    public void InlineLink_HitOnText_ReturnsUrl()
    {
        const string line = "See [docs](./docs/intro.md) here";
        var start = line.IndexOf('[' , StringComparison.Ordinal) + 1;
        Assert.Equal("./docs/intro.md", MarkdownLinkLocator.FindLinkAtColumn(line, start));
    }

    [Fact]
    public void BareUrl_Hit_ReturnsUrl()
    {
        const string line = "visit https://idf.espressif.com/ now";
        var start = line.IndexOf("https", StringComparison.Ordinal) + 3;
        Assert.Equal("https://idf.espressif.com/", MarkdownLinkLocator.FindLinkAtColumn(line, start));
    }

    [Fact]
    public void Autolink_HitInsideBrackets_ReturnsUrl()
    {
        const string line = "mail <mailto:a@b.com> me";
        var start = line.IndexOf("mailto", StringComparison.Ordinal);
        Assert.Equal("mailto:a@b.com", MarkdownLinkLocator.FindLinkAtColumn(line, start + 2));
    }

    [Theory]
    [InlineData("no link here")]
    [InlineData("see [text] (url spaced)")]
    public void PlainText_ReturnsNull(string line)
    {
        for (var column = 0; column < line.Length; column++)
        {
            Assert.Null(MarkdownLinkLocator.FindLinkAtColumn(line, column));
        }
    }

    [Fact]
    public void EncodedUrl_InInlineLink_ReturnsEncodedUrl()
    {
        const string line = "[file](./my%20file.md)";
        var start = line.IndexOf("(", StringComparison.Ordinal) + 1;
        Assert.Equal("./my%20file.md", MarkdownLinkLocator.FindLinkAtColumn(line, start));
    }
}
