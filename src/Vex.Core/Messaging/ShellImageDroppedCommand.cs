namespace Vex.Core.Messaging;

public sealed class ShellImageDroppedCommand : CodeWF.Toolkit.EventBus.Command
{
    public ShellImageDroppedCommand(string sourcePath)
    {
        SourcePath = sourcePath;
    }

    public string SourcePath { get; }
}
