using System.Text.RegularExpressions;
using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Input;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown.Rendering;

internal sealed class SpecialBlockRenderer : IMarkdownBlockRenderer
{
    public Control? TryRender(Block block, string? sourceMarkdown, IMarkdownRenderContext context)
    {
        if (block is ParagraphBlock paragraph && TryCreateImageBlock(paragraph, sourceMarkdown, context) is { } imageBlock)
        {
            return imageBlock;
        }

        if (MarkdownSpecialBlocks.IsTocBlock(block))
        {
            return CreateToc(context);
        }

        var text = MarkdownSpecialBlocks.GetSpecialBlockText(block, sourceMarkdown);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (string.Equals(text, "[TOC]", StringComparison.OrdinalIgnoreCase))
        {
            return CreateToc(context);
        }

        if (TryCreateSlideBlock(text, context) is { } slideBlock)
        {
            return slideBlock;
        }

        return null;
    }

    private static Control? TryCreateImageBlock(ParagraphBlock paragraph, string? sourceMarkdown, IMarkdownRenderContext context)
    {
        var first = paragraph.Inline?.FirstChild;
        if (first is not LinkInline { IsImage: true } image || HasNonEmptySibling(first.NextSibling))
        {
            return null;
        }

        var altText = MarkdownPlainTextExtractor.ExtractPlainText(image);
        if (context.CreateImageControl(image.Url ?? string.Empty, altText) is not { } imageControl)
        {
            return CreateImageFallback(altText, context);
        }

        imageControl.HorizontalAlignment = HorizontalAlignment.Left;
        
        MarkdownImageEdit.SetSourceSpan(imageControl, ResolveImageSyntaxSpan(paragraph, sourceMarkdown, context.CurrentBlockOrigin));
        return imageControl;
    }

        private static MarkdownImageEditSpan? ResolveImageSyntaxSpan(ParagraphBlock paragraph, string? sourceMarkdown, int origin)
    {
        if (sourceMarkdown is null
            || paragraph.Span.Start < 0
            || paragraph.Span.Start + origin >= sourceMarkdown.Length)
        {
            return null;
        }

        var sliceStart = Math.Min(paragraph.Span.Start + origin, sourceMarkdown.Length);
        
        var sliceEnd = Math.Min(paragraph.Span.End + 1 + origin, sourceMarkdown.Length);
        if (sliceEnd <= sliceStart)
        {
            return null;
        }

        var slice = sourceMarkdown[sliceStart..sliceEnd];
        var inline = ImageSyntax.Match(slice);
        if (inline.Success)
        {
            return new MarkdownImageEditSpan(sliceStart + inline.Index, inline.Length);
        }

        var reference = RefImageSyntax.Match(slice);
        return reference.Success
            ? new MarkdownImageEditSpan(sliceStart + reference.Index, reference.Length)
            : null;
    }

    private static readonly Regex ImageSyntax = new(@"!\[[^\]]*\]\([^)]*\)", RegexOptions.Compiled);
    private static readonly Regex RefImageSyntax = new(@"!\[[^\]]*\]\[[^\]]*\]", RegexOptions.Compiled);

        private static Control CreateImageFallback(string altText, IMarkdownRenderContext context)
    {
        var text = string.IsNullOrWhiteSpace(altText) ? "[image]" : $"[image] {altText}";
        return context.CreateFallbackText(text, MarkdownStyleKeys.Image);
    }

    private static bool HasNonEmptySibling(Markdig.Syntax.Inlines.Inline? inline)
    {
        while (inline is not null)
        {
            if (inline is LiteralInline literal && string.IsNullOrWhiteSpace(literal.Content.ToString()))
            {
                inline = inline.NextSibling;
                continue;
            }

            return true;
        }

        return false;
    }

    private static Control CreateToc(IMarkdownRenderContext context)
    {

        
        var panel = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
        context.AddMarkdownClass(panel, MarkdownStyleKeys.List);

        var document = Markdig.Markdown.Parse(context.MarkdownText ?? string.Empty, MarkdownViewer.Pipeline);
        
        var numbered = MarkdownOutlineNumbering.WithNumbers(
            document.OfType<HeadingBlock>().Where(h => h.Level is >= 1 and <= 3)
                .Select(h => new MarkdownOutlineItem(h.Level, string.Empty, h.Line, h.Span.Start))
                .ToArray());
        var headings = document.OfType<HeadingBlock>().Where(h => h.Level is >= 1 and <= 3).ToArray();
        for (var index = 0; index < headings.Length; index++)
        {
            var heading = headings[index];
            var numberPrefix = numbered[index].Number is { Length: > 0 } n && context.ShowTocNumbers ? n + ' ' : string.Empty;
            var item = context.CreateSelectableText(MarkdownStyleKeys.ListMarker);
            item.Text = numberPrefix + MarkdownPlainTextExtractor.ExtractPlainText(heading.Inline);
            item.TextWrapping = TextWrapping.Wrap;
            item.Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand);
            
            item.Margin = new Thickness(Math.Min(heading.Level - 1, 4) * 28, 0, 0, 0);
            
            
            
            
            if (context.TocForegroundBrush is { } tocForeground)
            {
                item.SetValue(SelectableTextBlock.ForegroundProperty, tocForeground);
            }
            else
            {
                context.BindTheme(item, SelectableTextBlock.ForegroundProperty, MarkdownViewer.AccentBrushProperty);
            }
            context.BindTheme(item, SelectableTextBlock.FontFamilyProperty, MarkdownViewer.ContentFontFamilyProperty);
            context.BindTheme(item, SelectableTextBlock.FontSizeProperty, MarkdownViewer.ParagraphFontSizeProperty);
            var line = heading.Line;
            item.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == global::Avalonia.Input.MouseButton.Left)
                {
                    context.RaiseTocEntryClicked(line);
                    e.Handled = true;
                }
            };
            panel.Children.Add(item);
        }

        return panel;
    }

    internal static Control? TryCreateSlideBlock(string text, IMarkdownRenderContext context)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("<", StringComparison.Ordinal) || !trimmed.EndsWith(">", StringComparison.Ordinal))
        {
            return null;
        }

        var content = trimmed[1..^1];
        var matches = Regex.Matches(content, @"!\[(?<alt>[^\]]*)\]\((?<url>[^)]+)\)");
        if (matches.Count < 2)
        {
            return null;
        }

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 24,
            Margin = new Thickness(0, 4, 0, 8)
        };

        foreach (Match match in matches)
        {
            if (context.CreateImageControl(match.Groups["url"].Value, match.Groups["alt"].Value)
                is not { } imageControl)
            {
                return CreateImageFallback(
                    string.Join(" / ", matches.Select(m => m.Groups["alt"].Value)),
                    context);
            }

            imageControl.Width = 320;
            imageControl.Height = 220;
            imageControl.MaxWidth = 360;
            imageControl.MaxHeight = 260;
            panel.Children.Add(imageControl);
        }

        var scrollViewer = new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 8, 0, 12)
        };
        scrollViewer.PointerWheelChanged += OnSlidePointerWheelChanged;
        return scrollViewer;
    }

    private static void OnSlidePointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (sender is not ScrollViewer scrollViewer || Math.Abs(e.Delta.Y) <= 0)
        {
            return;
        }

        var maxX = Math.Max(0, scrollViewer.Extent.Width - scrollViewer.Viewport.Width);
        if (maxX <= 0)
        {
            return;
        }

        var x = Math.Clamp(scrollViewer.Offset.X - e.Delta.Y * 80, 0, maxX);
        scrollViewer.Offset = new Vector(x, scrollViewer.Offset.Y);
        e.Handled = true;
    }
}
