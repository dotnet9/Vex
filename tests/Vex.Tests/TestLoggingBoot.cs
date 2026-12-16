using CodeWF.Toolkit.Logging;

namespace Vex.Tests;

internal static class TestLoggingBoot
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize() =>
        Logger.Initialize(new LoggerOptions
        {
            EnableConsole = false,
        });
}
