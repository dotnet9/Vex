using System;
using System.Diagnostics;
using CodeWF.Toolkit.Logging;

namespace Vex.Core.Shell;

public static class ShellOpenService
{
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
}
