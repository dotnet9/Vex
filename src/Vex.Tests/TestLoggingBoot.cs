using System.Runtime.CompilerServices;
using CodeWF.Toolkit.Logging;

namespace Vex.Tests;

internal static class TestLoggingBoot
{
    internal static readonly string TestDataRoot = Path.Combine(
        Path.GetTempPath(), "vex-test-data", "vex-tests", Guid.NewGuid().ToString("N"));

    [ModuleInitializer]
    internal static void Initialize()
    {
        Directory.CreateDirectory(TestDataRoot);
        Vex.Core.Services.VexData.SetRootForTests(TestDataRoot);
        Logger.Initialize(new LoggerOptions
        {
            EnableConsole = true,
        });
        RuntimeHelpers.RunClassConstructor(typeof(AwA.Arc.ArcThemeManager).TypeHandle);
    }
}
