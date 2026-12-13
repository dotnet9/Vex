using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig;
using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class MarkdownStatisticsService : IMarkdownStatisticsService
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    public MarkdownStatistics Count(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return new MarkdownStatistics(0, 0, 1);
        }

        var model = MarkdownParser.Parse(markdown, Pipeline);
        var statistics = MarkdownTextStatisticsCalculator.Calculate(model);
        return new MarkdownStatistics(
            statistics.Words,
            statistics.Characters,
            statistics.Lines,
            statistics.Paragraphs,
            statistics.Headings,
            statistics.ReadingMinutes);
    }
}
