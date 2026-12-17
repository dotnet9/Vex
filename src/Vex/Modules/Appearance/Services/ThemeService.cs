using System;
using System.Linq;
using AwAUI.Mvvm;

namespace Vex.Modules.Appearance.Services;

public sealed class ThemeService : ObservableObject
{
    public static readonly string[] PaletteKeys =
    [
        "graphite", "indigo", "teal", "pine", "sky", "amber", "crimson", "violet", "terracotta",
    ];

    private static readonly System.Collections.Generic.Dictionary<string, AwA.Arc.ArcAccentPreset> ArcAccents = new()
    {
        ["graphite"] = AwA.Arc.ArcAccentPreset.Neutral,
        ["indigo"] = AwA.Arc.ArcAccentPreset.Violet,
        ["teal"] = AwA.Arc.ArcAccentPreset.Green,
        ["pine"] = AwA.Arc.ArcAccentPreset.Green,
        ["sky"] = AwA.Arc.ArcAccentPreset.Blue,
        ["amber"] = AwA.Arc.ArcAccentPreset.Amber,
        ["crimson"] = AwA.Arc.ArcAccentPreset.Coral,
        ["violet"] = AwA.Arc.ArcAccentPreset.Violet,
        ["terracotta"] = AwA.Arc.ArcAccentPreset.Orange,
    };

    private string _theme = "light";
    private string _palette = "graphite";

    public event Action? ThemeChanged;

    public string Theme
    {
        get => _theme;
        private set
        {
            if (SetProperty(ref _theme, value))
            {
                ThemeChanged?.Invoke();
            }
        }
    }

    public string Palette
    {
        get => _palette;
        private set
        {
            if (PaletteKeys.Contains(value) && SetProperty(ref _palette, value))
            {
                ThemeChanged?.Invoke();
            }
        }
    }

    public void SetPalette(string palette)
    {
        Palette = palette;
        if (ArcAccents.TryGetValue(palette, out var preset))
        {
            AwA.Arc.ArcTheme.Apply(theme => theme.Dark(IsDark).Accent(preset));
        }
    }

    public void CyclePalette()
    {
        var index = Array.IndexOf(PaletteKeys, _palette);
        Palette = PaletteKeys[(index + 1) % PaletteKeys.Length];
    }

    public bool IsDark => Theme == "dark";

    public void Toggle()
    {
        Theme = IsDark ? "light" : "dark";
        AwA.Arc.ArcTheme.Apply(theme => theme.Dark(IsDark).Accent(
            ArcAccents.TryGetValue(Palette, out var preset) ? preset : AwA.Arc.ArcAccentPreset.Neutral));
    }

    public void Set(string theme)
    {
        if (theme is not ("light" or "dark"))
        {
            throw new ArgumentOutOfRangeException(nameof(theme), theme, "主题仅支持 light / dark。");
        }
        Theme = theme;
    }
}
