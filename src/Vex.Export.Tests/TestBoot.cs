using System.Runtime.CompilerServices;

namespace Lang.WorkbenchView.ExportTests;

internal static class TestBoot
{
    internal static readonly string TestDataRoot = Path.Combine(
        Path.GetTempPath(), "vex-test-data", "vex-export-tests", Guid.NewGuid().ToString("N"));

    [ModuleInitializer]
    internal static void Initialize()
    {
        Directory.CreateDirectory(TestDataRoot);
        Vex.Core.Services.VexData.SetRootForTests(TestDataRoot);
        RuntimeHelpers.RunClassConstructor(typeof(AwA.Arc.ArcThemeManager).TypeHandle);
    }
}
