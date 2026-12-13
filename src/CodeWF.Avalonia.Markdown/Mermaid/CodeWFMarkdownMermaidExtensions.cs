using CodeWF.Avalonia.Markdown.Controls;

namespace CodeWF.Avalonia.Markdown.Mermaid;

public static class CodeWFMarkdownMermaidExtensions
{
    private static readonly object RegistrationLock = new();
    private static bool _registered;

    public static MarkdownViewer UseMermaid(this MarkdownViewer viewer)
    {
        EnsureRegistered();
        return viewer;
    }

    public static void EnsureRegistered()
    {
        lock (RegistrationLock)
        {
            if (_registered)
            {
                return;
            }

            MarkdownViewer.RegisterBlockRenderer(new MermaidBlockRenderer());
            _registered = true;
        }
    }
}
