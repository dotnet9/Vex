using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Rendering;

public interface IMarkdownInteractiveVisual
{
}

public delegate Control? MarkdownImageControlFactory(
    IMarkdownRenderContext context,
    string source,
    string altText);
