using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class RestoreCaretCommand : Command
{
    public RestoreCaretCommand(int offset, int length)
    {
        Offset = offset;
        Length = length;
    }

    public int Offset { get; }

    public int Length { get; }

    public Guid? DocumentSource { get; init; }
}
