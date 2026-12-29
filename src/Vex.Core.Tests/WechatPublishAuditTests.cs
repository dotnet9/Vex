using System.Linq;
using Vex.Core.Export;
using Xunit;

namespace Vex.Core.Tests;

public sealed class WechatPublishAuditTests
{
    [Fact]
    public void Analyze_EmptyDocumentHasNoIssues()
    {
        var report = WechatPublishAudit.Analyze(string.Empty);
        Assert.Equal(0, report.WordCount);
        Assert.False(report.HasWarnings);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public void Analyze_CountsExternalAndAnchorLinks()
    {
        var report = WechatPublishAudit.Analyze("见 [官网](https://example.com) 与 [章节](#section)");
        Assert.Equal(1, report.ExternalLinks);
        Assert.Equal(1, report.AnchorLinks);
        Assert.Contains(report.Issues, issue => issue.Code == WechatAuditCode.ExternalLinks && issue.Count == 1);
    }

    [Fact]
    public void Analyze_SeparatesRemoteAndLocalImages()
    {
        var report = WechatPublishAudit.Analyze("![远程](https://cdn.example.com/a.png) ![本地](assets/b.png)");
        Assert.Equal(1, report.RemoteImages);
        Assert.Equal(1, report.LocalImages);
    }

    [Fact]
    public void Analyze_CountsMermaidBlocksOnly()
    {
        var report = WechatPublishAudit.Analyze("```mermaid\ngraph TD\nA-->B\n```\n\n```csharp\nvar x = 1;\n```");
        Assert.Equal(1, report.MermaidBlocks);
    }

    [Fact]
    public void Analyze_CountsMathBlocksOutsideFences()
    {
        var report = WechatPublishAudit.Analyze("公式 $$E=mc^2$$ 与 ```\n$$不计数$$\n``` 结束");
        Assert.Equal(1, report.MathBlocks);
    }

    [Fact]
    public void Analyze_CountsHtmlTags()
    {
        var report = WechatPublishAudit.Analyze("<div>块</div>\n\n正文 <b>加粗</b>");
        Assert.True(report.HtmlBlocks >= 4);
        Assert.Contains(report.Issues, issue => issue.Code == WechatAuditCode.HtmlBlocks);
    }

    [Fact]
    public void Analyze_WordCountMixesCjkAndLatin()
    {
        var report = WechatPublishAudit.Analyze("这是一段中文正文，包含 English words 三组。");
        Assert.True(report.WordCount >= 12);
        Assert.True(report.ReadingMinutes >= 1);
        Assert.Contains(report.Issues, issue => issue.Code == WechatAuditCode.WordCount);
    }

    [Fact]
    public void Analyze_CleanDocumentHasNoWarnings()
    {
        var report = WechatPublishAudit.Analyze("纯正文一段，无链接无图片。");
        Assert.False(report.HasWarnings);
        Assert.Equal(0, report.ExternalLinks);
        Assert.Equal(0, report.RemoteImages);
    }
}
