using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>文档级感知视图：文档快照变化时由 <see cref="DocumentPresenter"/> 强制刷新（如 [TOC] 的条目集）。</summary>
internal interface IDocumentAwareView
{
    /// <summary>重查文档级状态；返回 true 表示结构需要重建。</summary>
    bool RefreshDocumentState();
}

/// <summary>[TOC] 目录块：从当前文档大纲生成条目，点击滚动到对应标题。</summary>
public sealed class TocBlockView : BlockView, IDocumentAwareView
{
    private List<OutlineItem> _entries = [];

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        if (contextChanged || previous is null || RefreshDocumentState())
        {
            InvalidateStructure();
        }
    }

    public bool RefreshDocumentState()
    {
        var entries = Context?.OutlineProvider?.Invoke() ?? [];
        if (EntriesEqual(_entries, entries)) return false;
        _entries = [.. entries];
        return true;
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var border = MarkdownStyle.ToCss(style.TableBorderColor);
        var foreground = MarkdownStyle.ToCss(style.ForegroundColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var fontSize = style.FontSize;
        if (_entries.Count == 0)
        {
            return new Div
            {
                Style = "display:block;width:100%;",
                Children =
                [
                    new Text("[TOC]")
                    {
                        Style = FormattableString.Invariant($"font-size:{fontSize:F1}px;color:{muted};"),
                    },
                ],
            };
        }
        var rows = new List<Node>(_entries.Count);
        foreach (var entry in _entries)
        {
            var target = entry.Target;
            var level = Math.Clamp(entry.Level, 1, 3);
            rows.Add(new Div
            {
                Role = Role.Button,
                AriaLabel = entry.Text,
                Style = FormattableString.Invariant(
                    $"display:flex;align-items:center;gap:8px;width:100%;border:none;background:transparent;cursor:pointer;padding:4px 8px 4px {8 + (level - 1) * 18}px;border-radius:5px;"),
                OnClick = e =>
                {
                    e.StopPropagation();
                    Context?.OnTocEntryClicked?.Invoke(target);
                },
                Children =
                [
                    new Text(entry.Text)
                    {
                        Style = FormattableString.Invariant(
                            $"font-size:{fontSize * (level == 1 ? 0.95 : 0.88):F1}px;font-weight:{(level == 1 ? 600 : 400)};color:{foreground};"),
                    },
                    new Div
                    {
                        Style = $"display:block;flex:1;min-width:12px;border-bottom:1px dotted {border};",
                    },
                ],
            });
        }
        return new Div
        {
            Style = FormattableString.Invariant(
                $"display:flex;flex-direction:column;width:100%;border:1px solid {border};border-radius:6px;padding:6px 4px;margin-bottom:{fontSize * 0.9:F1}px;"),
            Children = new NodeList(rows),
        };
    }

    private static bool EntriesEqual(List<OutlineItem> left, IReadOnlyList<OutlineItem> right)
    {
        if (left.Count != right.Count) return false;
        for (var i = 0; i < left.Count; i++)
        {
            if (left[i].Level != right[i].Level
                || !string.Equals(left[i].Text, right[i].Text, StringComparison.Ordinal)
                || left[i].Target != right[i].Target)
            {
                return false;
            }
        }
        return true;
    }
}
