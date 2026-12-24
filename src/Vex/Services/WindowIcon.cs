using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using AwAUI;
using AwAUI.UI;

namespace Vex.Services;

internal interface IWindowIconApplier
{
    void ApplyTo(IntPtr windowHandle);
}

internal sealed class NullWindowIconApplier : IWindowIconApplier
{
    public void ApplyTo(IntPtr windowHandle)
    {
    }
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsWindowIconApplier : IWindowIconApplier
{
    public void ApplyTo(IntPtr windowHandle)
    {
        var icon = ExtractAssociatedIcon(windowHandle);
        if (icon == IntPtr.Zero)
        {
            return;
        }
        SendMessage(windowHandle, 0x80, IntPtr.Zero, icon);
        SendMessage(windowHandle, 0x80, new IntPtr(1), icon);
    }

    private static IntPtr ExtractAssociatedIcon(IntPtr windowHandle)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return IntPtr.Zero;
        }
        var index = IntPtr.Zero;
        return ExtractAssociatedIconW(windowHandle, exePath, ref index);
    }

    [DllImport("shell32.dll", EntryPoint = "ExtractAssociatedIconW", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractAssociatedIconW(IntPtr hInst, string path, ref IntPtr index);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}

public static class WindowIcon
{
    private static readonly IWindowIconApplier Applier = CreateApplier();

    public static void ApplyTo(Window window)
    {
        try
        {
            if (window.TryGetPlatformHandle() is { } platformHandle)
            {
                Applier.ApplyTo(platformHandle.Handle);
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[WindowIcon] {error}", error);
        }
    }

    private static IWindowIconApplier CreateApplier() =>
        OperatingSystem.IsWindows() ? new WindowsWindowIconApplier() : new NullWindowIconApplier();
}
