using AwAUI;
using AwAUI.UI;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 定义列表释义与脚注展开视图：继承 <see cref="StackBlockView"/>，承载缩进子块列表，
/// 并支持可选的折叠 / 展开切换（默认展开以保持定义列表与脚注的标准流式排版）。
/// </summary>
public sealed class DefinitionBodyView : StackBlockView
{
    private bool _isCollapsible;
    private bool _isExpanded = true;
    private string? _summaryLabel;
    private double _indent = 24;

    /// <summary>左侧缩进像素（默认 24px，对齐参考实现）。</summary>
    public double Indent
    {
        get => _indent;
        set
        {
            if (Math.Abs(_indent - value) > 0.1)
            {
                _indent = Math.Max(0, value);
                InvalidateStructure();
            }
        }
    }

    /// <summary>是否启用折叠 / 展开切换头部。</summary>
    public bool IsCollapsible
    {
        get => _isCollapsible;
        set
        {
            if (_isCollapsible != value)
            {
                _isCollapsible = value;
                InvalidateStructure();
            }
        }
    }

    /// <summary>当前内容是否展开（默认 true）。</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetExpanded(value);
    }

    /// <summary>可选头部标签（例如脚注编号 <c>[1]</c> 或展开说明文字）。</summary>
    public string? SummaryLabel
    {
        get => _summaryLabel;
        set
        {
            if (!string.Equals(_summaryLabel, value, StringComparison.Ordinal))
            {
                _summaryLabel = value;
                InvalidateStructure();
            }
        }
    }

    /// <summary>展开状态变化时触发。</summary>
    public event EventHandler<bool>? ExpandedChanged;

    protected override double ChildSpacing => 4;

    /// <summary>切换展开 / 折叠状态。</summary>
    public void ToggleExpanded() => SetExpanded(!_isExpanded);

    /// <summary>设置展开状态并在变化时通知宿主与重绘。</summary>
    public void SetExpanded(bool expanded)
    {
        if (_isExpanded == expanded) return;
        _isExpanded = expanded;
        InvalidateStructure();
        ExpandedChanged?.Invoke(this, _isExpanded);
    }

    /// <summary>直接用子块集合更新本视图（供 <see cref="DefinitionListBlockView"/> 与 <see cref="FootnotesBlockView"/> 复用）。</summary>
    public void UpdateBlocks(RenderContext context, IReadOnlyList<MarkdownBlock> blocks, int topKey, ref int segment)
    {
        var wrapped = new QuoteBlock(blocks is System.Collections.Immutable.ImmutableArray<MarkdownBlock> imm
            ? imm
            : [.. blocks]);
        Update(context, wrapped, topKey, ref segment);
    }

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        IReadOnlyList<MarkdownBlock> children = block switch
        {
            QuoteBlock quote => quote.Children,
            ListItemBlock item => item.Children,
            AlertBlock alert => alert.Children,
            CustomContainerBlock container => container.Children,
            _ => [block],
        };
        UpdateChildren(context, children, topKey, ref segment);
        if (contextChanged || previous is null)
        {
            InvalidateStructure();
        }
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var hoverBg = style.HoverBackgroundColor;

        if (!_isCollapsible && string.IsNullOrEmpty(_summaryLabel))
        {
            var body = new Div
            {
                Style = FormattableString.Invariant($"display:flex;flex-direction:column;gap:{ChildSpacing:F1}px;padding-left:{_indent:F0}px;width:100%;min-width:0;"),
                Children = [BuildChildrenColumn()],
            };
            body.Attributes["data-slot"] = "streammark-definition-body";
            body.Attributes["data-expanded"] = "true";
            return body;
        }

        var parts = new NodeList(2);
        if (_isCollapsible)
        {
            var label = string.IsNullOrEmpty(_summaryLabel)
                ? (_isExpanded ? "Hide details" : "Show details")
                : _summaryLabel;
            var toggleBtn = MarkdownActionButton.Build(
                _isExpanded ? MarkdownIcons.ChevronUp : MarkdownIcons.Chevron,
                label,
                style.SecondaryForegroundColor,
                hoverBg,
                active: false,
                onClick: ToggleExpanded,
                label: label);
            parts.Add(new Div
            {
                Style = "display:flex;align-items:center;gap:4px;",
                Children = [toggleBtn],
            });
        }
        else if (!string.IsNullOrEmpty(_summaryLabel))
        {
            parts.Add(new Text(_summaryLabel)
            {
                Style = FormattableString.Invariant($"font-size:{style.FontSize * 0.88:F1}px;color:{muted};line-height:{style.LineHeight:F1}px;"),
            });
        }

        if (_isExpanded)
        {
            parts.Add(new Div
            {
                Style = FormattableString.Invariant($"display:flex;flex-direction:column;gap:{ChildSpacing:F1}px;padding-left:{_indent:F0}px;width:100%;min-width:0;"),
                Children = [BuildChildrenColumn()],
            });
        }

        var container = new Div
        {
            Style = "display:flex;flex-direction:column;gap:4px;width:100%;min-width:0;",
            Children = parts,
        };
        container.Attributes["data-slot"] = "streammark-definition-body";
        container.Attributes["data-expanded"] = _isExpanded ? "true" : "false";
        return container;
    }
}
