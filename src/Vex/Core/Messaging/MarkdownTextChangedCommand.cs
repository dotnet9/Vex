using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class MarkdownTextChangedCommand : Command
{
    public MarkdownTextChangedCommand(string markdown, int lineCount)
    {
        Markdown = markdown;
        LineCount = lineCount;
    }

    public string Markdown { get; }

    public int LineCount { get; }
}
