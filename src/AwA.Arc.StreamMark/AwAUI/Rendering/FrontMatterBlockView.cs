using AwAUI;
using AwAUI.UI;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>YAML front matter 卡片：键值行 + 列表徽章。流式未闭合时照常渲染已到达内容。</summary>
public sealed class FrontMatterBlockView : BlockView
{
    public static Func<string>? TitleProvider;

    private List<(string Key, List<string> Values)> _entries = [];
    private bool _isOpen;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var frontMatter = (FrontMatterBlock)block;
        if (!contextChanged && previous is FrontMatterBlock old && old.Yaml == frontMatter.Yaml && old.IsOpen == frontMatter.IsOpen) return;
        _isOpen = frontMatter.IsOpen;
        _entries = ParseEntries(frontMatter.Yaml);
        InvalidateStructure();
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var chip = MarkdownStyle.ToCss(style.InlineCodeBackgroundColor);
        var foreground = MarkdownStyle.ToCss(style.ForegroundColor);
        var fontSize = style.FontSize;
        var titleSize = fontSize * 0.85;
        var children = new List<Node>
        {
            new Text(TitleProvider?.Invoke() ?? "Front Matter")
            {
                Style = FormattableString.Invariant(
                    $"font-size:{titleSize:F1}px;font-weight:600;color:{muted};padding:0 0 6px 0;border-bottom:1px solid {border};"),
            },
        };
        foreach (var (key, values) in _entries)
        {
            var valueNodes = new List<Node>();
            for (var i = 0; i < values.Count; i++)
            {
                if (values.Count > 1)
                {
                    valueNodes.Add(new Text(values[i])
                    {
                        Style = FormattableString.Invariant(
                            $"display:inline-flex;font-size:{titleSize:F1}px;color:{foreground};background-color:{chip};border-radius:4px;padding:2px 8px;margin:{(i == 0 ? 0 : 2)}px 6px 0 0;"),
                    });
                }
            }
            if (valueNodes.Count == 0 && values.Count > 0)
            {
                valueNodes.Add(new Text(values[0])
                {
                    Style = FormattableString.Invariant($"font-size:{titleSize:F1}px;color:{foreground};"),
                });
            }
            children.Add(new Div
            {
                Style = FormattableString.Invariant($"display:flex;width:100%;border-bottom:1px solid {border};"),
                Children =
                [
                    new Text(key)
                    {
                        Style = FormattableString.Invariant(
                            $"display:block;flex:0 0 auto;min-width:{titleSize * 5:F0}px;text-align:right;font-weight:500;font-size:{titleSize:F1}px;color:{muted};padding:6px 12px 6px 0;border-right:1px solid {border};"),
                    },
                    new Div
                    {
                        Style = FormattableString.Invariant($"display:flex;flex-wrap:wrap;flex:1;align-items:flex-start;padding:6px 0 6px 12px;"),
                        Children = new NodeList(valueNodes),
                    },
                ],
            });
        }
        if (children.Count == 0)
        {
            children.Add(new Text(_isOpen ? "…" : "")
            {
                Style = FormattableString.Invariant($"font-size:{titleSize:F1}px;color:{muted};"),
            });
        }
        return new Div
        {
            Style = FormattableString.Invariant(
                $"display:flex;flex-direction:column;gap:2px;width:100%;border:1px solid {border};border-radius:6px;padding:10px 12px;margin-bottom:{fontSize * 0.9:F1}px;background-color:{chip};"),
            Children = new NodeList(children),
        };
    }

    public static List<(string Key, List<string> Values)> ParseEntries(string yaml)
    {
        var entries = new List<(string Key, List<string> Values)>();
        foreach (var rawLine in yaml.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (line.Length == 0 || line is "---" or "...") continue;
            var colon = line.IndexOf(':');
            if (colon > 0 && IsKeyStart(line))
            {
                var key = line[..colon].Trim();
                var value = Unquote(line[(colon + 1)..].Trim());
                var entry = (key, new List<string>());
                if (value.Length > 0) entry.Item2.Add(value);
                entries.Add(entry);
            }
            else if (entries.Count > 0)
            {
                var (key, values) = entries[^1];
                if (line.StartsWith("- "))
                {
                    values.Add(Unquote(line[2..].Trim()));
                }
                else if (values.Count > 0)
                {
                    values[^1] = values[^1] + " " + line;
                }
                else
                {
                    values.Add(line);
                }

                entries[^1] = (key, values);
            }
        }
        return entries;
    }

    private static bool IsKeyStart(string line) => char.IsAsciiLetter(line[0]) || line[0] == '_';

    private static string Unquote(string value) => value.Length >= 2
        && (value[0] is '\'' or '"') && value[^1] == value[0]
        ? value[1..^1]
        : value;
}
