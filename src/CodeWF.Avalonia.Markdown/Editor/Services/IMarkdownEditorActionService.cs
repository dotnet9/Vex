using AvaloniaEdit;

namespace CodeWF.Avalonia.Markdown.Editor.Services;

public interface IMarkdownEditorActionService
{
    Task ExecuteAsync(TextEditor editor, MarkdownEditorAction action, Action<Action> runTextMutation);

        void ExecuteSpan(TextEditor editor, string property, string value, Action<Action> runTextMutation);
}
