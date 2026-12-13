using AvaloniaEdit;

namespace CodeWF.Avalonia.Markdown.Editor.Services;

public delegate void MarkdownEditorSearchResultHandler(string message, int currentIndex, int totalCount);

public interface IMarkdownEditorSearchService
{
    void Search(
        TextEditor editor,
        MarkdownEditorSearchCommand command,
        Action<Action> runTextMutation,
        MarkdownEditorSearchResultHandler report);
}
