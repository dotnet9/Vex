using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;

namespace StreamMark.AwAUI.Selection;

public enum MarkdownMenuCommand
{
    Copy,
    CopyAsMarkdown,
    SelectAll,
    Find,
}

/// <summary>Markdown 视图 / 会话视图的右键菜单（以 AwAUI <see cref="Portal"/> 呈现，不依赖宿主菜单模板）。</summary>
public static class MarkdownContextMenu
{
    public static string DefaultText(MarkdownMenuCommand command) => command switch
    {
        MarkdownMenuCommand.Copy => "Copy",
        MarkdownMenuCommand.CopyAsMarkdown => "Copy as Markdown",
        MarkdownMenuCommand.SelectAll => "Select All",
        _ => "Find…",
    };

    /// <summary>构建浮动右键菜单节点（当菜单打开时渲染于 Portal 层）。</summary>
    internal static Node BuildOverlay(
        Point position,
        MarkdownServices services,
        MarkdownStyle style,
        SelectionController controller,
        Action close,
        Action? onFind)
    {
        var text = services.MenuText;
        var hasSelection = !controller.Selection.IsEmpty;
        var bg = ToCss(style.CodeBackgroundColor);
        var border = ToCss(style.CodeBorderColor);
        var fg = ToCss(style.ForegroundColor);
        var muted = ToCss(style.SecondaryForegroundColor);

        Node MenuItem(string label, bool enabled, Action action)
        {
            var btn = new Button
            {
                Style = $"display:block;width:100%;text-align:left;padding:6px 12px;border:none;background:transparent;font-size:13px;border-radius:4px;color:{(enabled ? fg : muted)};cursor:{(enabled ? "pointer" : "default")};",
                OnClick = _ =>
                {
                    if (!enabled) return;
                    close();
                    action();
                },
                Children = [new Text(label)],
            };
            btn.Attributes["type"] = "button";
            if (!enabled) btn.Attributes["disabled"] = "true";
            return btn;
        }

        return new Portal
        {
            ZOrder = 500,
            Children =
            [
                new Div
                {
                    Style = "position:fixed;inset:0;background:transparent;",
                    OnPointerDown = _ => close(),
                    Children =
                    [
                        new Div
                        {
                            Style = $"position:fixed;left:{position.X:F0}px;top:{position.Y:F0}px;min-width:168px;padding:4px;border-radius:8px;background:{bg};border:1px solid {border};box-shadow:0 6px 20px rgba(0,0,0,0.28);",
                            OnPointerDown = e => e.StopPropagation(),
                            Children =
                            [
                                MenuItem(text(MarkdownMenuCommand.Copy), hasSelection, () => _ = controller.CopyAsync()),
                                MenuItem(text(MarkdownMenuCommand.CopyAsMarkdown), hasSelection, () => _ = controller.CopyAsync(asMarkdown: true)),
                                new Div { Style = $"height:1px;margin:4px 6px;background:{border};" },
                                MenuItem(text(MarkdownMenuCommand.SelectAll), true, controller.SelectAll),
                                MenuItem(text(MarkdownMenuCommand.Find), true, () => onFind?.Invoke()),
                            ],
                        },
                    ],
                },
            ],
        };
    }

    private static string ToCss(Color c)
    {
        static int B(float v) => (int)Math.Clamp(Math.Round(v * 255), 0, 255);
        return $"rgba({B(c.R)},{B(c.G)},{B(c.B)},{c.A:F3})";
    }
}
