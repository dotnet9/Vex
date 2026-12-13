using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.Media.TextFormatting;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

internal sealed class MarkdownRichTextView : TextBlock
{
    private IReadOnlyList<MarkdownTextRun> _runs = [];
    private MarkdownBlockViewOptions _options = new();
    private double _fontSize = 15;

    public MarkdownRichTextView()
    {
        TextWrapping = TextWrapping.Wrap;
        VerticalAlignment = VerticalAlignment.Top;
    }

        public void BindPalette(MarkdownBlockViewOptions options) => _options = options;

    public double RunFontSize
    {
        get => _fontSize;
        set
        {
            _fontSize = value;
            FontSize = value;
            ApplyRuns();
        }
    }

        public void SetRuns(IReadOnlyList<MarkdownTextRun> runs)
    {
        _runs = runs;
        ApplyRuns();
    }

        public int GetTextOffset(Point point)
    {
        var plain = MarkdownTextRunParser.ToPlainText(_runs);
        if (plain.Length == 0 || TextLayout is not { } layout)
        {
            return 0;
        }

        return Math.Clamp(layout.HitTestPoint(point).TextPosition, 0, plain.Length);
    }

    private void ApplyRuns()
    {
        var inlines = new InlineCollection();
        foreach (var run in _runs)
        {
            if (run.Text.Length == 0)
            {
                continue;
            }

            var textRun = new Run(run.Text)
            {
                FontSize = run.FontSize ?? _fontSize,
            };

            
            var spanBackgroundColor = MarkdownSpanStyle.TryGetColor(run.Background);
            if (run.Code)
            {
                textRun.Foreground = _options.CodeBrush;
            }
            else if (MarkdownSpanStyle.EnsureReadable(
                         MarkdownSpanStyle.TryGetColor(run.Foreground),
                         spanBackgroundColor,
                         (_options.TextBrush as SolidColorBrush)?.Color ?? Colors.Black) is { } spanForeground)
            {
                textRun.Foreground = new SolidColorBrush(spanForeground);
            }
            else
            {
                textRun.Foreground = run.LinkUrl is null ? _options.TextBrush : _options.LinkBrush;
            }

            if (spanBackgroundColor is { } backgroundColor)
            {
                textRun.Background = new SolidColorBrush(backgroundColor);
            }

            if (run.Bold)
            {
                textRun.FontWeight = FontWeight.SemiBold;
            }

            if (run.Italic)
            {
                textRun.FontStyle = FontStyle.Italic;
            }

            if (run.LinkUrl is { Length: > 0 })
            {
                textRun.TextDecorations = CreateDecoration(TextDecorationLocation.Underline);
            }
            else if (run.Strike)
            {
                textRun.TextDecorations = CreateDecoration(TextDecorationLocation.Strikethrough);
            }

            if (run.Code)
            {
                textRun.FontFamily = _options.CodeFontFamily;
                textRun.Background = _options.CodeBackgroundBrush;
            }

            inlines.Add(textRun);
        }

        Inlines = inlines;
    }

    private static TextDecorationCollection CreateDecoration(TextDecorationLocation location)
    {
        var collection = new TextDecorationCollection();
        collection.Add(new TextDecoration { Location = location });
        return collection;
    }
}
