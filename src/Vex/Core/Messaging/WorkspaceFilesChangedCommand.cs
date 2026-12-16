using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class WorkspaceFilesChangedCommand : Command
{
    public WorkspaceFilesChangedCommand(string rootPath)
    {
        RootPath = rootPath;
    }

    public string RootPath { get; }
}
