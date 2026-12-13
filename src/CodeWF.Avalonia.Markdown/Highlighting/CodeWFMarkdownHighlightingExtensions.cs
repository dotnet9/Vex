using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Highlighting;

public static class CodeWFMarkdownHighlightingExtensions
{
        public static void UseHighlighting(params string[] prewarmLanguages)
    {
        MarkdownViewer.RegisterCodeHighlighter(CodeHighlighter.Render);
        if (prewarmLanguages is { Length: > 0 })
        {
            CodeHighlighter.Prewarm(prewarmLanguages);
        }
    }

        public static MarkdownViewer UseHighlighting(this MarkdownViewer viewer)
    {
        viewer.CodeHighlighter = CodeHighlighter.Render;
        return viewer;
    }
}
