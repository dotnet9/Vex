using StreamMark.AwAUI.Selection;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class MarkdownPipelineMenuTests
{
    [Fact]
    public void InstantPipelineSuppressesContextMenu()
    {
        using var pipeline = new DocumentMarkdownPipeline(instant: true);
        Assert.False(pipeline.Services.ContextMenu);
    }

    [Fact]
    public void ReadingPipelineKeepsMenuAndResolvesLocalizedText()
    {
        using var pipeline = new DocumentMarkdownPipeline();
        Assert.True(pipeline.Services.ContextMenu);
        pipeline.MenuTextResolver = command => command switch
        {
            MarkdownMenuCommand.Copy => "复制",
            MarkdownMenuCommand.CopyAsMarkdown => "复制为 Markdown",
            MarkdownMenuCommand.SelectAll => "全选",
            MarkdownMenuCommand.Find => "查找",
            _ => command.ToString()
        };
        Assert.Equal("复制", pipeline.Services.MenuText(MarkdownMenuCommand.Copy));
        Assert.Equal("复制为 Markdown", pipeline.Services.MenuText(MarkdownMenuCommand.CopyAsMarkdown));
        Assert.Equal("全选", pipeline.Services.MenuText(MarkdownMenuCommand.SelectAll));
        Assert.Equal("查找", pipeline.Services.MenuText(MarkdownMenuCommand.Find));
    }

    [Fact]
    public void UnresolvedCommandsFallBackToDefaultText()
    {
        using var pipeline = new DocumentMarkdownPipeline();
        Assert.False(string.IsNullOrWhiteSpace(pipeline.Services.MenuText(MarkdownMenuCommand.Copy)));
    }
}
