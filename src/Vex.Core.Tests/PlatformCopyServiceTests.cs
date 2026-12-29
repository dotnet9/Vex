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
        var style = Vex.Export.MarkdownExportStyle.Resolve("orangeheart", null);
        var html = PlatformCopyService.BuildHtml(Sample, SocialCopyProfiles.Wechat, 15, 1.9, "#ef7060", style: style);
        Assert.Contains("color:#2f251e", html);
        Assert.Contains("background:#fffaf5;", html);
        Assert.Contains("border:1px solid #fed7aa", html);
        Assert.Contains("background:#ffedd5", html);
        Assert.Contains("color:#7c2d12", html);
        Assert.Contains("background:#2f1d12", html);
        Assert.DoesNotContain("#30343b", html);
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
