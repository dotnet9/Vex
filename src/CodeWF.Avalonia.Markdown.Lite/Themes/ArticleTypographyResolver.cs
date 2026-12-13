using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Themes;

public static class ArticleTypographyResolver
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, ArticleTypography> Custom = new(StringComparer.Ordinal);

    public static void Register(ArticleTypography typography)
    {
        if (string.IsNullOrWhiteSpace(typography.Key)) return;
        lock (Gate)
        {
            Custom[typography.Key] = typography;
        }
        MarkdownTypographyThemeRegistry.Register(typography.Key, typography.CreateResources);
    }

    public static bool Remove(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        lock (Gate)
        {
            return Custom.Remove(key);
        }
    }

    public static ArticleTypography? Find(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        lock (Gate)
        {
            if (Custom.TryGetValue(key, out var custom)) return custom;
        }
        return ArticleTypographyCatalog.Find(key);
    }

    public static IReadOnlyList<ArticleTypography> All
    {
        get
        {
            lock (Gate)
            {
                return Custom.Values.Concat(ArticleTypographyCatalog.All).ToList();
            }
        }
    }

        public static ArticleTypography CreateCustom(string key, string name, string accentLight, string accentDark,
        string decorationLight, string decorationDark, string font, double leading, string h2Decoration = "leftBar")
    {
        var template = ArticleTypographyCatalog.Find("Simple")
            ?? ArticleTypographyCatalog.All.First();
        var headings = template.Headings.ToArray();
        if (headings.Length > 1) headings[1] = WithHeadingStyle(headings[1], h2Decoration);
        return template with
        {
            Key = key,
            Name = name,
            EnglishName = "Custom",
            Purpose = "自定义排版",
            Recommended = false,
            LightText = accentLight,
            DarkText = accentDark,
            LightDecoration = decorationLight,
            DarkDecoration = decorationDark,
            Font = font,
            Leading = Math.Clamp(leading, 1.5, 2.4),
            Headings = headings,
        };
    }

        private static ArticleHeadingStyle WithHeadingStyle(ArticleHeadingStyle heading, string decoration)
    {
        heading = heading with
        {
            BorderColor = "var(--type-decoration)", BackgroundColor = "var(--type-decoration)",
            DashedBorder = false, Corners = null
        };
        static string Em(double size, double top, double right, double bottom, double left) => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{Math.Round(size * left, 2)},{Math.Round(size * top, 2)},{Math.Round(size * right, 2)},{Math.Round(size * bottom, 2)}");
        return decoration switch
        {
            "underline" => heading with { Border = "0,0,0,2", Padding = Em(heading.Size, 0, 0, .35, 0), Tint = 0, Radius = 0 },
            "tint" => heading with { Border = "0,0,0,0", Padding = Em(heading.Size, .4, .7, .4, .7), Tint = .1, Radius = 4 },
            "none" => heading with { Border = "0,0,0,0", Padding = "0,0,0,0", Tint = 0, Radius = 0 },
            _ => heading with { Border = "4,0,0,0", Padding = Em(heading.Size, .3, .7, .3, .7), Tint = 0, Radius = 0 },
        };
    }
}
