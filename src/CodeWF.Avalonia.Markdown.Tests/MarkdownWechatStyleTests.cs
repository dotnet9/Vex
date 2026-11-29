using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Themes;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 公众号复制样式穿透回归：逐级标题前景（排版主题的带色标题此前只取正文色，
/// 复制后全部退化成正文灰）与代码块语法着色（公众号剥掉 class 与样式表，
/// 着色只能内联到令牌级 span）。
/// 入平台集合：CreateExportStyle 构造 Styles/ResourceDictionary（Avalonia 类型），
/// 与 headless 会话并发初始化会竞态（AvaloniaHeadlessPlatform 跨线程异常）。
/// </summary>
[Collection("AvaloniaPlatform")]
public sealed class MarkdownWechatStyleTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void ExportStyle_HeadingColors_FollowTypographyTheme()
    {
        var style = MarkdownThemes.CreateExportStyle("OrangeHeart", null);

        Assert.Equal(6, style.HeadingColors.Count);
        // OrangeHeart 的带色标题取主题深赤陶（#844641，主题为浅底加深过），不再与正文同灰；
        // 具体值由主题目录决定，这里只钉「逐级色存在且脱离正文色」。
        Assert.NotEqual(style.BodyColor, style.HeadingColors[1]);
        Assert.Equal("#844641", style.HeadingColors[1]);
    }

    [Fact]
    public void ExportStyle_HeadingColors_FallbackWhenThemeLacksBrushes()
    {
        // 未注册主题：逐级色退化为强调色兜底，至少不再与正文同灰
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
        // 元数据不带进公众号正文：YamlFrontMatterBlock 继承 CodeBlock，
        // 不显式跳过会以代码块形态把 YAML 整段泄漏进复制内容。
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

        // 令牌级内联着色（公众号不认样式表）
        Assert.Contains("<span style=\"color:#", content.Html);
        // 注释与字符串着色后不再以纯文本形态出现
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

        // 同一关键字在深浅底下的关键字色不同（深底 #F87171 / 浅底 #D73A49）
        Assert.Contains("#F87171", dark);
        Assert.Contains("#D73A49", light);
    }
}

/// <summary>InternalsVisibleTo 已授权测试工程：internal 高亮器直接可达。</summary>
internal static class MarkdownCodeHighlighterProxy
{
    public static string Highlight(string code, string? language, string background) =>
        MarkdownCodeHighlighter.Highlight(code, language, background);
}
