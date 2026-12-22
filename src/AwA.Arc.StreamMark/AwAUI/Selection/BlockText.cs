using System.Text;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Selection;

public static class BlockText
{
    public readonly record struct Segment(InlineContent? Content, string? Raw, string Separator, string Prefix = "")
    {
        public int Length => Content is not null ? Content.Text.Length : Raw?.Length ?? 0;

        public string Slice(int start, int end, Func<InlineObject, string?>? components = null)
        {
            if (Content is not null)
            {
                return PlainText(Content, start, end, components);
            }
            var raw = Raw ?? "";
            return raw[Math.Clamp(start, 0, raw.Length)..Math.Clamp(end, 0, raw.Length)];
        }
    }

    public static List<Segment> Segments(MarkdownBlock block) => Segments(block, null);

    public static List<Segment> Segments(MarkdownBlock block, Plugins.PluginRegistry? plugins)
    {
        var list = new List<Segment>();
        Collect(block, list, "", plugins);
        return list;
    }

    public static string PlainText(IEnumerable<MarkdownBlock> blocks, Plugins.PluginRegistry? plugins)
    {
        var sb = new StringBuilder();
        var first = true;
        foreach (var block in blocks)
        {
            var segments = Segments(block, plugins);
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment.Length == 0) continue;
                if (!first) sb.Append(i == 0 ? "\n\n" : segment.Separator);
                sb.Append(segment.Prefix);
                sb.Append(segment.Slice(0, segment.Length, component => plugins?.FindInlineComponent(component.Value)?.ToPlainText(component)));
                first = false;
            }
        }
        return sb.ToString();
    }

    internal static void CollectInto(MarkdownBlock block, List<Segment> list, Plugins.PluginRegistry? plugins) => Collect(block, list, "", plugins);

    private static void Collect(MarkdownBlock block, List<Segment> list, string prefix, Plugins.PluginRegistry? plugins)
    {
        switch (block)
        {
            case ParagraphBlock paragraph:
                list.Add(new Segment(paragraph.Content, null, "\n", prefix));
                break;
            case HeadingBlock heading:
                list.Add(new Segment(heading.Content, null, "\n"));
                break;
            case CodeBlock code:
                list.Add(new Segment(null, code.Code, "\n", prefix));
                break;
            case MathBlock math:
                list.Add(new Segment(null, math.Latex, "\n", prefix));
                break;
            case FrontMatterBlock frontMatter:
                list.Add(new Segment(null, frontMatter.Yaml, "\n", prefix));
                break;
            case HtmlBlock html:
                list.Add(new Segment(null, html.Html, "\n", prefix));
                break;
            case TableBlock table:
                foreach (var row in table.Rows)
                {
                    var columns = Math.Max(row.Cells.Length, table.Columns.Length);
                    for (var c = 0; c < columns; c++)
                    {
                        list.Add(new Segment(c < row.Cells.Length ? row.Cells[c] : InlineContent.Empty, null, c == 0 ? "\n" : "\t"));
                    }
                }
                break;
            case AlertBlock alert:
                foreach (var child in alert.Children) Collect(child, list, "", plugins);
                break;
            case HtmlBoxBlock box:
                foreach (var child in box.Children) Collect(child, list, prefix, plugins);
                break;
            case QuoteBlock quote:
                foreach (var child in quote.Children) Collect(child, list, "", plugins);
                break;
            case ComponentBlock component when plugins?.FindComponentText(component) is { } text:
                text(component, new Plugins.ComponentTextContext(list, plugins));
                break;
            case ComponentBlock component:
                foreach (var child in component.Children.Where(c => c is ComponentBlock { Name: "summary" }))
                {
                    Collect(child, list, "", plugins);
                }
                foreach (var child in component.Children.Where(c => c is not ComponentBlock { Name: "summary" }))
                {
                    Collect(child, list, "", plugins);
                }
                break;
            case CustomContainerBlock container:
                foreach (var child in container.Children) Collect(child, list, "", plugins);
                break;
            case ListBlock items:
                for (var i = 0; i < items.Items.Length; i++)
                {
                    var item = items.Items[i];
                    var marker = item.Task switch
                    {
                        true => "[x] ",
                        false => "[ ] ",
                        _ => items.IsOrdered ? $"{items.StartNumber + i}. " : "- ",
                    };
                    for (var c = 0; c < item.Children.Length; c++)
                    {
                        Collect(item.Children[c], list, c == 0 ? marker : "", plugins);
                    }
                }
                break;
            case FootnotesBlock footnotes:
                foreach (var footnote in footnotes.Footnotes)
                {
                    for (var c = 0; c < footnote.Children.Length; c++)
                    {
                        Collect(footnote.Children[c], list, c == 0 ? $"[{footnote.Order}] " : "", plugins);
                    }
                }
                break;
            case DefinitionListBlock definitions:
                foreach (var item in definitions.Items)
                {
                    foreach (var term in item.Terms) list.Add(new Segment(term, null, "\n"));
                    foreach (var definition in item.Definitions) Collect(definition, list, "", plugins);
                }
                break;
        }
    }

    public static string PlainText(InlineContent content, int start = 0, int end = int.MaxValue, Func<InlineObject, string?>? components = null)
    {
        end = Math.Min(end, content.Text.Length);
        if (content.Objects.IsEmpty)
        {
            return content.Text[start..end];
        }
        var sb = new StringBuilder(end - start);
        var objectIndex = 0;
        for (var i = start; i < end; i++)
        {
            var c = content.Text[i];
            if (c == InlineObject.Placeholder)
            {
                while (objectIndex < content.Objects.Length && content.Objects[objectIndex].Offset < i)
                {
                    objectIndex++;
                }
                if (objectIndex < content.Objects.Length && content.Objects[objectIndex].Offset == i)
                {
                    var obj = content.Objects[objectIndex];
                    sb.Append(obj.Kind switch
                    {
                        InlineObjectKind.Math => obj.Flag ? $"$${obj.Value}$$" : $"${obj.Value}$",
                        InlineObjectKind.Image => obj.Alt ?? "",
                        InlineObjectKind.TaskCheckbox => obj.Flag ? "[x]" : "[ ]",
                        InlineObjectKind.Component => components?.Invoke(obj) ?? (obj.Value == "citation" ? $"[{obj.Attributes["label"] ?? obj.Attributes["id"]}]" : ""),
                        _ => "",
                    });
                    continue;
                }
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
