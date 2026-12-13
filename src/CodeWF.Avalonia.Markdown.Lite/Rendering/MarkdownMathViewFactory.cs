using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Rendering;

public enum MarkdownMathLineStyle
{
    Display,
    Text,
    Script,
    ScriptScript
}

public delegate Control? MarkdownMathViewFactory(
    IMarkdownRenderContext context,
    string latex,
    double fontSize,
    MarkdownMathLineStyle lineStyle);
