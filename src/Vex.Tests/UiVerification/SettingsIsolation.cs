using System.Runtime.CompilerServices;

namespace Vex.Tests.UiVerification;

internal static class SettingsIsolation
{
    private static readonly string ProcessDefaultPath = Path.Combine(
        Path.GetTempPath(), "vex-settings-tests", Guid.NewGuid().ToString("N"), "settings.json");
    internal static string StorePath { get; } = Path.Combine(
        Path.GetTempPath(), "vex-settings-itest", Guid.NewGuid().ToString("N"), "settings.json");

    [ModuleInitializer]
    internal static void UseProcessDefault()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProcessDefaultPath)!);
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = ProcessDefaultPath;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
    }

    public static void Begin()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = StorePath;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
    }

    public static void End()
    {
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = ProcessDefaultPath;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
        var folder = new DirectoryInfo(Path.GetDirectoryName(StorePath)!);
        TestDirectory.Delete(folder);
    }
}
