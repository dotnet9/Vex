using global::Avalonia.Controls;
using Markdig.Syntax;

namespace CodeWF.Avalonia.Markdown.Rendering;

public interface IMarkdownBlockRenderer
{
    Control? TryRender(Block block, string? sourceMarkdown, IMarkdownRenderContext context);
}

public sealed class MarkdownBlockRendererPipeline
{
    private readonly List<IMarkdownBlockRenderer> _renderers = [];

    public void Register(IMarkdownBlockRenderer renderer)
    {
        _renderers.Add(renderer);
    }

    public Control? Render(Block block, string? sourceMarkdown, IMarkdownRenderContext context)
    {
        foreach (var renderer in _renderers)
        {
            if (renderer.TryRender(block, sourceMarkdown, context) is { } control)
            {
                return control;
            }
        }

        return null;
    }
}
