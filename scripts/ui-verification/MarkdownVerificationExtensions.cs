using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

internal static class MarkdownVerificationExtensions
{
    public static IEnumerable<Control> GetMarkdownTextControls(this Control root) =>
        root.GetVisualDescendants().OfType<Control>().Where(control =>
            control is SelectableTextBlock or CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView);

    public static Control FindMarkdownTextControl(this Control root, Func<string, bool> predicate) =>
        root.GetMarkdownTextControls().First(control => predicate(control.GetMarkdownPlainText()));

    public static string GetMarkdownPlainText(this Control control) => control switch
    {
        SelectableTextBlock text => text.Inlines?.Text ?? text.Text ?? string.Empty,
        CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segment => segment.PlainText,
        _ => string.Empty
    };

    public static double GetMarkdownFontSize(this Control control) => control switch
    {
        SelectableTextBlock text => text.FontSize,
        CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segment => segment.FontSize,
        _ => double.NaN
    };

    public static double GetMarkdownLineHeight(this Control control) => control switch
    {
        SelectableTextBlock text => text.LineHeight,
        CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segment => segment.LineHeight,
        _ => double.NaN
    };

    public static IBrush? GetMarkdownForeground(this Control control) => control switch
    {
        SelectableTextBlock text => text.Foreground,
        CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segment => segment.Foreground,
        _ => null
    };
}
