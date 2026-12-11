using CodeWF.Toolkit.Logging;

namespace Vex.Mcp.Tests;

/// <summary>测试进程的日志组件自举：catch 诊断日志在宿主未 Initialize 的测试环境
/// 直接调用会抛——模块加载时以最小配置初始化（不写文件、不打控制台）。</summary>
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
