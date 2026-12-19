using AwAUI.Platform;

namespace Vex.Services;

public static class CornerHitResolver
{
    public const double CornerSize = 16;

    public static WindowHitTestKind Resolve(double x, double y, double width, double height, double cornerSize = CornerSize)
    {
        var top = y <= cornerSize;
        var bottom = y >= height - cornerSize;
        var left = x <= cornerSize;
        var right = x >= width - cornerSize;
        if (top && left) return WindowHitTestKind.ResizeNorthWest;
        if (top && right) return WindowHitTestKind.ResizeNorthEast;
        if (bottom && left) return WindowHitTestKind.ResizeSouthWest;
        if (bottom && right) return WindowHitTestKind.ResizeSouthEast;
        return WindowHitTestKind.Default;
    }
}
