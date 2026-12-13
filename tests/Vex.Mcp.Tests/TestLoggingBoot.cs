using CodeWF.Toolkit.Logging;

namespace Vex.Mcp.Tests;

internal static class TestLoggingBoot
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize() =>
        Logger.Initialize(new LoggerOptions
        {
            MinimumLevel = Microsoft.Extensions.Logging.LogLevel.Warning,
            EnableConsole = false,
        });
}
