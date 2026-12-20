using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class FindMatchNavigatedCommand : Command
{
    public FindMatchNavigatedCommand(int start, int length)
    {
        Start = start;
        Length = length;
    }

    public int Start { get; }

    public int Length { get; }

    public Guid? DocumentSource { get; init; }
}
