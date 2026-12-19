using Avalonia;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public sealed class MarkdownLinkContextEventArgs
{
    public required string Url { get; init; }

    public string? LinkText { get; init; }

    public required Visual Source { get; init; }

    public required Point Position { get; init; }
}
