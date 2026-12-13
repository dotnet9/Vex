using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Input;

namespace CodeWF.Avalonia.MindView.Controls;

internal static class MindMapCursors
{
    private static Cursor? _grab;
    private static Cursor? _grabbing;
    private static bool _initialized;

    
    private static readonly PixelPoint GrabHotspot = new(11, 2);
    private static readonly PixelPoint GrabbingHotspot = new(14, 18);

        public static Cursor? Grab => Initialize();

        public static Cursor? Grabbing => Initialize();

    private static Cursor? Initialize()
    {
        if (_initialized) return _grab;
        _initialized = true;
        if (!OperatingSystem.IsWindows()) return null;
        _grab = Load("grab.png", GrabHotspot);
        _grabbing = Load("grabbing.png", GrabbingHotspot);
        return _grab;
    }

    private static Cursor? Load(string name, PixelPoint hotspot)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri($"avares://CodeWF.Avalonia.MindView/Assets/Cursors/{name}"));
            return new Cursor(new Bitmap(stream), hotspot);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MindMapCursors] {ex}", ex);
            return null;
        }
    }
}
