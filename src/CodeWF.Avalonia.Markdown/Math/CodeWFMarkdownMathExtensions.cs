using global::Avalonia.Controls;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;

using CSharpMath.Atom;

namespace CodeWF.Avalonia.Markdown.MathRendering;

public static class CodeWFMarkdownMathExtensions
{
    public static void UseMath() =>
        MarkdownViewer.RegisterMathViewFactory(static (context, latex, fontSize, lineStyle) =>
        {
            try
            {
                var view = new MarkdownMathView
                {
                    LaTeX = MathLatexNormalizer.NormalizeLatex(latex),
                    FontSize = (float)fontSize,
                    LineStyle = lineStyle switch
                    {
                        MarkdownMathLineStyle.Display => LineStyle.Display,
                        MarkdownMathLineStyle.Script => LineStyle.Script,
                        MarkdownMathLineStyle.ScriptScript => LineStyle.ScriptScript,
                        _ => LineStyle.Text
                    },
                    DisplayErrorInline = false
                };
                context.BindTheme(view, MarkdownMathView.ForegroundProperty, MarkdownViewer.TextBrushProperty);
                return view;
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[CodeWFMarkdownMathExtensions] {ex}", ex);
                return null;
            }
        });
}
