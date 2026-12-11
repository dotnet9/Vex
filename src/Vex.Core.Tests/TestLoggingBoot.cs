using CodeWF.Toolkit.Logging;

namespace Vex.Core.Tests;

/// <summary>测试进程的日志组件自举：catch 诊断日志（Logger.Warn/Debug）在宿主未
/// Initialize 的测试环境里直接调用会抛 InvalidOperationException——模块加载时以
/// 最小配置初始化（不写文件、不打控制台），保证诊断写入为 no-op 安全。</summary>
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
