using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class DocumentPathRevealRequestedCommand : Command
{
    public DocumentPathRevealRequestedCommand(string path)
    {
        Path = path;
    }

    public string Path { get; }
}
