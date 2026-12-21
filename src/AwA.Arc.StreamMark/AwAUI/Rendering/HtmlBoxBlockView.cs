using System.Text;
using AwAUI.UI;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 由 HTML 转换来的盒子（div、p、center、section 等）：支持外边距、边框、内边距、背景、圆角、宽度/百分比/最大宽度、
/// 对齐以及向子块继承 <see cref="HtmlTextStyle"/> 与 <see cref="RenderContext.HtmlBackground"/>。
/// </summary>
public sealed class HtmlBoxBlockView : StackBlockView
{
    private HtmlBoxBlock? _box;
    private RenderContext? _childContext;
    private RenderContext? _childParent;
    private HtmlBoxBlock? _childFor;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var box = (HtmlBoxBlock)block;
        if (_childContext is null || !ReferenceEquals(_childParent, context) || _childFor is null || _childFor.Text != box.Text || _childFor.Box.Background != box.Box.Background)
        {
            _childContext = box.Text.IsDefault && box.Box.Background is null ? context : context.WithHtml(box.Text, box.Box.Background);
            _childParent = context;
            _childFor = box;
        }
        var boxChanged = contextChanged || previous is not HtmlBoxBlock old || old.Box != box.Box || old.Text != box.Text;
        _box = box;
        UpdateChildren(_childContext, box.Children, topKey, ref segment);
        if (boxChanged) InvalidateStructure();
    }

    public override Node BuildNode()
    {
        if (_box is null || Context is null) return BuildChildrenColumn();
        var s = _box.Box;
        var sb = new StringBuilder("display:block;box-sizing:border-box;");
        sb.Append(FormattableString.Invariant($"margin:{s.Margin.Top:F1}px {s.Margin.Right:F1}px {s.Margin.Bottom:F1}px {s.Margin.Left:F1}px;"));
        sb.Append(FormattableString.Invariant($"padding:{s.Padding.Top:F1}px {s.Padding.Right:F1}px {s.Padding.Bottom:F1}px {s.Padding.Left:F1}px;"));
        if (s.Width is { } w) sb.Append(FormattableString.Invariant($"width:{w:F1}px;"));
        else if (s.WidthPercent is { } wp) sb.Append(FormattableString.Invariant($"width:{wp:F1}%;"));
        else sb.Append("width:100%;");
        if (s.MaxWidth is { } mw) sb.Append(FormattableString.Invariant($"max-width:{mw:F1}px;"));
        if (HtmlPaint.Background(Context, s.Background) is { } bg) sb.Append("background:").Append(MarkdownStyle.ToCss(bg)).Append(';');
        if (s.BorderColor is { } bc && s.BorderWidth > 0 && HtmlPaint.Background(Context, bc) is { } border)
        {
            sb.Append(FormattableString.Invariant($"border:{s.BorderWidth:F1}px solid {MarkdownStyle.ToCss(border)};"));
        }
        if (s.BorderRadius > 0) sb.Append(FormattableString.Invariant($"border-radius:{s.BorderRadius:F1}px;"));

        var align = Context.Inherited?.Align;
        if (s.Width is not null || s.WidthPercent is not null || s.MaxWidth is not null)
        {
            if (align == Core.Model.TextAlign.Center) sb.Append("margin-left:auto;margin-right:auto;");
            else if (align == Core.Model.TextAlign.Right) sb.Append("margin-left:auto;");
        }

        return new Div
        {
            Style = sb.ToString(),
            Children = [BuildChildrenColumn()],
        };
    }
}
