using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class NavigateToLineCommand : Command
{
    private static int _lastSequence;

    public NavigateToLineCommand(int line)
    {
        Line = Math.Max(1, line);
        Sequence = Interlocked.Increment(ref _lastSequence);
    }

    public int Line { get; }

    public int Sequence { get; }

    public Guid? DocumentSource { get; init; }
}
