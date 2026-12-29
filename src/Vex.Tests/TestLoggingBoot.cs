using System.Runtime.CompilerServices;
using CodeWF.Toolkit.Logging;

namespace Vex.Tests;

internal static class TestLoggingBoot
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        Logger.Initialize(new LoggerOptions
        {
            EnableConsole = true,
        });
        RuntimeHelpers.RunClassConstructor(typeof(AwA.Arc.ArcThemeManager).TypeHandle);
    }
}
