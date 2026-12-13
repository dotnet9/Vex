using Avalonia.Media;

using CodeWF.Avalonia.Markdown;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownWechatCopyImageTests(AvaloniaPlatformFixture platform)
{
    private const string MermaidDocument = """
        前言一段。

        ```mermaid
        graph TD
        A --> B
        ```

        结尾一段。
        """;

    private const string MathDocument = """
        行内 $x^2$ 与块级公式：

        $$
        E=mc^2
        $$

        结尾一段。
        """;

    [Fact]
    public void MermaidConverter_RendersPngWithLogicalSize()
    {
        var image = MarkdownCopyImageConverter.TryRenderMermaid("graph TD\nA --> B");

        Assert.NotNull(image);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, image.PngBytes.Take(4).ToArray());
        Assert.True(image.Width > 0);
        Assert.True(image.Height > 0);
    }

    [Fact]
    public void WechatCopy_MermaidToImage_InlinesDataUri_InsteadOfSource()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            MermaidDocument, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { MermaidToImage = true, IncludeFragmentMarkers = false });

        Assert.Contains("data:image/png;base64,", content.Html);
        Assert.Contains("max-width: 100%", content.Html);
        
        Assert.DoesNotContain("graph TD", content.Html);
    }

    [Fact]
    public void WechatCopy_MermaidDefaultOff_KeepsSourceCode()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            MermaidDocument, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.DoesNotContain("data:image/png;base64,", content.Html);
        Assert.Contains("graph TD", content.Html);
    }

    [Fact]
    public void WechatCopy_MathToImage_InlinesBlockAndInlineFormulas()
    {
        var content = platform.Run(() => MarkdownSocialCopyRenderer.RenderMarkdown(
            MathDocument, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { MathToImage = true, IncludeFragmentMarkers = false }));

        Assert.Contains("data:image/png;base64,", content.Html);
        
        Assert.Contains("display: block", content.Html);
        Assert.Contains("vertical-align: middle", content.Html);
        Assert.DoesNotContain("x^2", content.Html);
        Assert.DoesNotContain("E=mc^2", content.Html);
    }

    [Fact]
    public void WechatCopy_MathDefaultOff_KeepsLatexSource()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            MathDocument, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.DoesNotContain("data:image/png;base64,", content.Html);
        
        
        Assert.Contains("E=mc^", content.Html);
        Assert.Contains(">2</span>", content.Html);
        Assert.Contains("x^2", content.Html);
        
        Assert.DoesNotContain("MathInline", content.Html);
    }

    [Fact]
    public void MathConverter_RejectsEmptyAndWhitespace()
    {
        Assert.Null(platform.Run(() => MarkdownCopyImageConverter.TryRenderMath("   ", displayStyle: true, 16d, Colors.Black)));
        Assert.Null(platform.Run(() => MarkdownCopyImageConverter.TryRenderMath(string.Empty, displayStyle: false, 16d, Colors.Black)));
    }

    [Fact]
    public void MathConverter_RendersPngWithLogicalSize()
    {
        var image = platform.Run(() =>
            MarkdownCopyImageConverter.TryRenderMath("E=mc^2", displayStyle: true, 16d, Colors.Black));

        Assert.NotNull(image);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, image.PngBytes.Take(4).ToArray());
        Assert.True(image.Width > 2);
        Assert.True(image.Height > 2);
    }
}
