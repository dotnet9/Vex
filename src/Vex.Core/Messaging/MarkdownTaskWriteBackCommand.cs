namespace Vex.Core.Messaging;

public sealed class MarkdownTaskWriteBackCommand : CodeWF.Toolkit.EventBus.Command
{
    public MarkdownTaskWriteBackCommand(string markdown, int start, int length)
    {
        Markdown = markdown;
        Start = start;
        Length = length;
    }

    public string Markdown { get; }

        public int Start { get; }

        public int Length { get; }
}
