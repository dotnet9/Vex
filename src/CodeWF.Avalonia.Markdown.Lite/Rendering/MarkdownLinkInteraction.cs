using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Media;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Helpers;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace CodeWF.Avalonia.Markdown.Rendering;

public sealed record MarkdownLinkSpan(int Start, int End, string Url, string? Text = null);

internal static class MarkdownLinkInteraction
{
    public static IReadOnlyList<MarkdownLinkSpan> ExtractLinkSpans(ContainerInline? container, bool stripTaskPrefix = false)
    {
        var links = new List<MarkdownLinkSpan>();
        var plain = new System.Text.StringBuilder();
        CollectLinkSpans(container, 0, links, plain, ref stripTaskPrefix);
        return links;
    }

    private static int CollectLinkSpans(
        ContainerInline? container,
        int offset,
        ICollection<MarkdownLinkSpan> links,
        System.Text.StringBuilder plain,
        ref bool stripTaskPrefix)
    {
        var child = container?.FirstChild;
        while (child is not null)
        {
            switch (child)
            {
                case LiteralInline literal:
                    var literalText = literal.Content.ToString();
                    if (stripTaskPrefix && MarkdownTaskListHelper.TryStripTaskPrefix(literalText, out var stripped))
                    {
                        stripTaskPrefix = false;
                        if (!string.IsNullOrWhiteSpace(stripped))
                        {
                            var trimmed = stripped.TrimStart();
                            offset += trimmed.Length;
                            plain.Append(trimmed);
                        }
                    }
                    else
                    {
                        stripTaskPrefix = false;
                        offset += literalText.Length;
                        plain.Append(literalText);
                    }

                    break;
                case CodeInline code:
                    stripTaskPrefix = false;
                    offset += code.Content.Length;
                    plain.Append(code.Content);
                    break;
                case LineBreakInline:
                    stripTaskPrefix = false;
                    offset += Environment.NewLine.Length;
                    plain.Append(Environment.NewLine);
                    break;
                case TaskList:
                    stripTaskPrefix = true;
                    break;
                case LinkInline { IsImage: true } image:
                    stripTaskPrefix = false;
                    var imageText = MarkdownPlainTextExtractor.ExtractImageText(image);
                    offset += imageText.Length;
                    plain.Append(imageText);
                    break;
                case LinkInline { IsImage: false } link:
                    stripTaskPrefix = false;
                    var start = offset;
                    var startLength = plain.Length;
                    offset = CollectLinkSpans(link, offset, links, plain, ref stripTaskPrefix);
                    if (offset == start && !string.IsNullOrWhiteSpace(link.Url))
                    {
                        offset += link.Url!.Length;
                        plain.Append(link.Url);
                    }

                    if (offset > start && !string.IsNullOrWhiteSpace(link.Url))
                    {
                        links.Add(new MarkdownLinkSpan(start, offset, link.Url!, plain.ToString(startLength, offset - start)));
                    }

                    break;
                case ContainerInline nested:
                    stripTaskPrefix = false;
                    offset = CollectLinkSpans(nested, offset, links, plain, ref stripTaskPrefix);
                    break;
                default:
                    stripTaskPrefix = false;
                    var text = child.ToString() ?? string.Empty;
                    if (!MarkdownPlainTextExtractor.IsTypeNameFallback(text, child.GetType()))
                    {
                        offset += text.Length;
                        plain.Append(text);
                    }

                    break;
            }

            child = child.NextSibling;
        }

        return offset;
    }

        public static void AttachLinkInteraction(
        MarkdownTextSegmentView segment,
        IReadOnlyList<MarkdownLinkSpan> links,
        IMarkdownRenderContext context)
    {
        if (links.Count == 0)
        {
            return;
        }

        segment.LinkActivated += (_, args) =>
        {



            context.RaiseLinkClicked(args);
        };
        segment.LinkContextRequested += (_, args) => context.RaiseLinkContextRequested(args);
    }

    public static void AttachLinkInteraction(
        SelectableTextBlock textBlock,
        IReadOnlyList<MarkdownLinkSpan> links,
        IMarkdownRenderContext context)
    {
        if (links.Count == 0)
        {
            return;
        }

        textBlock.Tag = links;
        textBlock.PointerMoved += (_, e) =>
        {
            string? ignored;
            textBlock.Cursor = TryGetLinkAtPointer(textBlock, e, out ignored)
                ? new Cursor(StandardCursorType.Hand)
                : null;
        };
        textBlock.PointerExited += (_, _) => textBlock.Cursor = null;
        textBlock.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Left
                || !string.IsNullOrEmpty(textBlock.SelectedText)
                || !TryGetLinkAtPointer(textBlock, e, out var url))
            {
                return;
            }


            var linkText = TryGetLinkSpan(textBlock, url)?.Text;
            var args = new MarkdownLinkClickEventArgs
            {
                Url = url!,
                LinkText = linkText,
                RequiresConfirmation = MarkdownUrlPolicy.IsMisleadingLinkText(linkText, url),
            };
            context.RaiseLinkClicked(args);
            if (!args.Cancel && !string.IsNullOrWhiteSpace(url))
            {
                UrlHelper.Open(url!);
            }

            e.Handled = true;
        };
        textBlock.ContextRequested += (_, e) =>
        {
            if (!e.TryGetPosition(textBlock, out var position)) return;
            if (!TryGetLinkAt(textBlock, position, out var url)) return;
            var linkText = TryGetLinkSpan(textBlock, url)?.Text;
            context.RaiseLinkContextRequested(new MarkdownLinkContextEventArgs
            {
                Url = url!,
                LinkText = linkText,
                Source = textBlock,
                Position = position,
            });
            e.Handled = true;
        };
    }

        private static MarkdownLinkSpan? TryGetLinkSpan(SelectableTextBlock textBlock, string? url)
    {
        if (string.IsNullOrEmpty(url) || textBlock.Tag is not IReadOnlyList<MarkdownLinkSpan> links)
        {
            return null;
        }

        foreach (var link in links)
        {
            if (link.Url == url)
            {
                return link;
            }
        }

        return null;
    }

    public static bool TryGetLinkAtPointer(SelectableTextBlock textBlock, PointerEventArgs e, out string? url) =>
        TryGetLinkAt(textBlock, e.GetPosition(textBlock), out url);

    public static bool TryGetLinkAt(SelectableTextBlock textBlock, Point position, out string? url)
    {
        url = null;
        if (textBlock.Tag is not IReadOnlyList<MarkdownLinkSpan> links || links.Count == 0)
        {
            return false;
        }

        var hit = textBlock.TextLayout.HitTestPoint(position);
        if (!hit.IsInside)
        {
            return false;
        }

        var textPosition = hit.TextPosition;
        foreach (var link in links)
        {
            if (textPosition >= link.Start && textPosition < link.End)
            {
                url = link.Url;
                return true;
            }
        }

        return false;
    }
}
