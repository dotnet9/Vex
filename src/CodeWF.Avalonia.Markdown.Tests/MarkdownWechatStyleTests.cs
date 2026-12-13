using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Themes;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownWechatStyleTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void ExportStyle_HeadingColors_FollowTypographyTheme()
    {
        var style = MarkdownThemes.CreateExportStyle("OrangeHeart", null);

        Assert.Equal(6, style.HeadingColors.Count);
        
        
        Assert.NotEqual(style.BodyColor, style.HeadingColors[1]);
        Assert.Equal("#844641", style.HeadingColors[1]);
    }

    [Fact]
    public void ExportStyle_HeadingColors_FallbackWhenThemeLacksBrushes()
    {
        
        var style = MarkdownThemes.CreateExportStyle("nonexistent-theme", null);

        Assert.Equal(6, style.HeadingColors.Count);
        Assert.All(style.HeadingColors, color => Assert.NotEqual(style.BodyColor, color));
    }

    [Fact]
    public void WechatCopy_HeadingCarriesThemeColor()
    {
        var style = MarkdownThemes.CreateExportStyle("OrangeHeart", null);
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            "## 二级标题", MarkdownSocialCopyProfiles.Wechat,
            style: style,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains($"color: {style.HeadingColors[1]}", content.Html);
    }

    [Fact]
    public void WechatCopy_FrontMatter_ExcludedFromBody()
    {
        
        
        const string document = "---\ntitle: 测试文章\ndescription: 描述文本\ntags: [a, b]\n---\n\n## 正文标题\n\n正文一段。";
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            document, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.DoesNotContain("title:", content.Html);
        Assert.DoesNotContain("description:", content.Html);
        Assert.Contains("正文标题", content.Html);
        Assert.Contains("正文一段", content.Html);
    }

    [Fact]
    public void WechatCopy_CodeBlock_HighlightsTokensInline()
    {
        const string document = "```csharp\n// 注释\nvar name = \"值\";\n```";
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            document, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        
        Assert.Contains("<span style=\"color:#", content.Html);
        
        Assert.DoesNotContain("// 注释</code>", content.Html);
    }

    [Fact]
    public void WechatCopy_CodeBlock_DiffLinesColored()
    {
        const string document = "```diff\n+ added line\n- removed line\n```";
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            document, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains("color:#238636", content.Html);
        Assert.Contains("color:#DA3633", content.Html);
    }

    [Fact]
    public void Highlighter_PaletteFollowsCodeBackgroundLuminance()
    {
        var dark = MarkdownCodeHighlighterProxy.Highlight("var x = 1;", "csharp", "#18181B");
        var light = MarkdownCodeHighlighterProxy.Highlight("var x = 1;", "csharp", "#F6F8FA");

        
        Assert.Contains("#F87171", dark);
        Assert.Contains("#D73A49", light);
    }

    
    
    
    [Fact]
    public void WechatCopy_Quote_RendersSectionWithLonghandBackground()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            "> 引用一行", MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains("<section style=\"margin: 14px 0; padding: 8px 14px; border-left: 4px solid", content.Html);
        Assert.Contains("background-color: #", content.Html);
        Assert.DoesNotContain("<blockquote", content.Html);
        Assert.DoesNotContain("background:", content.Html);
    }

    [Fact]
    public void WechatCopy_CodeBlock_KeepsThemeBackground()
    {
        const string document = "```csharp\nvar name = \"值\";\n```";
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            document, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains("background-color: #F6F8FA;", content.Html);
        Assert.DoesNotContain("background:", content.Html);
    }

    [Fact]
    public void WechatCopy_InlineCode_UsesLonghandBackground()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            "行内 `code` 一枚", MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains("background-color: #efefef;", content.Html);
        Assert.DoesNotContain("background:", content.Html);
    }

    [Fact]
    public void WechatCopy_Table_HeaderKeepsBackgroundBodyKeepsHorizontalLinesOnly()
    {
        
        
        const string document = "| A | B |\n|---|---|\n| 1 | 2 |";
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            document, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        
        Assert.Contains(
            "<th style=\"background-color: #f9fafb; font-weight: bold; border-bottom: 2px solid #dfe2e5; padding: 8px 10px; text-align: left;\">",
            content.Html);
        Assert.Contains("<td style=\"border-bottom: 1px solid #dfe2e5; padding: 8px 10px; text-align: left;\">", content.Html);
        Assert.DoesNotContain("\"border: 1px solid", content.Html);
        Assert.DoesNotContain("background:", content.Html);
    }

    [Fact]
    public void WechatCopy_Heading2_UnderlineFollowsThemeColor()
    {
        
        
        var style = MarkdownThemes.CreateExportStyle("OrangeHeart", null);
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            "## 二级标题", MarkdownSocialCopyProfiles.Wechat,
            style: style,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains($"border-bottom: 2px solid {style.HeadingColors[1]}", content.Html);
    }

    [Fact]
    public void ExportStyle_TransparentBrushes_CompositeOverWhiteForCss()
    {
        
        
        var style = MarkdownThemes.CreateExportStyle(new ResourceDictionary
        {
            ["BorderCardBackground"] = new SolidColorBrush(new Color(0, 0, 0, 0)),
        });
        Assert.Equal("#FFFFFF", style.QuoteBackgroundColor);

        var dimmed = MarkdownThemes.CreateExportStyle(new ResourceDictionary
        {
            ["BorderCardBackground"] = new SolidColorBrush(new Color(128, 0, 0, 0)),
        });
        Assert.Equal("#7F7F7F", dimmed.QuoteBackgroundColor);
    }
}

internal static class MarkdownCodeHighlighterProxy
{
    public static string Highlight(string code, string? language, string background) =>
        MarkdownCodeHighlighter.Highlight(code, language, background);
}
