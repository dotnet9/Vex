using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Interactivity;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;

namespace CodeWF.Avalonia.Markdown.Mermaid;

public sealed class MermaidEditing : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<MermaidEditing, MarkdownViewer, bool>("IsEnabled");

    public static bool GetIsEnabled(MarkdownViewer viewer) => viewer.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(MarkdownViewer viewer, bool value) => viewer.SetValue(IsEnabledProperty, value);

        public static void CommitPendingEdits(MarkdownViewer viewer)
    {
        foreach (var diagram in viewer.GetVisualDescendants().OfType<MermaidDiagramView>().ToArray()) diagram.Commit();
        foreach (var image in viewer.GetVisualDescendants().OfType<MarkdownImage>().ToArray()) image.CommitPendingSourceEdit();
    }

    public static readonly RoutedEvent<MermaidEditEventArgs> EditCommittedEvent =
        RoutedEvent.Register<MermaidEditing, MermaidEditEventArgs>("EditCommitted", RoutingStrategies.Bubble);

    public static void AddEditCommittedHandler(Interactive target, EventHandler<MermaidEditEventArgs> handler) =>
        target.AddHandler(EditCommittedEvent, handler);
    public static void RemoveEditCommittedHandler(Interactive target, EventHandler<MermaidEditEventArgs> handler) =>
        target.RemoveHandler(EditCommittedEvent, handler);
}

public sealed class MermaidEditEventArgs(string originalMarkdown, string markdown, int start)
    : RoutedEventArgs(MermaidEditing.EditCommittedEvent)
{
    public string OriginalMarkdown { get; } = originalMarkdown;
    public string Markdown { get; } = markdown;
    public int Start { get; } = start;
}
