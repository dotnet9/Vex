using System;
using System.Runtime.InteropServices;

namespace Vex.Services;

internal interface IImeInspector
{
    string Snapshot();
}

internal sealed class NullImeInspector : IImeInspector
{
    public string Snapshot() => "platform=other";
}

internal sealed class WindowsImeInspector : IImeInspector
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("imm32.dll")]
    private static extern IntPtr ImmGetContext(IntPtr hwnd);

    [DllImport("imm32.dll")]
    private static extern bool ImmGetOpenStatus(IntPtr himc);

    [DllImport("imm32.dll")]
    private static extern bool ImmReleaseContext(IntPtr hwnd, IntPtr himc);

    public string Snapshot()
    {
        var hwnd = GetFocus();
        if (hwnd == IntPtr.Zero) return "focus=none";
        var himc = ImmGetContext(hwnd);
        if (himc == IntPtr.Zero)
        {
            return $"hwnd=0x{hwnd.ToInt64():X} himc=none layout=0x{GetKeyboardLayout(0).ToInt64():X}";
        }
        var open = ImmGetOpenStatus(himc);
        ImmReleaseContext(hwnd, himc);
        return $"hwnd=0x{hwnd.ToInt64():X} himc=ok open={(open ? "yes" : "no")} layout=0x{GetKeyboardLayout(0).ToInt64():X}";
    }
}

internal static class ImeDiagnostics
{
    private static readonly IImeInspector Inspector = OperatingSystem.IsWindows() ? new WindowsImeInspector() : new NullImeInspector();

    private static DateTimeOffset _lastUtc = DateTimeOffset.MinValue;

    public static void LogSnapshot(string tag, bool force = false)
    {
        var now = DateTimeOffset.UtcNow;
        if (!force && now - _lastUtc < TimeSpan.FromMilliseconds(1500)) return;
        _lastUtc = now;
        CodeWF.Toolkit.Logging.Logger.Warn($"[ImeDiag:{tag}] {Inspector.Snapshot()}");
    }
}
