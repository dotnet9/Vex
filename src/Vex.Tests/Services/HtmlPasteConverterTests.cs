using Vex.Core.Paste;
using Xunit;

namespace Vex.Tests.Services;

public sealed class HtmlPasteConverterTests
{
    private readonly HtmlPasteConverter _converter = new();

    [Fact]
    public void Convert_EmptyHtml_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, _converter.Convert(string.Empty));
        Assert.Equal(string.Empty, _converter.Convert("   "));
    }

    [Fact]
    public void Convert_StripsClipboardFragmentComments()
    {
        var markdown = _converter.Convert("<!--StartFragment--><p>正文</p><!--EndFragment-->");
        Assert.Contains("正文", markdown);
        Assert.DoesNotContain("StartFragment", markdown, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Convert_BoldAndItalic()
    {
        var markdown = _converter.Convert("<p><strong>加粗</strong><em>斜体</em></p>");
        Assert.Contains("**加粗**", markdown);
        Assert.Contains("*斜体*", markdown);
    }

    [Fact]
    public void Convert_LinkKeepsTarget()
    {
        var markdown = _converter.Convert("<a href=\"https://example.com\">示例</a>");
        Assert.Contains("[示例](https://example.com)", markdown);
    }

    [Fact]
    public void Convert_HeadingGetsLevel()
    {
        var markdown = _converter.Convert("<h2>章节</h2>");
        Assert.Contains("## 章节", markdown);
    }

    [Fact]
    public void Convert_ListGetsDash()
    {
        var markdown = _converter.Convert("<ul><li>甲</li><li>乙</li></ul>");
        Assert.Contains("- 甲", markdown);
        Assert.Contains("- 乙", markdown);
    }

    [Fact]
    public void Analyze_DataUriImagesReportedAsLost()
    {
        var result = _converter.Analyze("<p>正文</p><img src=\"data:image/png;base64,AAAA\" /><img src=\"data:image/png;base64,BBBB\" />");
        Assert.Equal(2, result.LostImages);
        Assert.True(result.HasLoss);
    }

    [Fact]
    public void Analyze_InlineColorStylesReportedAsLost()
    {
        var result = _converter.Analyze("<p style=\"color:red;\">红字</p>");
        Assert.True(result.LostColors >= 1);
        Assert.Contains("红字", result.Markdown);
    }

    [Fact]
    public void Analyze_CleanHtmlHasNoLoss()
    {
        var result = _converter.Analyze("<h1>标题</h1><p>正文 <strong>加粗</strong></p>");
        Assert.False(result.HasLoss);
        Assert.Equal(0, result.LostImages);
        Assert.Equal(0, result.LostColors);
    }
}
