using global::Avalonia.Markup.Xaml;

namespace CodeWF.Avalonia.Markdown.Themes;

public class MarkdownFullThemes : MarkdownThemes
{
    public MarkdownFullThemes()
    {
        
        AvaloniaXamlLoader.Load(this);
    }

        public override string? TypographyTheme
    {
        get => base.TypographyTheme;
        set => base.TypographyTheme = value;
    }

        public override string? TypographySize
    {
        get => base.TypographySize;
        set => base.TypographySize = value;
    }
}
