using System;
using System.IO;
using AwAUI.UI;

namespace Vex.Services;

public static class WindowIcon
{
    public static void ApplyTo(Window window)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.ico");
            if (!File.Exists(path)) return;
            window.Icon = AwAUI.Imaging.IcoCodec.Load(path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WindowIcon] {error}", error);
        }
    }
}
