using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace Vex.Modules.Shell.Services;

public sealed class ShellDroppedPathReader : IShellDroppedPathReader
{
    public string? GetFirstLocalFile(DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles();
        if (files is null)
        {
            return null;
        }

        foreach (var item in files)
        {
            var path = item.TryGetLocalPath();
            if (IsAvailableLocalFile(path))
            {
                return path;
            }
        }

        return null;
    }

    private static bool IsAvailableLocalFile(string? path)
    {
        
        return !string.IsNullOrWhiteSpace(path) && File.Exists(path);
    }

        public static bool IsSupportedImage(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif"
            or ".bmp" or ".webp" or ".svg" or ".ico" or ".tif" or ".tiff" or ".avif";
    }
}
