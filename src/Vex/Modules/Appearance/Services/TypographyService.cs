using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Vex.Modules.Appearance.Services;

public sealed record TypographyTheme(string Key, string Label, string English, string Rules, string LightColor, string DarkColor)
{
    public string BuildCss(bool dark)
    {
        var accent = dark ? DarkColor : LightColor;
        return "--typography-accent:" + accent + ";--type-decoration:" + accent + ";\n" + Rules;
    }
}

public sealed class TypographyService
{
    private readonly List<TypographyTheme> _themes = [];

    public TypographyService(string catalogPath)
    {
        if (File.Exists(catalogPath))
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var document = JsonSerializer.Deserialize<List<TypographyThemeDto>>(File.ReadAllText(catalogPath), options);
            if (document is not null)
            {
                _themes.AddRange(document.Select(dto => new TypographyTheme(
                    dto.Key, dto.Label, dto.En, dto.Rules, dto.Light, dto.Dark)));
            }
        }
    }

    public IReadOnlyList<TypographyTheme> Themes => _themes;

    public TypographyTheme? Find(string key) =>
        _themes.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    public string BuildExportCss(string key, bool dark)
    {
        var theme = Find(key) ?? _themes.FirstOrDefault();
        return theme?.BuildCss(dark) ?? string.Empty;
    }

    public (double Size, double Leading) GetWritingMetrics(string key)
    {
        var rules = Find(key)?.Rules ?? string.Empty;
        var size = 16.0;
        var leading = 1.9;
        var sizeToken = "--type-size:";
        var sizeIndex = rules.IndexOf(sizeToken, StringComparison.Ordinal);
        if (sizeIndex >= 0)
        {
            var end = rules.IndexOf("px", sizeIndex, StringComparison.Ordinal);
            if (end > sizeIndex && double.TryParse(rules.AsSpan(sizeIndex + sizeToken.Length, end - sizeIndex - sizeToken.Length), out var parsed))
            {
                size = parsed;
            }
        }
        var leadingToken = "--type-leading:";
        var leadingIndex = rules.IndexOf(leadingToken, StringComparison.Ordinal);
        if (leadingIndex >= 0)
        {
            var end = leadingIndex + leadingToken.Length;
            while (end < rules.Length && (char.IsDigit(rules[end]) || rules[end] == '.'))
            {
                end++;
            }
            if (double.TryParse(rules.AsSpan(leadingIndex + leadingToken.Length, end - leadingIndex - leadingToken.Length), out var parsedLeading))
            {
                leading = parsedLeading;
            }
        }
        return (size, leading);
    }

    private sealed class TypographyThemeDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string En { get; set; } = string.Empty;
        public string Rules { get; set; } = string.Empty;
        public string Light { get; set; } = string.Empty;
        public string Dark { get; set; } = string.Empty;
    }
}
