using System;
using System.IO;
using AwAUI.Graphics;
using AwAUI.Imaging;

namespace Vex;

public static class AppIcon
{
    private static Bitmap? _cached;

    public static Bitmap? TryLoad()
    {
        if (_cached is { } cached)
        {
            return cached;
        }
        foreach (var relative in new[] { Path.Combine("Assets", "logo.png"), "logo.png" })
        {
            var candidate = Path.Combine(AppContext.BaseDirectory, relative);
            if (File.Exists(candidate) is false)
            {
                continue;
            }
            try
            {
                _cached = PngCodec.Load(candidate);
                return _cached;
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[AppIcon] {error}", error);
                return null;
            }
        }
        return null;
    }
}
