namespace CodeWF.Avalonia.Markdown.Editor.Services;

public sealed class MarkdownEditorOptions
{
        public string LinkUrlPlaceholder { get; set; } = "https://example.com";

        public string ImageTargetPlaceholder { get; set; } = "image.png";

        public string CodeFenceLanguage { get; set; } = "csharp";

        public bool EnableAutoPair { get; set; } = true;

        public bool ShowLineNumbers { get; set; } = true;

        public double FontSize { get; set; } = 15d;
}
