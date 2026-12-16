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
        try { Directory.Delete(_root, recursive: true); } catch { }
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
}
