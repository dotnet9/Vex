using System.Runtime.CompilerServices;

namespace Vex.Core.Tests;

internal static class TestSettingsGuard
{
    internal static readonly string ProcessDefaultPath = Path.Combine(
        Path.GetTempPath(), "vex-core-settings-tests", Guid.NewGuid().ToString("N"), "settings.json");

    internal static readonly string TestDataRoot = Path.Combine(
        Path.GetTempPath(), "vex-test-data", "vex-core-tests", Guid.NewGuid().ToString("N"));

    [ModuleInitializer]
    internal static void UseProcessDefault()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProcessDefaultPath)!);
        Vex.Core.Services.VexData.SetRootForTests(TestDataRoot);
        Vex.Core.Services.AppSettingsStore.ConfigFilePathOverride = ProcessDefaultPath;
        Vex.Core.Services.AppSettingsStore.ResetForTests();
    }
}
