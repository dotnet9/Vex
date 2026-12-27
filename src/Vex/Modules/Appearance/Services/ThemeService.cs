using System;
using System.Collections.Generic;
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
    private string _palette = "teal";
    private bool _systemDark;

    public string Mode { get; private set; } = "light";
    public string Density { get; private set; } = "normal";
    public string MarkdownDensity { get; private set; } = "normal";

    public void SetMarkdownDensity(string density)
    {
        if (density == MarkdownDensity || density is not ("compact" or "normal" or "relaxed")) return;
        MarkdownDensity = density;
        ThemeChanged?.Invoke();
    }
    public CustomPalette[] CustomPalettes { get; private set; } = [];
    public CustomPalette? CurrentCustom => CustomPalettes.FirstOrDefault(p => p.Key == Palette);

    public void RestorePalettes(CustomPalette[]? palettes)
    {
        CustomPalettes = palettes?.Where(p => p?.IsValid == true).DistinctBy(p => p.Key).ToArray() ?? [];
    }

    public void LoadCustomPalettes(string? persisted)
    {
        if (string.IsNullOrWhiteSpace(persisted)) return;
        var palettes = new System.Collections.Generic.List<CustomPalette>();
        foreach (var record in persisted.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var fields = record.Split('|');
            if (fields.Length != 11) continue;
            var palette = new CustomPalette(fields[0], fields[1], fields[2],
                new PaletteColors(fields[3], fields[4], fields[5], fields[6]),
                new PaletteColors(fields[7], fields[8], fields[9], fields[10]));
            if (palette.IsValid) palettes.Add(palette);
        }
        CustomPalettes = palettes.DistinctBy(p => p.Key).ToArray();
    }

    public string CustomPalettesBlob => string.Join(';', CustomPalettes.Select(palette => string.Join('|',
        palette.Key, palette.Name, palette.Note ?? string.Empty,
        palette.Light.Paper, palette.Light.Surface, palette.Light.Ink, palette.Light.Accent,
        palette.Dark.Paper, palette.Dark.Surface, palette.Dark.Ink, palette.Dark.Accent)));

    public IReadOnlyList<PaletteAuditIssue> AuditCustomPalette(PaletteColors light, PaletteColors dark) =>
        [.. PaletteAudit.Issues(light, dark: false), .. PaletteAudit.Issues(dark, dark: true)];

    public bool SavePalette(CustomPalette palette)
    {
        if (!palette.IsValid) return false;
        CustomPalettes = [.. CustomPalettes.Where(p => p.Key != palette.Key), palette];
        if (Palette == palette.Key) ThemeChanged?.Invoke();
        else SetPalette(palette.Key);
        return true;
    }

    public void RemoveCustom(string key)
    {
        CustomPalettes = CustomPalettes.Where(p => p.Key != key).ToArray();
        if (Palette == key) SetPalette("indigo");
        else ThemeChanged?.Invoke();
    }

    public void SetDensity(string density)
    {
        if (density == Density || density is not ("compact" or "normal" or "relaxed")) return;
        Density = density;
        ThemeChanged?.Invoke();
    }

    public void SetSystemDark(bool dark)
    {
        if (_systemDark == dark) return;
        _systemDark = dark;
        if (Mode == "system") Set("system");
    }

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
            if ((PaletteKeys.Contains(value) || CustomPalettes.Any(p => p.Key == value)) && SetProperty(ref _palette, value))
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
        SetPalette(PaletteKeys[(index + 1) % PaletteKeys.Length]);
    }

    public bool IsDark => Theme == "dark";

    public void Toggle()
    {
        Set(IsDark ? "light" : "dark");
    }

    public void Set(string theme)
    {
        if (theme is not ("light" or "dark" or "system"))
        {
            throw new ArgumentOutOfRangeException(nameof(theme), theme, null);
        }
        var modeChanged = theme != Mode;
        Mode = theme;
        if (Mode == "system") theme = _systemDark ? "dark" : "light";
        AwA.Arc.ArcTheme.Apply(options => options.Dark(theme == "dark").Accent(
            ArcAccents.TryGetValue(Palette, out var preset) ? preset : AwA.Arc.ArcAccentPreset.Neutral));
        if (modeChanged && Theme == theme) ThemeChanged?.Invoke();
        Theme = theme;
    }
}
