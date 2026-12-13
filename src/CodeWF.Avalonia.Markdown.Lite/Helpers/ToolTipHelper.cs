




using System.Text;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace CodeWF.Avalonia.Markdown.Helpers;

internal static class ToolTipHelper
{
        private const double DefaultMaxWidth = 320;

        private const double TipFontSize = 12;

        private const double AsciiWidthInEm = 0.6;

        private const double LineWidthMargin = 40;

        private const double TipWidthMargin = 16;

        private const double TipLineHeight = 17;

        private const double TipHeightMargin = 4;

        private const double TipVerticalMargin = 20;

        internal static void SetTip(Control control, string? text)
    {
        var tip = CreateTextTip(text);
        if (tip is not null)
        {
            ToolTip.SetTip(control, tip);
        }
    }

        internal static object? CreateTextTip(string? text, double maxWidth = DefaultMaxWidth)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var wrapped = WrapText(text, maxWidth);
        
        
        var height = wrapped.Split('\n').Length * TipLineHeight + TipHeightMargin;
        return new ToolTip
        {
            MaxWidth = maxWidth,
            
            Height = height + TipVerticalMargin,
            Content = new TextBlock
            {
                
                Text = wrapped,
                TextWrapping = TextWrapping.Wrap,
                
                Width = MeasureTipWidth(wrapped, maxWidth),
                
                Height = height,
                
                MaxWidth = maxWidth,
                [!TextBlock.ForegroundProperty] = new DynamicResourceExtension("ToolTipForeground")
            }
        };
    }

        private static string WrapText(string text, double maxWidth)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var budget = Math.Max(TipFontSize, maxWidth - LineWidthMargin);
        if (MeasureTextWidth(text) <= budget) return text;

        var builder = new StringBuilder(text.Length + 16);
        var first = true;
        foreach (var line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (!first) builder.Append('\n');
            first = false;
            AppendWrappedLine(builder, line, budget);
        }

        return builder.ToString();
    }

        private static double MeasureTipWidth(string wrappedText, double maxWidth)
    {
        var widest = 0d;
        foreach (var line in wrappedText.Split('\n')) widest = Math.Max(widest, MeasureTextWidth(line));
        return Math.Min(widest + TipWidthMargin, maxWidth);
    }

        private static double MeasureTextWidth(string text)
    {
        var width = 0d;
        foreach (var character in text) width += GetCharWidth(character);
        return width;
    }

        private static void AppendWrappedLine(StringBuilder builder, string line, double budget)
    {
        var lineWidth = 0d;
        var hasContent = false;
        var index = 0;
        while (index < line.Length)
        {
            var end = GetTokenEnd(line, index);
            var tokenWidth = MeasureRangeWidth(line, index, end);

            if (hasContent && lineWidth + tokenWidth > budget)
            {
                builder.Append('\n');
                lineWidth = 0;
                hasContent = false;
            }

            if (!hasContent && tokenWidth > budget)
            {
                
                while (index < end)
                {
                    var width = GetCharWidth(line[index]);
                    if (hasContent && lineWidth + width > budget)
                    {
                        builder.Append('\n');
                        lineWidth = 0;
                        hasContent = false;
                    }

                    builder.Append(line[index]);
                    lineWidth += width;
                    hasContent = true;
                    index++;
                }

                continue;
            }

            builder.Append(line, index, end - index);
            lineWidth += tokenWidth;
            hasContent = true;
            index = end;
        }
    }

        private static int GetTokenEnd(string line, int start)
    {
        var character = line[start];
        if (IsWideChar(character) || !char.IsLetterOrDigit(character)) return start + 1;

        var end = start + 1;
        while (end < line.Length && char.IsLetterOrDigit(line[end]) && !IsWideChar(line[end])) end++;
        return end;
    }

    private static double MeasureRangeWidth(string line, int start, int end)
    {
        var width = 0d;
        for (var index = start; index < end; index++) width += GetCharWidth(line[index]);
        return width;
    }

    private static double GetCharWidth(char character) =>
        char.IsControl(character) ? 0
            : IsWideChar(character) ? TipFontSize
            : character <= '\u007F' ? TipFontSize * AsciiWidthInEm
            : TipFontSize;

        private static bool IsWideChar(char character) =>
        character is >= '\u1100' and <= '\u115F'      
            or >= '\u2E80' and <= '\u303E'            
            or >= '\u3041' and <= '\u33FF'            
            or >= '\u3400' and <= '\u4DBF'            
            or >= '\u4E00' and <= '\u9FFF'            
            or >= '\uA000' and <= '\uA4CF'            
            or >= '\uAC00' and <= '\uD7A3'            
            or >= '\uF900' and <= '\uFAFF'            
            or >= '\uFE30' and <= '\uFE4F'            
            or >= '\uFF00' and <= '\uFF60'            
            or >= '\uFFE0' and <= '\uFFE6';           
}
