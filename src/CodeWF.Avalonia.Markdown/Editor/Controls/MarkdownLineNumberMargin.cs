using System.Globalization;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public sealed class MarkdownLineNumberMargin : AbstractMargin
{
    private static readonly Typeface NormalTypeface =
        new(new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"), FontStyle.Normal, FontWeight.Normal);

    private static readonly Typeface CurrentTypeface =
        new(new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"), FontStyle.Normal, FontWeight.SemiBold);

    private int _currentLine = -1;

        public double FontSize { get; set; } = 12;

        public double RightPadding { get; set; } = 14;

        public IBrush? LineNumbersBrush { get; set; }

        public IBrush? CurrentLineBrush { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        var digits = Document is { LineCount: > 0 } document
            ? (int)Math.Floor(Math.Log10(document.LineCount)) + 1
            : 1;
        var sample = new FormattedText(
            new string('9', digits), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            NormalTypeface, FontSize, LineNumbersBrush ?? Brushes.Gray);
        return new Size(sample.Width + RightPadding, sample.Height);
    }

    public override void Render(DrawingContext context)
    {
        var textView = TextView;
        if (textView is null || !textView.VisualLinesValid)
        {
            return;
        }

        foreach (var visualLine in textView.VisualLines)
        {
            var lineNumber = visualLine.FirstDocumentLine.LineNumber;
            var isCurrent = lineNumber == _currentLine;
            var formatted = new FormattedText(
                lineNumber.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                isCurrent ? CurrentTypeface : NormalTypeface, FontSize,
                isCurrent ? CurrentLineBrush ?? LineNumbersBrush ?? Brushes.Gray
                          : LineNumbersBrush ?? Brushes.Gray);
            context.DrawText(formatted, GetTextOrigin(visualLine, formatted));
        }
    }

    internal Point GetTextOrigin(VisualLine visualLine, FormattedText formatted)
    {
        var firstLine = visualLine.TextLines[0];
        
        var baseline = visualLine.GetTextLineVisualYPosition(firstLine, VisualYPosition.Baseline);
        return new Point(
            Bounds.Width - RightPadding - formatted.Width,
            baseline - TextView.VerticalOffset - formatted.Baseline);
    }

    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (TextArea is not null)
        {
            TextArea.Caret.PositionChanged -= OnCaretPositionChanged;
        }

        base.OnTextViewChanged(oldTextView, newTextView);

        if (TextArea is not null)
        {
            TextArea.Caret.PositionChanged += OnCaretPositionChanged;
            _currentLine = TextArea.Caret.Line;
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnDocumentChanged(TextDocument oldDocument, TextDocument newDocument)
    {
        base.OnDocumentChanged(oldDocument, newDocument);
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnTextViewVisualLinesChanged()
    {
        base.OnTextViewVisualLinesChanged();
        InvalidateVisual();
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        var line = TextArea?.Caret.Line ?? -1;
        if (line == _currentLine)
        {
            return;
        }

        _currentLine = line;
        InvalidateVisual();
    }
}
