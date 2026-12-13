using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using global::Avalonia.Media;
using global::Avalonia.Media.TextFormatting;
using global::Avalonia.Utilities;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

internal class MarkdownSelectableTextBlock : global::Avalonia.Controls.SelectableTextBlock
{
    
    protected override Type StyleKeyOverride => typeof(global::Avalonia.Controls.SelectableTextBlock);

    protected override TextLayout CreateTextLayout(string? text)
    {
        var selectionStart = SelectionStart;
        var selectionEnd = SelectionEnd;
        var start = Math.Min(selectionStart, selectionEnd);
        var length = Math.Max(selectionStart, selectionEnd) - start;
        var textRuns = _textRuns;

        var maxRunFontSize = textRuns is null
            ? FontSize
            : textRuns.Select(run => run.Properties?.FontRenderingEmSize ?? FontSize).DefaultIfEmpty(FontSize).Max();
        var mixedSizes = maxRunFontSize > FontSize + .01;

        
        
        var lineSpacing = GetValue(LineSpacingProperty);
        if (textRuns is null
            || Math.Abs(lineSpacing) > 0.0001
            || (length <= 0 && maxRunFontSize <= FontSize + 0.01))
        {
            return base.CreateTextLayout(text);
        }

        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var defaultProperties = new GenericTextRunProperties(
            typeface,
            mixedSizes ? MarkdownLineMetrics.StrutFontSize(typeface, FontSize, LineHeight) : FontSize,
            TextDecorations,
            Foreground,
            fontFeatures: FontFeatures);
        var paragraphProperties = new GenericTextParagraphProperties(
            FlowDirection, TextAlignment, true, false,
            defaultProperties, TextWrapping, mixedSizes ? double.NaN : LineHeight, 0, LetterSpacing);

        var textStyleOverrides = length > 0 && SelectionForegroundBrush is not null
            ? BuildSelectionOverrides(
                textRuns, start, length, SelectionForegroundBrush,
                typeface, FontSize, FontFeatures)
            : null;

        if (length > 0 && textStyleOverrides is null)
        {
            return base.CreateTextLayout(text);
        }

        var textSource = new InlinesTextSource(textRuns, textStyleOverrides);
        var maxSize = GetMaxSizeFromConstraint();

        return new TextLayout(
            textSource,
            paragraphProperties,
            TextTrimming,
            maxSize.Width,
            maxSize.Height,
            MaxLines);
    }

        internal static List<ValueSpan<TextRunProperties>>? BuildSelectionOverrides(
        IReadOnlyList<TextRun> textRuns,
        int start,
        int length,
        IBrush? selectionForegroundBrush,
        Typeface fallbackTypeface,
        double fallbackFontSize,
        FontFeatureCollection? fallbackFontFeatures)
    {
        if (length <= 0 || selectionForegroundBrush is null)
        {
            return null;
        }

        List<ValueSpan<TextRunProperties>>? textStyleOverrides = null;
        var accumulatedLength = 0;
        foreach (var textRun in textRuns)
        {
            var runLength = textRun.Text.Length;
            if (accumulatedLength + runLength <= start || accumulatedLength >= start + length)
            {
                accumulatedLength += runLength;
                continue;
            }

            var overlapStart = Math.Max(start, accumulatedLength);
            var overlapEnd = Math.Min(start + length, accumulatedLength + runLength);
            var overlapLength = overlapEnd - overlapStart;
            var properties = textRun.Properties;

            textStyleOverrides ??= [];
            textStyleOverrides.Add(
                new ValueSpan<TextRunProperties>(
                    overlapStart,
                    overlapLength,
                    new GenericTextRunProperties(
                        properties?.Typeface ?? fallbackTypeface,
                        properties?.FontRenderingEmSize ?? fallbackFontSize,
                        properties?.TextDecorations,
                        selectionForegroundBrush,
                        null,
                        properties?.BaselineAlignment ?? BaselineAlignment.Baseline,
                        properties?.CultureInfo,
                        properties?.FontFeatures ?? fallbackFontFeatures)));

            accumulatedLength += runLength;
        }

        return textStyleOverrides;
    }
}
