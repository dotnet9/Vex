using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using CodeWF.Toolkit.Logging;

namespace Vex.Core.Shell;

public static class ShellOpenService
{
    private static readonly IShellFileLocator Locator = ShellFileLocatorFactory.Create();

    public static bool Open(string pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl))
        {
            return false;
        }
        try
        {
            using var process = Process.Start(new ProcessStartInfo(pathOrUrl) { UseShellExecute = true });
            return process is not null;
        }
        catch (Exception error)
        {
            Logger.Warn($"[ShellOpen] {error.Message}", error);
            return false;
        }
    }

    public static bool Locate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        try
        {
            return Locator.Locate(path);
        }
        catch (Exception error)
        {
            Logger.Warn($"[ShellLocate] {error.Message}", error);
            return false;
        }
    }
}

public interface IShellFileLocator
{
    bool Locate(string path);
}

public sealed class NullShellFileLocator : IShellFileLocator
{
    public static readonly NullShellFileLocator Instance = new();

    public bool Locate(string path) => false;
}

public sealed class WindowsShellFileLocator : IShellFileLocator
{
    public bool Locate(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = "/select,\"" + full + "\"",
            UseShellExecute = true
        });
        return process is not null;
    }
}

public sealed class MacShellFileLocator : IShellFileLocator
{
    public bool Locate(string path)
    {
        using var process = Process.Start(new ProcessStartInfo("open") { ArgumentList = { "-R", path }, UseShellExecute = false });
        return process is not null;
    }
}

public sealed class LinuxShellFileLocator : IShellFileLocator
{
    public bool Locate(string path)
    {
        var folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
        if (string.IsNullOrEmpty(folder)) return false;
        using var process = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        return process is not null;
    }
}

public static class ShellFileLocatorFactory
{
    public static IShellFileLocator Create()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return new WindowsShellFileLocator();
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return new MacShellFileLocator();
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)) return new LinuxShellFileLocator();
        return NullShellFileLocator.Instance;
    }
}
