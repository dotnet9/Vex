using System.Windows.Input;
using CodeWF.Avalonia.Markdown.Editor.Services;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

internal sealed class MarkdownSelectionToolbarViewModel
{
    internal MarkdownSelectionToolbarViewModel(Action<MarkdownEditorAction> format, Action<string, string> apply,
        Func<string, string?> query, Action clear, Action close)
    {
        FormatCommand = new MarkdownFormattingCommand(value => { format((MarkdownEditorAction)value!); close(); });
        ClearCommand = new MarkdownFormattingCommand(_ => { clear(); close(); });
        FontSize = new("font-size", Apply, Clear, query);
        Foreground = new("color", Apply, Clear, query);
        Background = new("background-color", Apply, Clear, query);
        void Apply(string property, string value) { apply(property, value); close(); }
        void Clear() { clear(); close(); }
    }
    public ICommand FormatCommand { get; }
    public ICommand ClearCommand { get; }
    public MarkdownSpanStylePickerViewModel FontSize { get; }
    public MarkdownSpanStylePickerViewModel Foreground { get; }
    public MarkdownSpanStylePickerViewModel Background { get; }
}
