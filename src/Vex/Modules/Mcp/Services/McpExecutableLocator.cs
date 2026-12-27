using System;
using System.IO;
using Vex.Core.Shell;

namespace Vex.Modules.Mcp.Services;

public interface IPlatformExecutableStrategy
{
    string Platform { get; }

    string ExecutableName { get; }
}

public sealed class WindowsExecutableStrategy : IPlatformExecutableStrategy
{
    public string Platform => "windows";

    public string ExecutableName => "Vex.exe";
}

public sealed class UnixExecutableStrategy : IPlatformExecutableStrategy
{
    private readonly string _platform;

    public UnixExecutableStrategy(string platform) => _platform = platform;

    public string Platform => _platform;

    public string ExecutableName => "Vex";
}

public static class McpExecutableStrategyFactory
{
    public static IPlatformExecutableStrategy Create(string platform) => platform switch
    {
        "windows" => new WindowsExecutableStrategy(),
        "macos" => new UnixExecutableStrategy("macos"),
        "linux" => new UnixExecutableStrategy("linux"),
        _ => new UnixExecutableStrategy("unknown"),
    };

    public static IPlatformExecutableStrategy CreateForCurrentPlatform() =>
        Create(ShellRevealService.DetectPlatform());
}

public sealed class McpExecutableLocator
{
    public static McpExecutableLocator Shared { get; } = new();

    private readonly IPlatformExecutableStrategy _strategy;

    public McpExecutableLocator() : this(McpExecutableStrategyFactory.CreateForCurrentPlatform())
    {
    }

    public McpExecutableLocator(IPlatformExecutableStrategy strategy) => _strategy = strategy;

    public string Locate()
    {
        var processPath = Environment.ProcessPath;
        return string.IsNullOrWhiteSpace(processPath) ? FallbackPath() : processPath;
    }

    public string FallbackPath() => Path.Combine(AppContext.BaseDirectory, _strategy.ExecutableName);

    public static string ExecutableNameFor(string platform) =>
        McpExecutableStrategyFactory.Create(platform).ExecutableName;
}
