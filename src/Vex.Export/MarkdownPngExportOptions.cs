namespace Vex.Export;

public sealed record MarkdownPngExportOptions(
    int Width = 900,
    int Height = 1200,
    double Scale = 1,
    bool DarkTheme = false,
    string Title = "Markdown Export");
