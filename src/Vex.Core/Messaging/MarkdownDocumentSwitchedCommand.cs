using CodeWF.Toolkit.EventBus;

namespace Vex.Core.Messaging;

public sealed class MarkdownDocumentSwitchedCommand : Command
{
    public MarkdownDocumentSwitchedCommand(string fileName) => FileName = fileName;

    public string FileName { get; }
}
