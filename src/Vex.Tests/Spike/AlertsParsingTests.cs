using System.Linq;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;
using Xunit;

namespace Vex.Tests.Spike;

[Collection("VexSequential")]
public sealed class AlertsParsingTests
{
    [Fact]
    public void Parser_RecognizesGitHubNoteAlert()
    {
        var markdown = "> [!NOTE]\n> 提示内容。\n";
        var blocks = MarkdownParser.Parse(markdown);
        var alert = blocks.OfType<AlertBlock>().SingleOrDefault();
        Assert.NotNull(alert);
        Assert.Contains("提示内容。", alert!.Children.SelectMany(c => c switch
        {
            ParagraphBlock p => new[] { p.Content.Text },
            _ => Array.Empty<string>(),
        }));
    }

    [Theory]
    [InlineData("NOTE")]
    [InlineData("TIP")]
    [InlineData("IMPORTANT")]
    [InlineData("WARNING")]
    [InlineData("CAUTION")]
    public void Parser_RecognizesAllFiveAlertKinds(string kind)
    {
        var markdown = "> [!" + kind + "]\n> 正文。\n";
        var blocks = MarkdownParser.Parse(markdown);
        var alert = blocks.OfType<AlertBlock>().SingleOrDefault();
        Assert.NotNull(alert);
        Assert.Equal(kind, alert!.Kind);
    }

    [Fact]
    public void Parser_LegacyInfoAlertMapsToNote()
    {
        var markdown = "> [!INFO]\n> 旧版备注写法。\n";
        using var pipeline = new Vex.Modules.Workspace.Services.DocumentMarkdownPipeline();
        var blocks = MarkdownParser.Parse(markdown, pipeline.Services.Profile);
        var alert = blocks.OfType<AlertBlock>().SingleOrDefault();
        Assert.NotNull(alert);
        Assert.Equal("NOTE", alert!.Kind);
        Assert.Contains("旧版备注写法。", alert!.Children.SelectMany(c => c switch
        {
            ParagraphBlock p => new[] { p.Content.Text },
            _ => Array.Empty<string>(),
        }));
    }

    [Fact]
    public void Parser_TaskListCheckboxDetected()
    {
        var markdown = "- [x] 已完成项\n- [ ] 待办项\n";
        var blocks = MarkdownParser.Parse(markdown);
        var list = blocks.OfType<ListBlock>().SingleOrDefault();
        Assert.NotNull(list);
        Assert.Equal(2, list!.Items.Length);
        Assert.True(list.Items.Any(item => item.Task == true));
        Assert.True(list.Items.Any(item => item.Task == false));
    }
}
