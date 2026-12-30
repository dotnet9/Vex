using System.Text.RegularExpressions;
using Vex.Core.Export;
using Xunit;

namespace Vex.Core.Tests;

public sealed class PlatformCopyServiceTests
{
    private const string Sample = "# 标题一\n\n## 小节\n\n正文段落，带 **加粗** 与 [链接](https://example.com/a)。\n\n> 引用\n\n```csharp\nvar x = 1;\n```\n\n| 列一 | 列二 |\n| --- | --- |\n| 甲 | 乙 |\n";

    [Fact]
    public void BuildHtml_WechatUsesNarrowCanvasAndFootnoteSection()
    {
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#789889");
        Assert.Contains("max-width:760px", html);
        Assert.Contains("参考链接", html);
        Assert.Matches(new Regex("https://example\\.com/a"), html);
        Assert.DoesNotContain("本文由", html);
    }

    [Fact]
    public void BuildHtml_JuejinAppendsSignatureAndWideCanvas()
    {
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Juejin, 16, 1.9, "#4338CA");
        Assert.Contains("max-width:820px", html);
        Assert.Contains("本文由", html);
        Assert.Contains("维刻 Vex", html);
        Assert.DoesNotContain("参考链接", html);
    }

    [Fact]
    public void BuildHtml_ZhihuKeepsCanvasWithoutFootnotesOrSuffix()
    {
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Zhihu, 16, 1.9, "#4338CA");
        Assert.Contains("max-width:740px", html);
        Assert.DoesNotContain("本文由", html);
        Assert.DoesNotContain("参考链接", html);
    }

    [Fact]
    public void BuildHtml_TypographyMetricsDriveRootStyle()
    {
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 17, 2.1, "#789889");
        Assert.Contains("font-size:17px", html);
        Assert.Contains("line-height:39.1px", html);
    }

    [Fact]
    public void BuildHtml_HeadingsUseAccentAndCenteredH1()
    {
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#789889");
        Assert.Contains("text-align:center", html);
        Assert.Contains("color:#789889", html);
        Assert.Contains("border-left:4px solid #789889", html);
    }

    [Fact]
    public void BuildHtml_SanitizesScriptsAndUnsafeUrls()
    {
        var dirty = Sample + "\n\n<script>alert(1)</script>\n\n<a href=\"javascript:alert(2)\">坏链接</a>";
        var html = PlatformCopyService.BuildHtml(dirty, SocialCopyProfiles.Wechat);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("javascript:", html);
    }

    [Fact]
    public void Resolve_MapsKnownAliasesAndDefaultsToZhihu()
    {
        Assert.Equal(SocialCopyTarget.Wechat, SocialCopyProfiles.Resolve("wechat").Target);
        Assert.Equal(SocialCopyTarget.Wechat, SocialCopyProfiles.Resolve("微信公众号").Target);
        Assert.Equal(SocialCopyTarget.Juejin, SocialCopyProfiles.Resolve("juejin").Target);
        Assert.Equal(SocialCopyTarget.Zhihu, SocialCopyProfiles.Resolve("未知平台").Target);
    }

    [Fact]
    public void BuildHtml_WithoutStyleKeepsLegacyColors()
    {
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#789889");
        Assert.Contains("color:#30343b", html);
        Assert.Contains("background:#f7f7f8", html);
        Assert.Contains("background:#f5f6f7", html);
    }

    [Fact]
    public void BuildHtml_ThemeStyleReplacesColorsAcrossElements()
    {
        const string doc = "# 标题一\n\n行内代码 `var y = 2;` 与 [链接](https://example.com/a)。\n\n> 引用\n\n```csharp\nvar x = 1;\n```\n\n| 列一 | 列二 |\n| --- | --- |\n| 甲 | 乙 |\n";
        var style = Vex.Export.MarkdownExportStyle.Resolve("orangeheart", null);
        var html = PlatformCopyService.BuildHtml(doc, SocialCopyProfiles.Wechat, 15, 1.9, "#ef7060", style: style);
        Assert.Contains("color:#2f251e", html);
        Assert.Contains("background:#fffaf5;", html);
        Assert.Contains("border-bottom:1px solid #fed7aa", html);
        Assert.Contains("background:#fff7ed", html);
        Assert.Contains("color:#7c2d12", html);
        Assert.Contains("background:#2f1d12", html);
        Assert.Contains("background:transparent", html);
        Assert.DoesNotContain("<blockquote", html);
        Assert.DoesNotContain("#30343b", html);
    }

    [Fact]
    public void BuildHtml_CodeInsidePreIsTransparentAndHighlighted()
    {
        Vex.Core.Export.ExportService.CodeHighlighter = (language, code) =>
            "<span style=\"color:#D73A49\">" + System.Net.WebUtility.HtmlEncode(code.Split('\n')[0]) + "</span>";
        try
        {
            var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat);
            Assert.Contains("color:#D73A49", html);
            Assert.Contains("background:transparent", html);
        }
        finally
        {
            Vex.Core.Export.ExportService.CodeHighlighter = null;
        }
    }

    [Fact]
    public void BuildHtml_TaskListUsesGlyphsAndAlertGetsInlineColor()
    {
        const string doc = "- [x] 已完成项\n- [ ] 待办项\n\n> [!TIP]\n> 提示内容\n";
        var html = PlatformCopyService.BuildHtml(doc, SocialCopyProfiles.Wechat, 15, 1.9, "#789889");
        Assert.Contains("✔", html);
        Assert.Contains("□", html);
        Assert.DoesNotContain("<input", html);
        Assert.Contains("border-left:3px solid #1A7F37", html);
        Assert.Contains("💡 TIP", html);
        Assert.DoesNotContain("color:#6b7280;\">\n", html);
    }

    [Fact]
    public void BuildHtml_QuoteKeepsBodyColorWithoutFakeBackground()
    {
        const string doc = "> 引用正文\n";
        var style = Vex.Export.MarkdownExportStyle.Resolve("orangeheart", null) with { QuoteBackgroundColor = string.Empty };
        var html = PlatformCopyService.BuildHtml(doc, SocialCopyProfiles.Wechat, 15, 1.9, "#ef7060", style: style);
        Assert.DoesNotContain("background:;", html);
        Assert.Contains("border-left:3px solid #fb923c", html);
        Assert.DoesNotContain("color:#6b5a4c;\">\n", html);
    }

    [Fact]
    public void BuildHtml_ThemeStyleColorsWechatFootnotes()
    {
        var style = Vex.Export.MarkdownExportStyle.Resolve("orangeheart", null);
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#ef7060", style: style);
        Assert.Contains("参考链接", html);
        Assert.Contains("color:#6b5a4c", html);
    }

    [Fact]
    public void BuildHtml_DifferentThemesProduceDifferentHtml()
    {
        var ink = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#789889",
            style: Vex.Export.MarkdownExportStyle.Resolve("inkblack", null));
        var orange = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#789889",
            style: Vex.Export.MarkdownExportStyle.Resolve("orangeheart", null));
        Assert.NotEqual(ink, orange);
        Assert.Contains("color:#e5e7eb", ink);
    }

    [Fact]
    public void BuildPlain_StripsAllMarkup()
    {
        var plain = PlatformCopyService.BuildPlain(Sample);
        Assert.DoesNotContain("<", plain);
        Assert.Contains("标题一", plain);
        Assert.Contains("加粗", plain);
    }
}
