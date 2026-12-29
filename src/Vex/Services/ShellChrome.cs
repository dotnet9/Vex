using System;

namespace Vex.Services;

public static class ShellChrome
{
    public static bool HasSystemBorder { get; } = !OperatingSystem.IsWindows() || Environment.OSVersion.Version.Build >= 22000;
}
