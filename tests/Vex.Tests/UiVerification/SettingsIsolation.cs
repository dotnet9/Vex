namespace Vex.Tests.UiVerification;

internal static class SettingsIsolation
{
    internal static string StorePath { get; } = Path.Combine(
        Path.GetTempPath(), "vex-settings-itest", Guid.NewGuid().ToString("N"), "settings.json");

    public static void Begin()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = StorePath;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
    }

    public static void End()
    {
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = string.Empty;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
        var folder = new DirectoryInfo(Path.GetDirectoryName(StorePath)!);
        TestDirectory.Delete(folder);
    }
}
