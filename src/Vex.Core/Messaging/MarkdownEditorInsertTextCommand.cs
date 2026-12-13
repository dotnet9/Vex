namespace Vex.Core.Messaging;

public sealed class MarkdownEditorInsertTextCommand : CodeWF.Toolkit.EventBus.Command
{
    public MarkdownEditorInsertTextCommand(string text)
    {
        Text = text;
    }

    public string Text { get; }
}
