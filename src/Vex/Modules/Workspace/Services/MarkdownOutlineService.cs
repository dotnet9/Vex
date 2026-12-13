using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed partial class MarkdownOutlineService : IMarkdownOutlineService
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    public IReadOnlyList<MarkdownOutlineItem> BuildOutline(string markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }

        return MarkdownOutlineExtractor.ExtractFromText(markdown, Pipeline);
    }
}
