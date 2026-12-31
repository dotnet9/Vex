using Vex.Core.Export;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class ExportServiceTests : IDisposable
{
    private readonly string _root;

    public ExportServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-export-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ExportHtml_WritesCompleteDocument()
    {
        var output = Path.Combine(_root, "out.html");
        await ExportService.ExportHtmlAsync("# 标题\n\n正文。\n", output);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("<h1", html);
        Assert.Contains("标题", html);
        Assert.Contains("正文", html);
        Assert.Contains("</html>", html);
    }

    [Fact]
    public async Task ExportHtml_RebasesImagesAndKeepsTasksAndTableHeader()
    {
        var source = Path.Combine(_root, "文档.md");
        var output = Path.Combine(_root, "other", "result.html");
        var document = new Vex.Export.MarkdownExportDocument(
            "前 ![a & b](assets/a%20b.png) 后\n\n- [x] 完成\n\n| 唯一表头 |\n| --- |\n| 值 |", source);
        await ExportService.ExportAsync(document, "html", output);
        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("前 <img src=\"../assets/a%20b.png\" alt=\"a &amp; b\"> 后", html);
        Assert.Contains("disabled checked", html);
        Assert.Equal(2, html.Split("唯一表头").Length);
        Assert.DoesNotContain("\uFFFC", html);
    }

    [Fact]
    public async Task Export_RejectsSourcePathWithoutChangingContents()
    {
        var source = Path.Combine(_root, "original.md");
        await File.WriteAllTextAsync(source, "original");
        var document = new Vex.Export.MarkdownExportDocument("draft", source);
        foreach (var format in new[] { "pdf", "docx", "png", "html", "md" })
            await Assert.ThrowsAsync<IOException>(() => ExportService.ExportAsync(document, format, Path.Combine(_root, ".", "original.md")));
        Assert.Equal("original", await File.ReadAllTextAsync(source));
    }

    [Fact]
    public async Task ExportHtml_UsesFrontMatterTitleAndStripsBlock()
    {
        var output = Path.Combine(_root, "fm.html");
        var markdown = "---\ntitle: 我的作品\n---\n\n# 开篇\n";
        await ExportService.ExportHtmlAsync(markdown, output);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("<title>我的作品</title>", html);
        Assert.Contains("fm-key", html);
        Assert.DoesNotContain("---\ntitle", html);
        Assert.Contains("开篇", html);
    }

    [Fact]
    public async Task ExportHtml_FrontMatterStrippedFromBody()
    {
        var output = Path.Combine(_root, "strip.html");
        var markdown = "---\ntags: 甲\n---\n\n正文内容\n";
        await ExportService.ExportHtmlAsync(markdown, output);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("甲", html);
        Assert.DoesNotContain("<hr", html[..html.IndexOf("正文内容", StringComparison.Ordinal)]);
    }

    [Fact]
    public async Task ExportHtml_RenderTablesAndLists()
    {
        var output = Path.Combine(_root, "table.html");
        var markdown = "- 甲项\n- 乙项\n\n| 列一 | 列二 |\n| --- | --- |\n| 甲 | 乙 |\n";
        await ExportService.ExportHtmlAsync(markdown, output);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("<li>", html);
        Assert.Contains("<table>", html);
    }

    [Fact]
    public void RenderBodyHtml_InlineBoldItalicCodeLinkStrike()
    {
        var html = ExportService.RenderBodyHtml("**加粗** 与 *斜体*\n\n`代码`\n\n~~删除~~\n\n[链接](https://example.com)");

        Assert.Contains("<strong>加粗</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<em>斜体</em>", html, StringComparison.Ordinal);
        Assert.Contains("<code>代码</code>", html, StringComparison.Ordinal);
        Assert.Contains("<del>删除</del>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://example.com\">链接</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderBodyHtml_MixedBoldItalicKeepsBoth()
    {
        var html = ExportService.RenderBodyHtml("***混合***");

        Assert.Contains("<strong>", html, StringComparison.Ordinal);
        Assert.Contains("<em>", html, StringComparison.Ordinal);
        Assert.Contains("混合", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderBodyHtml_HeadingAndQuoteCarryInlineStyles()
    {
        var html = ExportService.RenderBodyHtml("## **标题** 加粗\n\n> 引用 `代码`");

        Assert.Contains("<h2>", html, StringComparison.Ordinal);
        Assert.Contains("<strong>标题</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<blockquote>", html, StringComparison.Ordinal);
        Assert.Contains("<code>代码</code>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderBodyHtml_TableCellCarriesInlineStyles()
    {
        var html = ExportService.RenderBodyHtml("| 表头 | 列 |\n| --- | --- |\n| **甲** | 乙 |");

        Assert.Contains("<th>", html, StringComparison.Ordinal);
        Assert.Contains("<strong>甲</strong>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportHtmlWithStandaloneCss_BakesTypographyCssInsteadOfDefault()
    {
        var output = Path.Combine(_root, "typed.html");
        var css = "body{font-family:Georgia,\"Noto Serif SC\",serif;line-height:2.05;color:#3a2e2e}";

        await ExportService.ExportHtmlAsyncWithStandaloneCss("# 标题\n\n正文。", output, css);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("Noto Serif SC", html, StringComparison.Ordinal);
        Assert.DoesNotContain("max-width:820px", html, StringComparison.Ordinal);
        Assert.Contains("正文。", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportHtml_WithoutCssKeepsDefaultScaffold()
    {
        var output = Path.Combine(_root, "plain.html");
        await ExportService.ExportHtmlAsync("# 标题\n\n正文。", output);

        var html = await File.ReadAllTextAsync(output);
        Assert.Contains("max-width:820px", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportHtml_AppliesHighlighterAndMermaidResolver()
    {
        var originalHighlighter = ExportService.CodeHighlighter;
        var originalResolver = ExportService.MermaidSvgResolver;
        try
        {
            ExportService.CodeHighlighter = (language, code) => "<span style=\"color:#123456\">" + code + "</span>";
            ExportService.MermaidSvgResolver = _ => "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"></svg>";
            var output = Path.Combine(_root, "diagram.html");
            await ExportService.ExportHtmlAsync("```csharp\nvar value = 1;\n```\n\n```mermaid\nflowchart LR\n A --> B\n```\n", output);

            var html = await File.ReadAllTextAsync(output);
            Assert.Contains("color:#123456", html, StringComparison.Ordinal);
            Assert.Contains("<div class=\"vex-mermaid\">", html, StringComparison.Ordinal);
            Assert.Contains("<svg", html, StringComparison.Ordinal);
        }
        finally
        {
            ExportService.CodeHighlighter = originalHighlighter;
            ExportService.MermaidSvgResolver = originalResolver;
        }
    }

    [Fact]
    public async Task ExportHtml_MermaidResolverMissFallsBackToCodeBlock()
    {
        var originalResolver = ExportService.MermaidSvgResolver;
        try
        {
            ExportService.MermaidSvgResolver = _ => null;
            var output = Path.Combine(_root, "fallback.html");
            await ExportService.ExportHtmlAsync("```mermaid\nflowchart LR\n A --> B\n```\n", output);

            var html = await File.ReadAllTextAsync(output);
            Assert.DoesNotContain("<div class=\"vex-mermaid\">", html, StringComparison.Ordinal);
            Assert.Contains("language-mermaid", html, StringComparison.Ordinal);
        }
        finally
        {
            ExportService.MermaidSvgResolver = originalResolver;
        }
    }
}
