using global::Avalonia;
using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Rendering;

public sealed record MarkdownImageEditSpan(int Start, int Length);

public sealed class MarkdownImageEdit : AvaloniaObject
{
    public static readonly AttachedProperty<MarkdownImageEditSpan?> SourceSpanProperty =
        AvaloniaProperty.RegisterAttached<MarkdownImageEdit, Control, MarkdownImageEditSpan?>("SourceSpan");

    public static MarkdownImageEditSpan? GetSourceSpan(Control control) => control.GetValue(SourceSpanProperty);

    public static void SetSourceSpan(Control control, MarkdownImageEditSpan? value) =>
        control.SetValue(SourceSpanProperty, value);
}
