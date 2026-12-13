using global::Avalonia.Controls;
using global::Avalonia.Media;

namespace CodeWF.Avalonia.Markdown.Rendering;

public delegate Control? MarkdownCodeHighlighter(
    string code,
    string language,
    bool isDark,
    FontFamily fontFamily,
    double fontSize,
    double lineHeight,
    MarkdownCodeHighlightSession? session,
    Func<bool>? hasGlobalSelection,
    Func<Task>? copySelectionAsync);

public static class MarkdownCodeChunking
{
        public const int ThresholdLines = 200;

        public const int LinesPerChunk = 128;
}

public interface IMarkdownCodeBodyUpdate
{
    bool TryUpdate(string code);
}
