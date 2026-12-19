using System;
using System.Collections.Generic;
using System.IO;
using Vex.Core.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class LinkResolverTests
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

    ~LinkResolverTests()
    {
        try { Directory.Delete(_root, true); } catch { }
    }
}
