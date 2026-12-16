using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class MarkdownDocumentChangedCommand : Command
{
    public MarkdownDocumentChangedCommand(string? filePath, string markdown, bool isNew)
    {
        FilePath = filePath;
        Markdown = markdown;
        IsNew = isNew;
    }

    public string? FilePath { get; }

    public string Markdown { get; }

    public bool IsNew { get; }
}
