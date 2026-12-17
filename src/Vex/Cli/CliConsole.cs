using System.Runtime.InteropServices;

namespace Vex.Cli;

internal static class CliConsole
{
    private const uint AttachParentProcess = 0xFFFFFFFF;

    public static void Attach()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            AttachConsole(AttachParentProcess);
        }
        catch
        {
            
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint process);
}
