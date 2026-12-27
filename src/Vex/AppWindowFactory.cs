using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Services;

namespace Vex;

public static class AppWindowFactory
{
    public static WindowOptions CreateMainOptions(string title) => new()
    {
        Title = title,
        Size = new AwAUI.Size(1180, 760),
        Decorations = WindowDecorations.ExtendClientArea,
        Icon = AppIcon.TryLoad(),
    };

    public static WindowOptions CreateWorkbenchOptions(string title) => new()
    {
        Title = title,
        Size = new AwAUI.Size(1180, 760),
        Decorations = WindowDecorations.ExtendClientArea,
        Icon = AppIcon.TryLoad(),
    };

    public static void AttachWindowChrome(Window window)
    {
        window.NonClientHitTest = point =>
            CornerHitResolver.Resolve(
                point.X, point.Y, window.ClientSize.Width, window.ClientSize.Height);
        window.Opened += _ => WindowIcon.ApplyTo(window);
    }
}
