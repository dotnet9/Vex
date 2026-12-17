using System.Linq;
using Vex.Core.Export;
using Xunit;

namespace Vex.Core.Tests;

public sealed class PlatformCopyServiceTests
{
    [Fact]
    public void BuildHtml_WrapsSectionWithInlineBase()
    {
        var html = PlatformCopyService.BuildHtml("# 标题\n\n正文段落。");
        Assert.StartsWith("<section style=", html, StringComparison.Ordinal);
        Assert.Contains("max-width:100%", html, StringComparison.Ordinal);
        Assert.Contains("正文段落。", html, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildHtml_InlineStylesHeadingsAndParagraphs()
    {
        var html = PlatformCopyService.BuildHtml("## 小节\n\n段落");
        Assert.Contains("<h2 style=\"", html, StringComparison.Ordinal);
        Assert.Contains("font-weight:600", html, StringComparison.Ordinal);
        Assert.Contains("<p style=\"margin:0 0 16px;\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildHtml_InlineStylesTables()
    {
        var html = PlatformCopyService.BuildHtml("| 列一 | 列二 |\n| --- | --- |\n| 甲 | 乙 |");
        Assert.Contains("<table style=\"width:100%;border-collapse:collapse;", html, StringComparison.Ordinal);
        Assert.Contains("border:1px solid #d9dfe3;padding:8px 12px;", html, StringComparison.Ordinal);
        Assert.Contains("甲", html, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildHtml_StripsScriptAndHandlers()
    {
        var html = PlatformCopyService.BuildHtml("正文<script>alert(1)</script>");
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildPlain_StripsTagsAndDecodesEntities()
    {
        var plain = PlatformCopyService.BuildPlain("**加粗** 与 [链接](https://example.com)");
        Assert.DoesNotContain('<', plain);
        Assert.DoesNotContain('>', plain);
        Assert.Contains("加粗", plain, StringComparison.Ordinal);
        Assert.Contains("链接", plain, StringComparison.Ordinal);
    }
}
