using System.Runtime.CompilerServices;

namespace Vex.Core.Tests;

internal static class TestSettingsGuard
{
    internal static readonly string ProcessDefaultPath = Path.Combine(
        Path.GetTempPath(), "vex-core-settings-tests", Guid.NewGuid().ToString("N"), "settings.json");

    [ModuleInitializer]
    internal static void UseProcessDefault()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProcessDefaultPath)!);
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = ProcessDefaultPath;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
    }
}
