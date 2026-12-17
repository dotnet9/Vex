using System;
using System.Diagnostics;
using System.IO;

namespace Vex.Core.Shell;

public static class ShellRevealService
{
    public static string DetectPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return "windows";
        }
        if (OperatingSystem.IsMacOS())
        {
            return "macos";
        }
        if (OperatingSystem.IsLinux())
        {
            return "linux";
        }
        return "unknown";
    }

    public static string? BuildCommand(string path, string platform)
    {
        if (string.IsNullOrWhiteSpace(path) || platform is "unknown")
        {
            return null;
        }
        return platform switch
        {
            "windows" => "explorer.exe /select,\"" + path + "\"",
            "macos" => "open -R \"" + path + "\"",
            "linux" => "xdg-open \"" + (Directory.Exists(path) ? path : Path.GetDirectoryName(path) ?? path) + "\"",
            _ => null,
        };
    }

    public static bool Reveal(string path)
    {
        var platform = DetectPlatform();
        var command = BuildCommand(path, platform);
        if (command is null)
        {
            return false;
        }
        try
        {
            var parts = command.Split(' ', 2);
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = parts[0],
                    Arguments = parts.Length > 1 ? parts[1] : string.Empty,
                    UseShellExecute = true,
                },
            };
            return process.Start();
        }
        catch (Exception)
        {
            return false;
        }
    }
}
