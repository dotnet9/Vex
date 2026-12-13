using System.Text;
using System.Text.RegularExpressions;

using CodeWF.Avalonia.Markdown.Shared.Rendering;

using Markdig;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

public readonly record struct MarkdownTextRun(
    string Text,
    bool Bold = false,
    bool Italic = false,
    bool Strike = false,
    bool Code = false,
    string? LinkUrl = null,
    int SourceStart = 0,
    string? Foreground = null,
    string? Background = null,
    double? FontSize = null,
    string? ImageUrl = null,
    int SourceLength = 0,
    string? MathLatex = null);

public static class MarkdownTextRunParser
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras()
        .UsePreciseSourceLocation()
        .Build();

        public static List<MarkdownTextRun> Parse(string? inlineMarkdown, MarkdownSyntaxOptions? syntaxOptions = null)
    {
        var runs = new List<MarkdownTextRun>();
        var text = inlineMarkdown ?? string.Empty;
        if (text.Length == 0)
        {
            return runs;
        }

        
        
        var prevEnd = 0;
        foreach (var (start, length, latex) in ExtractMathSegments(text))
        {
            ParseRange(runs, text, prevEnd, start, syntaxOptions);
            runs.Add(new MarkdownTextRun(latex)
            {
                SourceStart = start,
                SourceLength = length,
                MathLatex = latex
            });
            prevEnd = start + length;
        }
        ParseRange(runs, text, prevEnd, text.Length, syntaxOptions);
        return runs;
    }

        private static void ParseRange(List<MarkdownTextRun> runs, string text, int prevEnd, int end,
        MarkdownSyntaxOptions? syntaxOptions)
    {
        var slice = text[prevEnd..end];
        if (slice.Length == 0) return;
        var sliceRuns = new List<MarkdownTextRun>();
        var container = Markdig.Markdown.Parse(slice, syntaxOptions?.CreatePipeline() ?? Pipeline);
        var added = false;
        var spanStack = new Stack<MarkdownSpanStyle>();
        foreach (var block in container)
        {
            if (block is Markdig.Syntax.LeafBlock leaf)
            {
                added |= AppendInlines(sliceRuns, leaf.Inline, bold: false, italic: false, strike: false, linkUrl: null, style: null, spanStack);
            }
        }
        if (!added) sliceRuns.Add(new MarkdownTextRun(slice));
        runs.AddRange(sliceRuns.Select(r => r with { SourceStart = r.SourceStart + prevEnd }));
    }

        private static List<(int Start, int Length, string Latex)> ExtractMathSegments(string text)
    {
        var segments = new List<(int, int, string)>();
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] != '$' || index + 1 >= text.Length || text[index + 1] == '$')
            {
                index++;
                continue;
            }
            var close = text.IndexOf('$', index + 1);
            if (close <= index + 1) break;
            var latex = text[(index + 1)..close].Trim();
            if (latex.Length == 0) { index = close + 1; continue; }
            segments.Add((index, close + 1 - index, latex));
            index = close + 1;
        }
        return segments;
    }

        public static List<MarkdownTextRun> Plain(string? text, bool code = false)
    {
        var value = text ?? string.Empty;
        return value.Length == 0 ? [] : [new MarkdownTextRun(value, Code: code)];
    }

        public static string ToPlainText(IEnumerable<MarkdownTextRun> runs)
    {
        var builder = new StringBuilder();
        foreach (var run in runs)
        {
            builder.Append(run.Text);
        }

        return builder.ToString();
    }

        public static int GetSourceOffset(string markdown, int textOffset)
    {
        var remaining = Math.Max(0, textOffset);
        foreach (var run in Parse(markdown))
        {
            if (remaining <= run.Text.Length) return Math.Clamp(run.SourceStart + remaining, 0, markdown.Length);
            remaining -= run.Text.Length;
        }
        return markdown.Length;
    }

        public static int GetTextOffset(string markdown, int sourceOffset)
    {
        var visible = 0;
        foreach (var run in Parse(markdown))
        {
            if (sourceOffset <= run.SourceStart + run.Text.Length)
                return visible + Math.Clamp(sourceOffset - run.SourceStart, 0, run.Text.Length);
            visible += run.Text.Length;
        }
        return visible;
    }

    private static bool AppendInlines(
        List<MarkdownTextRun> runs,
        Markdig.Syntax.Inlines.ContainerInline? container,
        bool bold,
        bool italic,
        bool strike,
        string? linkUrl = null,
        MarkdownSpanStyle? style = null,
        Stack<MarkdownSpanStyle>? spanStack = null)
    {
        if (container is null)
        {
            return false;
        }

        var added = false;
        foreach (var inline in container)
        {
            added |= Append(runs, inline, bold, italic, strike, linkUrl, style, spanStack);
        }

        return added;
    }

    private static readonly Regex SpanOpenPattern = new(
        @"^<span\b[^>]*\bstyle\s*=\s*""([^""]*)""[^>]*>$|^<span\b[^>]*\bstyle\s*=\s*'([^']*)'[^>]*>$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static bool Append(
        List<MarkdownTextRun> runs,
        Markdig.Syntax.Inlines.Inline inline,
        bool bold,
        bool italic,
        bool strike,
        string? linkUrl,
        MarkdownSpanStyle? style,
        Stack<MarkdownSpanStyle>? spanStack)
    {
        
        var effective = spanStack is { Count: > 0 }
            ? (style ?? new MarkdownSpanStyle()).Over(spanStack.Peek())
            : style;
        switch (inline)
        {
            case Markdig.Syntax.Inlines.LiteralInline literal:
                runs.Add(new MarkdownTextRun(literal.Content.ToString(), bold, italic, strike, LinkUrl: linkUrl, SourceStart: literal.Span.Start + (literal.IsFirstCharacterEscaped ? 1 : 0),
                    Foreground: effective?.Foreground, Background: effective?.Background, FontSize: effective?.FontSize));
                return true;

            case Markdig.Syntax.Inlines.CodeInline code:
                var padding = code.Span.Length - code.DelimiterCount * 2 == code.Content.Length + 2 ? 1 : 0;
                runs.Add(new MarkdownTextRun(code.Content, bold, italic, strike, Code: true, LinkUrl: linkUrl, SourceStart: code.Span.Start + code.DelimiterCount + padding,
                    Foreground: effective?.Foreground, Background: effective?.Background, FontSize: effective?.FontSize));
                return true;

            case Markdig.Syntax.Inlines.HtmlEntityInline entity:
                runs.Add(new MarkdownTextRun(entity.Transcoded.ToString(), bold, italic, strike, LinkUrl: linkUrl, SourceStart: entity.Span.Start,
                    Foreground: effective?.Foreground, Background: effective?.Background, FontSize: effective?.FontSize));
                return true;

            case Markdig.Syntax.Inlines.HtmlInline html:
                
                if (spanStack is null)
                {
                    return false;
                }
                var tag = html.Tag ?? string.Empty;
                if (tag.Equals("</span>", StringComparison.OrdinalIgnoreCase) || tag.Equals("</span >", StringComparison.OrdinalIgnoreCase))
                {
                    if (spanStack.Count > 0) spanStack.Pop();
                    return true;
                }
                var open = SpanOpenPattern.Match(tag);
                if (open.Success)
                {
                    
                    var outer = spanStack.Count > 0 ? spanStack.Peek() : style ?? new MarkdownSpanStyle();
                    var parsed = MarkdownSpanStyle.FromDeclarations(open.Groups[1].Success ? open.Groups[1].Value : open.Groups[2].Value);
                    spanStack.Push(parsed is null ? outer : outer.Over(parsed));
                    return true;
                }
                if (tag.Equals("<br>", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(tag, @"^<br\s*/?>$", RegexOptions.IgnoreCase))
                {
                    runs.Add(new MarkdownTextRun("\n", SourceStart: html.Span.Start, Foreground: style?.Foreground, Background: style?.Background, FontSize: style?.FontSize));
                    return true;
                }
                return false;

            case Markdig.Syntax.Inlines.EmphasisInline emphasis:
                var isStrike = emphasis.DelimiterChar == '~';
                var isBold = !isStrike && emphasis.DelimiterCount >= 2;
                var isItalic = !isStrike && !isBold;
                return AppendInlines(
                    runs,
                    emphasis,
                    bold || isBold,
                    italic || isItalic,
                    strike || isStrike,
                    linkUrl,
                    style,
                    spanStack);

            case Markdig.Syntax.Inlines.LinkInline link when link.IsImage:
                
                runs.Add(new MarkdownTextRun(CollectText(link), LinkUrl: link.Url,
                    ImageUrl: link.Url, SourceStart: link.Span.Start, SourceLength: link.Span.Length));
                return true;

            case Markdig.Syntax.Inlines.LinkInline link:
                return AppendInlines(runs, link, bold, italic, strike, link.Url, style, spanStack);

            case Markdig.Syntax.Inlines.LineBreakInline lineBreak:
                
                runs.Add(new MarkdownTextRun("\n", SourceStart: lineBreak.Span.Start));
                return true;

            case Markdig.Syntax.Inlines.ContainerInline nested:
                return AppendInlines(runs, nested, bold, italic, strike, linkUrl, style, spanStack);

            default:
                return false;
        }
    }

    private static string CollectText(Markdig.Syntax.Inlines.ContainerInline container)
    {
        var builder = new StringBuilder();
        foreach (var child in container)
        {
            switch (child)
            {
                case Markdig.Syntax.Inlines.LiteralInline literal:
                    builder.Append(literal.Content.ToString());
                    break;
                case Markdig.Syntax.Inlines.CodeInline code:
                    builder.Append(code.Content);
                    break;
                case Markdig.Syntax.Inlines.ContainerInline nested:
                    builder.Append(CollectText(nested));
                    break;
            }
        }

        return builder.ToString();
    }
}
