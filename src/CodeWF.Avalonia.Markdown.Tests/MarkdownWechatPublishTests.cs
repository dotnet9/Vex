using CodeWF.Avalonia.Markdown;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownWechatPublishTests
{
    private const string MixedDocument = """
        # 标题

        第一段带 [外链一](https://a.example/x) 和 [外链二](https://b.example/y)，重复 [外链一](https://a.example/x)。

        锚点 [跳转](#section-1) 不受影响。

        ![远程图](https://img.example/a.png)

        ![本地图](images/local.png)

        ```mermaid
        graph TD; A-->B;
        ```

        <div class="raw">原始 HTML 块</div>

        公式：$$E=mc^2$$
        """;

    [Fact]
    public void LinkToFootnote_ConvertsExternalLinks_AppendsSection_DedupesByUrl()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            MixedDocument, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { LinkToFootnote = true, IncludeFragmentMarkers = false });

        var html = content.Html;
        
        Assert.DoesNotContain("<a href=\"https://", html);
        Assert.Contains("<sup", html);
        Assert.Contains("[1]</sup>", html);
        Assert.Contains("[2]</sup>", html);
        
        Assert.DoesNotContain("[3]</sup>", html);
        
        Assert.Contains("参考链接", html);
        Assert.Contains("https://a.example/x", html);
        Assert.Contains("https://b.example/y", html);
        
        Assert.Contains("<a href=\"#section-1\"", html);
    }

    [Fact]
    public void LinkToFootnote_DefaultOff_KeepsExternalAnchors()
    {
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            MixedDocument, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { IncludeFragmentMarkers = false });

        Assert.Contains("<a href=\"https://a.example/x\"", content.Html);
        Assert.DoesNotContain("<sup", content.Html);
        Assert.DoesNotContain("参考链接", content.Html);
    }

    [Fact]
    public void LinkToFootnote_LinkTextCarriesIntoFootnoteList()
    {
        const string document = "看 [官方文档](https://docs.example/guide) 了解更多。";
        var content = MarkdownSocialCopyRenderer.RenderMarkdown(
            document, MarkdownSocialCopyProfiles.Wechat,
            options: new MarkdownSocialCopyOptions { LinkToFootnote = true, IncludeFragmentMarkers = false });

        Assert.Contains("[1] 官方文档：https://docs.example/guide", content.Html);
    }

    [Fact]
    public void Audit_CountsPublishUnfriendlyElements()
    {
        var report = MarkdownWechatPublishAudit.Analyze(MixedDocument);

        Assert.Equal(3, report.ExternalLinks);
        Assert.Equal(1, report.AnchorLinks);
        Assert.Equal(1, report.RemoteImages);
        Assert.Equal(1, report.LocalImages);
        Assert.Equal(1, report.MermaidBlocks);
        Assert.Equal(1, report.MathBlocks);
        Assert.Equal(1, report.HtmlBlocks);

        
        var codes = report.Issues.Select(issue => issue.Code).ToHashSet();
        Assert.Contains(MarkdownWechatAuditCode.ExternalLinks, codes);
        Assert.Contains(MarkdownWechatAuditCode.RemoteImages, codes);
        Assert.Contains(MarkdownWechatAuditCode.MermaidBlocks, codes);
        Assert.Contains(MarkdownWechatAuditCode.MathBlocks, codes);
        Assert.Contains(MarkdownWechatAuditCode.HtmlBlocks, codes);
        Assert.Contains(MarkdownWechatAuditCode.WordCount, codes);
    }

    [Fact]
    public void Audit_WordCount_MixesCjkAndLatinWords()
    {
        var report = MarkdownWechatPublishAudit.Analyze("一二三 hello world");

        Assert.Equal(5, report.WordCount); 
        Assert.Equal(1, report.ReadingMinutes);
    }

    [Fact]
    public void Audit_ReadingMinutes_ScalesWithLength()
    {
        var report = MarkdownWechatPublishAudit.Analyze(new string('字', 401));

        Assert.Equal(401, report.WordCount);
        Assert.Equal(2, report.ReadingMinutes);
    }

    [Fact]
    public void Audit_EmptyDocument_NoIssuesNoMinutes()
    {
        var report = MarkdownWechatPublishAudit.Analyze(string.Empty);

        Assert.Equal(0, report.WordCount);
        Assert.Equal(0, report.ReadingMinutes);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public void Audit_FencedCodeExcluded_FromMathAndWordCount()
    {
        const string document = """
        正文一句。

        ```bash
        echo "$$not-math$$ 一二三四五六七八九十"
        ```
        """;
        var report = MarkdownWechatPublishAudit.Analyze(document);

        Assert.Equal(0, report.MathBlocks);
        
        Assert.Equal(4, report.WordCount);
    }
}
