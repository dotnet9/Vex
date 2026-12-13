using Avalonia.Controls;
using Avalonia.VisualTree;

internal static class MarkdownVerificationExtensions
{
    public static Control FindMarkdownTextControl(this Control root, Func<string, bool> predicate) =>
        root.GetVisualDescendants().OfType<Control>().First(control =>
            control switch
            {
                SelectableTextBlock text => predicate(text.Inlines?.Text ?? text.Text ?? string.Empty),
                CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segment => predicate(segment.PlainText),
                _ => false
            });
}
