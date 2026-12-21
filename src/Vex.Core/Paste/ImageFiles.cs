using System;
using System.Collections.Frozen;
using System.IO;
using System.Linq;

namespace Vex.Core.Paste;

public static class ImageFiles
{
    public static readonly FrozenSet<string> Extensions = new[]
        { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg", ".avif" }
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsImage(string path) => Extensions.Contains(Path.GetExtension(path));

    public static string EscapeRelativePath(string relativePath)
    {
        var segments = relativePath.Replace('\\', '/').Split('/');
        return string.Join("/", segments.Select(Uri.EscapeDataString));
    }
}
