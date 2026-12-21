using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;
using StreamMark.AwAUI.Plugins;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>内建矢量图标路径（16×16 坐标系，无外部图标库依赖）。</summary>
internal static class MarkdownIcons
{
    public static VectorPath Copy { get; } = BuildCopy();
    public static VectorPath Check { get; } = BuildCheck();
    public static VectorPath Wrap { get; } = BuildWrap();
    public static VectorPath Download { get; } = BuildDownload();
    public static VectorPath Expand { get; } = BuildExpand();
    public static VectorPath Close { get; } = BuildClose();
    public static VectorPath Code { get; } = BuildCode();
    public static VectorPath Diagram { get; } = BuildDiagram();
    public static VectorPath Chevron { get; } = BuildChevron();
    public static VectorPath ChevronUp { get; } = BuildChevronUp();
    public static VectorPath Split { get; } = BuildSplit();
    public static VectorPath Unified { get; } = BuildUnified();
    public static VectorPath ZoomIn { get; } = BuildZoomIn();
    public static VectorPath ZoomOut { get; } = BuildZoomOut();

    private static VectorPath BuildCopy()
    {
        var pb = new PathBuilder();
        pb.AddRoundRect(new RoundRect(new Rect(5.5f, 5.5f, 8f, 8f), 1.5f));
        pb.MoveTo(3.5f, 10.5f);
        pb.LineTo(2.5f, 10.5f);
        pb.LineTo(2.5f, 2.5f);
        pb.LineTo(10.5f, 2.5f);
        pb.LineTo(10.5f, 3.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildCheck()
    {
        var pb = new PathBuilder();
        pb.MoveTo(3f, 8.5f);
        pb.LineTo(6.5f, 12f);
        pb.LineTo(13f, 4.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildWrap()
    {
        var pb = new PathBuilder();
        pb.MoveTo(2.5f, 4f); pb.LineTo(13.5f, 4f);
        pb.MoveTo(2.5f, 8f); pb.LineTo(11f, 8f); pb.LineTo(12.5f, 9.5f); pb.LineTo(11f, 11.5f); pb.LineTo(8f, 11.5f);
        pb.MoveTo(9.5f, 10f); pb.LineTo(8f, 11.5f); pb.LineTo(9.5f, 13f);
        pb.MoveTo(2.5f, 12f); pb.LineTo(5.5f, 12f);
        return pb.ToPath();
    }

    private static VectorPath BuildDownload()
    {
        var pb = new PathBuilder();
        pb.MoveTo(8f, 2.5f); pb.LineTo(8f, 10.5f);
        pb.MoveTo(4.5f, 7.5f); pb.LineTo(8f, 11f); pb.LineTo(11.5f, 7.5f);
        pb.MoveTo(3f, 13.5f); pb.LineTo(13f, 13.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildExpand()
    {
        var pb = new PathBuilder();
        pb.MoveTo(9.5f, 2.5f); pb.LineTo(13.5f, 2.5f); pb.LineTo(13.5f, 6.5f);
        pb.MoveTo(13.5f, 2.5f); pb.LineTo(9f, 7f);
        pb.MoveTo(6.5f, 13.5f); pb.LineTo(2.5f, 13.5f); pb.LineTo(2.5f, 9.5f);
        pb.MoveTo(2.5f, 13.5f); pb.LineTo(7f, 9f);
        return pb.ToPath();
    }

    private static VectorPath BuildClose()
    {
        var pb = new PathBuilder();
        pb.MoveTo(4f, 4f); pb.LineTo(12f, 12f);
        pb.MoveTo(12f, 4f); pb.LineTo(4f, 12f);
        return pb.ToPath();
    }

    private static VectorPath BuildCode()
    {
        var pb = new PathBuilder();
        pb.MoveTo(5.5f, 4.5f); pb.LineTo(2f, 8f); pb.LineTo(5.5f, 11.5f);
        pb.MoveTo(10.5f, 4.5f); pb.LineTo(14f, 8f); pb.LineTo(10.5f, 11.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildDiagram()
    {
        var pb = new PathBuilder();
        pb.AddRect(new Rect(2.5f, 2.5f, 4.5f, 4f));
        pb.AddRect(new Rect(9f, 9.5f, 4.5f, 4f));
        pb.MoveTo(7f, 4.5f); pb.LineTo(11.25f, 4.5f); pb.LineTo(11.25f, 9.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildChevron()
    {
        var pb = new PathBuilder();
        pb.MoveTo(4f, 6f); pb.LineTo(8f, 10f); pb.LineTo(12f, 6f);
        return pb.ToPath();
    }

    private static VectorPath BuildChevronUp()
    {
        var pb = new PathBuilder();
        pb.MoveTo(4f, 10f); pb.LineTo(8f, 6f); pb.LineTo(12f, 10f);
        return pb.ToPath();
    }

    private static VectorPath BuildSplit()
    {
        var pb = new PathBuilder();
        pb.AddRect(new Rect(2.5f, 2.5f, 11f, 11f));
        pb.MoveTo(8f, 2.5f); pb.LineTo(8f, 13.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildUnified()
    {
        var pb = new PathBuilder();
        pb.AddRect(new Rect(2.5f, 2.5f, 11f, 11f));
        pb.MoveTo(2.5f, 8f); pb.LineTo(13.5f, 8f);
        return pb.ToPath();
    }

    private static VectorPath BuildZoomIn()
    {
        var pb = new PathBuilder();
        pb.AddEllipse(new Rect(2.5f, 2.5f, 8.5f, 8.5f));
        pb.MoveTo(6.75f, 4.75f); pb.LineTo(6.75f, 8.75f);
        pb.MoveTo(4.75f, 6.75f); pb.LineTo(8.75f, 6.75f);
        pb.MoveTo(10f, 10f); pb.LineTo(13.5f, 13.5f);
        return pb.ToPath();
    }

    private static VectorPath BuildZoomOut()
    {
        var pb = new PathBuilder();
        pb.AddEllipse(new Rect(2.5f, 2.5f, 8.5f, 8.5f));
        pb.MoveTo(4.75f, 6.75f); pb.LineTo(8.75f, 6.75f);
        pb.MoveTo(10f, 10f); pb.LineTo(13.5f, 13.5f);
        return pb.ToPath();
    }
}

/// <summary>块头部使用的轻量化图标按钮。</summary>
internal static class MarkdownActionButton
{
    public static Node Build(VectorPath icon, string tooltip, Color foreground, Color hoverBackground, bool active, Action onClick, string? label = null)
    {
        var bg = active ? MarkdownStyle.ToCss(hoverBackground) : "transparent";
        var fgCss = MarkdownStyle.ToCss(foreground);
        var children = new NodeList(2);
        children.Add(new DrawingSurface
        {
            Width = 16,
            Height = 16,
            Style = "width:16px;height:16px;flex-shrink:0;",
            Draw = ctx =>
            {
                ctx.DrawingContext.StrokePath(icon, foreground, new Stroke(1.35f, StrokeCap.Round, StrokeJoin.Round));
            },
        });
        if (!string.IsNullOrEmpty(label))
        {
            children.Add(new Text(label) { Style = $"font-size:12px;color:{fgCss};white-space:nowrap;" });
        }
        var btn = new Button
        {
            AriaLabel = tooltip,
            Style = $"display:inline-flex;align-items:center;gap:5px;height:24px;padding:0 {(string.IsNullOrEmpty(label) ? "4" : "8")}px;border:none;border-radius:5px;background:{bg};cursor:pointer;color:{fgCss};",
            OnClick = e =>
            {
                e.StopPropagation();
                onClick();
            },
            Children = children,
        };
        btn.Attributes["type"] = "button";
        btn.Attributes["title"] = tooltip;
        return btn;
    }

    public static void AddPluginActions(NodeList target, RenderContext context, BlockActionTargets targetKind, MarkdownBlock block, BlockView view)
    {
        var actions = context.Plugins.ActionsFor(targetKind);
        if (actions.IsEmpty) return;
        var fence = block is CodeBlock code ? CodeFenceInfo.Parse(code.Info) : null;
        for (var i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            if (!action.AppliesTo(block)) continue;
            var captured = action;
            target.Add(Build(
                captured.Icon,
                captured.Label,
                context.Style.SecondaryForegroundColor,
                context.Style.HoverBackgroundColor,
                active: false,
                onClick: () => _ = captured.Execute(new BlockActionContext(block, view, fence))));
        }
    }
}
