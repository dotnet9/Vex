using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Layout;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig.Syntax;
using CodeWF.Avalonia.Markdown.Themes;

namespace CodeWF.Avalonia.Markdown.Rendering;

/// <summary>
/// 段落渲染器：默认排版属性 + 内联内容 + 链接交互；
/// 同时作为嵌套内容路径（列表/表格/脚注）的段落构造入口。
/// </summary>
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
        // 图自成行 → 块级渲染（Typora 语义）：软换行分隔的行若整行只有图片（允许空白），
        // 该行按独立块图展示并贴满列宽——文章里「![封面](x.svg) 紧跟文字」这类无空行封面
        // 此前被当段内行内混排（文字绕排到图侧、行框裁切），观感与普通图片块不一致
        // （2026-12-02 真机反馈）。行内含任何文字的图（真行内混排）保持既有路径。
        if (paragraph.Inline is not null
            && TryBuildImageRowLayout(paragraph.Inline, stripTaskPrefix, context, marginOverride, out var imageRowLayout))
        {
            return imageRowLayout;
        }

        // 自绘文本段路径：支持的纯文本+强调+行内码+链接段落走轻量段控件；
        // 含内联图片/公式/脚注/上下标/非 br 内联 HTML 的段落回退既有 SelectableTextBlock 路径。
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

    /// <summary>
    /// 图自成行布局：以换行（软/硬）为界把段落切行，整行只有图片（允许夹空白文本）的行
    /// 改按独立块图渲染并贴满列宽；其余行维持 SelectableTextBlock 行内路径。存在至少一个
    /// 图行时返回 true，<paramref name="layout"/> 为按序堆叠的容器。行内子项经
    /// <see cref="Markdig.Syntax.Inlines.Inline.Remove"/> 摘挂原段容器后挂入行容器
    /// （Markdig 禁止带父换父，直接 AppendChild 会抛 ArgumentException）。
    /// </summary>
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

        // 无换行 = 单行段落，整行语义由既有路径处理（不改变任何单行段落行为）。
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

            // 文本行：摘挂行内子项到行容器后走既有转换（首个可见行带段落边距，其余零边距）。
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

    /// <summary>行内元素是否为空白文本或图片（换行已在上层切行时消费）。</summary>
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
