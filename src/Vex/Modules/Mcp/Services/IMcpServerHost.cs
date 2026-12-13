namespace Vex.Modules.Mcp.Services;

public enum McpServerState
{
    Stopped,
    Running,
    Faulted
}

public interface IMcpServerHost
{
    bool IsRunning { get; }

    McpServerState State { get; }

    string StatusText { get; }

    event EventHandler? StatusChanged;

    Task ApplySettingsAsync();

    Task StopAsync();
}
