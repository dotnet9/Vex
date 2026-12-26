using System.Runtime.InteropServices;

namespace Vex.Git;

public static class RepoPaths
{
    public static string Resolve(string path)
    {
        if (!Path.IsPathRooted(path) || OperatingSystem.IsWindows())
        {
            return path;
        }
        var full = Path.GetFullPath(path);
        return RealPath(full) ?? ResolveExistingAncestor(full);
    }

    private static string ResolveExistingAncestor(string full)
    {
        var existing = Path.GetDirectoryName(full);
        while (!string.IsNullOrEmpty(existing))
        {
            var resolved = RealPath(existing);
            if (resolved is not null)
            {
                var tail = full[existing.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return Path.Combine(resolved, tail);
            }
            var parent = Path.GetDirectoryName(existing);
            if (parent == existing)
            {
                break;
            }
            existing = parent;
        }
        return full;
    }

    [DllImport("libc", SetLastError = true)]
    private static extern IntPtr realpath(string path, IntPtr buffer);

    [DllImport("libc")]
    private static extern void free(IntPtr pointer);

    private static string? RealPath(string path)
    {
        var pointer = realpath(path, IntPtr.Zero);
        if (pointer == IntPtr.Zero)
        {
            return null;
        }
        try
        {
            return Marshal.PtrToStringUTF8(pointer);
        }
        finally
        {
            free(pointer);
        }
    }
}
