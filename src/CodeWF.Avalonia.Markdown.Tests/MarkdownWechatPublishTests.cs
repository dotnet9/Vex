using CodeWF.Avalonia.Markdown;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 公众号发布链路回归：外链转文末引用（LinkToFootnote——公众号正文外链不可点击，
/// &lt;a&gt; 会被剥成死文字；转成「锚点 [n] + 文末清单」保住引用信息）与发布审计
/// 计数（外链/远程图/mermaid/公式/原始 HTML/字数）。纯逻辑测试，不依赖 Avalonia 平台。
/// </summary>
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
        // 外链全部脱离 <a>：三个外链（含一个重复）都转为锚点引用
        Assert.DoesNotContain("<a href=\"https://", html);
        Assert.Contains("<sup", html);
        Assert.Contains("[1]</sup>", html);
        Assert.Contains("[2]</sup>", html);
        // 重复 URL 复用首个序号：[1] 出现两次、[2] 一次，无 [3]
        Assert.DoesNotContain("[3]</sup>", html);
        // 文末清单：标题 + 去重后的两条目
        Assert.Contains("参考链接", html);
        Assert.Contains("https://a.example/x", html);
        Assert.Contains("https://b.example/y", html);
        // 锚点链接保持 <a> 可跳转（编辑器内预览语义）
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

        // 问题清单只收非零警告 + 字数信息行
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

        Assert.Equal(5, report.WordCount); // 3 个 CJK 字 + 2 个拉丁词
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
        // 正文口径只数围栏外：正文一句(4) + bash(1) + echo(1) + not(1) + math(1) —— 代码内容里的 CJK 不计
        Assert.Equal(4, report.WordCount);
    }
}
