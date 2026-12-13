using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class MarkdownReadingPositionChangedCommand(int line) : Command
{
    public int Line { get; } = Math.Max(1, line);
}
