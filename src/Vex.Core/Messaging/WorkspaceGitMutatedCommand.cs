using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class WorkspaceGitMutatedCommand : Command
{
    public WorkspaceGitMutatedCommand(string? workspaceRootPath) => WorkspaceRootPath = workspaceRootPath;

    public string? WorkspaceRootPath { get; }
}
