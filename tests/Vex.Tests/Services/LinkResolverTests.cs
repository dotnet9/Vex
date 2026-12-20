using System;
using System.Collections.Generic;
using System.IO;
using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class LinkResolverTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "vex-link-tests", Guid.NewGuid().ToString("N"));

    private string Doc() => Path.Combine(_root, "docs", "readme.md");

    private void Touch(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public void RelativeDirectory_ResolvesAsDirectory()
    {
        Touch(Path.Combine(_root, "docs", "get-started", "index.md"));
        var link = LinkResolver.Resolve("./get-started/", Doc());
        Assert.Equal(ResolvedLinkKind.Directory, link.Kind);
        Assert.True(Directory.Exists(link.Path));
    }

    [Fact]
    public void RelativeMarkdown_ResolvesAsOpenInApp()
    {
        Touch(Path.Combine(_root, "docs", "guide.md"));
        var link = LinkResolver.Resolve("./guide.md", Doc());
        Assert.Equal(ResolvedLinkKind.OpenInApp, link.Kind);
    }

    [Fact]
    public void RelativeWithoutExtension_TriesMarkdown()
    {
        Touch(Path.Combine(_root, "docs", "guide.md"));
        var link = LinkResolver.Resolve("guide", Doc());
        Assert.Equal(ResolvedLinkKind.OpenInApp, link.Kind);
    }

    [Fact]
    public void Http_ResolvesAsWeb()
    {
        var link = LinkResolver.Resolve("https://example.com/page", Doc());
        Assert.Equal(ResolvedLinkKind.Web, link.Kind);
    }

    [Fact]
    public void MissingTarget_ResolvesAsNotFound()
    {
        var link = LinkResolver.Resolve("./ghost/", Doc());
        Assert.Equal(ResolvedLinkKind.NotFound, link.Kind);
    }

    [Fact]
    public void ParentRelative_ResolvesWithinRoot()
    {
        Touch(Path.Combine(_root, "assets", "logo.png"));
        var link = LinkResolver.Resolve("../assets/logo.png", Path.Combine(_root, "docs", "readme.md"));
        Assert.Equal(ResolvedLinkKind.File, link.Kind);
    }

    public LinkResolverTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void EditorCandidatesAreNotRemovedAsTheirOwnDuplicates()
    {
        var code = Path.Combine(_root, "Programs", "Microsoft VS Code", "Code.exe");
        Touch(code);
        Assert.Contains(("VS Code", code), ExternalEditorScanner.ScanIn(_root, _root, _root));
    }

    [Fact]
    public void EscapedFilePathsAndAnchorsUseTheOriginalDocumentFolder()
    {
        var path = Path.Combine(_root, "docs", "file name.markdown");
        Touch(path);
        Assert.Equal(new ResolvedLink(ResolvedLinkKind.OpenInApp, path), LinkResolver.Resolve("file%20name.markdown#one", Doc()));
        Assert.Equal(path, LinkResolver.Resolve(new Uri(path).AbsoluteUri, Doc()).Path);
        Assert.Equal(ResolvedLinkKind.NotFound, LinkResolver.Resolve("javascript:void(0)", Doc()).Kind);
    }

    [Theory]
    [InlineData("example.org", true)]
    [InlineData("https://example.com.other.org", true)]
    [InlineData("https://EXAMPLE.com/about", false)]
    [InlineData("查看文档", false)]
    public void DisplayedDomainMustMatchDestination(string label, bool mismatch) =>
        Assert.Equal(mismatch, LinkResolver.DomainMismatch(label, "https://example.com"));

    [Fact]
    public void CaretResolvesOnlyTheClickedMarkdownLink()
    {
        var line = "前文\n[one](a.md) [two](notes(1).md) ![image](img.png)";
        var hit = LinkResolver.AtOffset(line, line.IndexOf("two", StringComparison.Ordinal));
        Assert.Equal(("two", "notes(1).md"), hit);
        Assert.Null(LinkResolver.AtOffset(line, 0));
        Assert.Null(LinkResolver.AtOffset(line, line.IndexOf("image", StringComparison.Ordinal)));
    }
}
