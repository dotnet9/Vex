using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Layout;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig.Syntax;
using CodeWF.Avalonia.Markdown.Themes;

namespace CodeWF.Avalonia.Markdown.Rendering;

internal sealed class ParagraphRenderer : IMarkdownBlockRenderer
{
    public Control? TryRender(Block block, string? sourceMarkdown, IMarkdownRenderContext context)
    {
        return block is ParagraphBlock paragraph ? CreateParagraph(paragraph, false, null, context) : null;
    }

    public static Control CreateParagraph(
        ParagraphBlock paragraph,
        bool stripTaskPrefix,
        Thickness? marginOverride,
        IMarkdownRenderContext context)
    {
        
        
        
        
        if (paragraph.Inline is not null
            && TryBuildImageRowLayout(paragraph.Inline, stripTaskPrefix, context, marginOverride, out var imageRowLayout))
        {
            return imageRowLayout;
        }

        
        
        var softBreakAsNewline = context is MarkdownViewer { SyntaxOptions.SoftBreaks: not false };
        var segmentPath = MarkdownSegmentContentBuilder.TryBuild(paragraph.Inline, softBreakAsNewline,
            out var segmentContent, out var linkSpans);
        if (!segmentPath)
        {
            var textBlock = context.CreateSelectableText(MarkdownStyleKeys.Paragraph);
            context.BindTheme(textBlock, SelectableTextBlock.ForegroundProperty, MarkdownViewer.TextBrushProperty);
            context.BindTheme(textBlock, SelectableTextBlock.FontFamilyProperty, MarkdownViewer.ContentFontFamilyProperty);
            if (context is MarkdownViewer viewer && ArticleTypographyResolver.Find(viewer.TypographyTheme) is { } article)
            {
                if (article.Font != "system") textBlock.FontFamily = ArticleTypography.ResolveFont(article.Font);
                textBlock.TextAlignment = Enum.Parse<global::Avalonia.Media.TextAlignment>(article.ParagraphAlignment);
            }
            context.BindTheme(textBlock, SelectableTextBlock.FontSizeProperty, MarkdownViewer.ParagraphFontSizeProperty);
            context.BindTheme(textBlock, SelectableTextBlock.LineHeightProperty, MarkdownViewer.ParagraphLineHeightProperty);
            if (marginOverride is { } margin)
            {
                textBlock.Margin = margin;
            }
            else
            {
                context.BindTheme(textBlock, Layoutable.MarginProperty, MarkdownViewer.ParagraphMarginProperty);
            }

            foreach (var inline in context.ConvertInlines(paragraph.Inline, stripTaskPrefix))
            {
                textBlock.Inlines?.Add(inline);
            }

            context.AttachLinkInteraction(textBlock, paragraph.Inline, stripTaskPrefix);
            return textBlock;
        }

        var segment = context.CreateTextSegment(MarkdownStyleKeys.Paragraph);
        context.BindTheme(segment, MarkdownTextSegmentView.ForegroundProperty, MarkdownViewer.TextBrushProperty);
        context.BindTheme(segment, MarkdownTextSegmentView.FontFamilyProperty, MarkdownViewer.ContentFontFamilyProperty);
        if (context is MarkdownViewer segmentViewer && ArticleTypographyResolver.Find(segmentViewer.TypographyTheme) is { } segmentArticle)
        {
            if (segmentArticle.Font != "system") segment.FontFamily = ArticleTypography.ResolveFont(segmentArticle.Font);
            segment.TextAlignment = Enum.Parse<global::Avalonia.Media.TextAlignment>(segmentArticle.ParagraphAlignment);
        }
        context.BindTheme(segment, MarkdownTextSegmentView.FontSizeProperty, MarkdownViewer.ParagraphFontSizeProperty);
        context.BindTheme(segment, MarkdownTextSegmentView.LineHeightProperty, MarkdownViewer.ParagraphLineHeightProperty);
        if (marginOverride is { } segmentMargin)
        {
            segment.Margin = segmentMargin;
        }
        else
        {
            context.BindTheme(segment, Layoutable.MarginProperty, MarkdownViewer.ParagraphMarginProperty);
        }
        segment.Content = segmentContent;
        MarkdownLinkInteraction.AttachLinkInteraction(segment, linkSpans, context);
        return segment;
    }

        private static bool TryBuildImageRowLayout(
        global::Markdig.Syntax.Inlines.ContainerInline inlines,
        bool stripTaskPrefix,
        IMarkdownRenderContext context,
        Thickness? marginOverride,
        out Control layout)
    {
        layout = null!;
        var rows = new List<List<global::Markdig.Syntax.Inlines.Inline>>();
        var current = new List<global::Markdig.Syntax.Inlines.Inline>();
        foreach (var inline in inlines)
        {
            if (inline is global::Markdig.Syntax.Inlines.LineBreakInline)
            {
                rows.Add(current);
                current = new List<global::Markdig.Syntax.Inlines.Inline>();
                continue;
            }
            current.Add(inline);
        }
        rows.Add(current);

        
        if (rows.Count <= 1) return false;
        if (!rows.Any(row => row.Count > 0 && row.All(IsBlankOrImageInline))) return false;

        var panel = new StackPanel();
        var isFirstVisualRow = true;
        foreach (var row in rows)
        {
            if (row.Count == 0) continue;
            if (row.All(IsBlankOrImageInline))
            {
                foreach (var image in row.OfType<global::Markdig.Syntax.Inlines.LinkInline>().Where(link => link.IsImage))
                {
                    var altText = MarkdownPlainTextExtractor.ExtractPlainText(image);
                    if (context.CreateImageControl(image.Url ?? string.Empty, altText) is not { } imageControl) continue;
                    imageControl.Margin = isFirstVisualRow && marginOverride is { } firstMargin ? firstMargin : new Thickness(0, 6, 0, 10);
                    isFirstVisualRow = false;
                    panel.Children.Add(imageControl);
                }
                continue;
            }

            
            var textRow = new global::Markdig.Syntax.Inlines.ContainerInline();
            foreach (var inline in row)
            {
                inline.Remove();
                textRow.AppendChild(inline);
            }
            var textBlock = context.CreateSelectableText(MarkdownStyleKeys.Paragraph);
            context.BindTheme(textBlock, SelectableTextBlock.ForegroundProperty, MarkdownViewer.TextBrushProperty);
            context.BindTheme(textBlock, SelectableTextBlock.FontFamilyProperty, MarkdownViewer.ContentFontFamilyProperty);
            context.BindTheme(textBlock, SelectableTextBlock.FontSizeProperty, MarkdownViewer.ParagraphFontSizeProperty);
            context.BindTheme(textBlock, SelectableTextBlock.LineHeightProperty, MarkdownViewer.ParagraphLineHeightProperty);
            textBlock.Margin = isFirstVisualRow && marginOverride is { } rowMargin ? rowMargin : new Thickness(0);
            isFirstVisualRow = false;
            foreach (var converted in context.ConvertInlines(textRow, stripTaskPrefix))
            {
                textBlock.Inlines?.Add(converted);
            }
            context.AttachLinkInteraction(textBlock, textRow, stripTaskPrefix);
            panel.Children.Add(textBlock);
        }

        if (panel.Children.Count == 0) return false;
        layout = panel;
        return true;
    }

        private static bool IsBlankOrImageInline(global::Markdig.Syntax.Inlines.Inline inline)
    {
        switch (inline)
        {
            case global::Markdig.Syntax.Inlines.LinkInline link when link.IsImage:
                return true;
            case global::Markdig.Syntax.Inlines.LiteralInline literal:
                return string.IsNullOrWhiteSpace(literal.Content.Text);
            case global::Markdig.Syntax.Inlines.HtmlInline html:
                return string.IsNullOrWhiteSpace(html.Tag);
            default:
                return false;
        }
    }
}
