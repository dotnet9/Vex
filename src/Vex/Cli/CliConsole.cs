using System.Runtime.InteropServices;

namespace Vex.Cli;

/// <summary>
/// WinExe 从控制台启动时 stdout 未接终端，附加父控制台后 Console 输出才可见；
/// 重定向（管道/文件）不依赖本调用。
/// </summary>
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
            // 无父控制台（如由资源管理器启动）时忽略，输出仅经重定向可见。
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint process);
}
