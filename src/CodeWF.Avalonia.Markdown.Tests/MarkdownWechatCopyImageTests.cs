using Avalonia.Media;

using CodeWF.Avalonia.Markdown;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 公众号复制转图回归：mermaid 与数学公式在公众号环境都不渲染（前者不执行 JS、
/// 后者不认 LaTeX），复制时离屏渲染为 PNG 内联（data URI，公众号粘贴时自动转存
/// 素材库），渲染失败回落源码展示。转图由选项控制、默认关——知乎/掘金保持原行为。
/// mermaid 走 Mermaider + SKSvg（纯 Skia）；公式走 MarkdownMathView 离屏量测 +
/// RenderTargetBitmap——渲染平台只在 headless UI 线程可用，公式相关断言必须
/// 经 platform.Run 派发（工作线程上 IPlatformRenderInterface 未初始化）。
/// </summary>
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
        // 源码降级路径不再出现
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
        // 块级公式：居中块图；行内公式：基线对齐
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
        // 块级公式走 MathBlock → CodeBlock 降级（降级路径同样过令牌着色，数字被 span
        // 分段，断言按分段后形态）；行内公式回落行内代码样式的 LaTeX 源码。
        Assert.Contains("E=mc^", content.Html);
        Assert.Contains(">2</span>", content.Html);
        Assert.Contains("x^2", content.Html);
        // 回归钉：MathInline 不继承 CodeInline，此前落 _ 分支把类型名输出进正文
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
