using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Vex.Modules.Appearance.Services;

public sealed record PaletteColors(string Paper, string Surface, string Ink, string Accent)
{
    [JsonIgnore]
    public bool IsValid => Valid(Paper) && Valid(Surface) && Valid(Ink) && Valid(Accent);

    private static bool Valid(string? color) => color is { Length: 7 } && color[0] == '#' &&
        color.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") == -1;

    public string Sample() => $"--sample-paper:{Paper};--sample-panel:{Surface};--sample-fg:{Ink};--sample-accent:{Accent};";

    public string Styles() =>
        $"--paper:{Paper};--field:{Paper};--editor-bg:{Paper};--elevated:{Paper};--surface:{Paper};" +
        $"--panel:{Surface};--sidebar:{Surface};--statusbar-bg:{Surface};--bg:{Surface};--splitter:{Surface};" +
        $"--fg:{Ink};--value:{Ink};--editor-fg:{Ink};--accent:{Accent};" +
        $"--muted:color-mix(in srgb,{Ink} 66%,{Paper});--line:color-mix(in srgb,{Ink} 13%,{Paper});" +
        $"--accent-soft:color-mix(in srgb,{Accent} 10%,{Paper});--hover:color-mix(in srgb,{Ink} 5%,{Paper});";
}

public sealed record CustomPalette(string Key, string Name, string Note, PaletteColors Light, PaletteColors Dark)
{
    [JsonIgnore]
    public bool IsValid => KeyIsValid(Key) && !string.IsNullOrWhiteSpace(Name)
        && Light?.IsValid == true && Dark?.IsValid == true;

    public static bool KeyIsValid(string? key) => key is not null && (
        Guid.TryParseExact(key, "N", out _)
        || (key.StartsWith("user:", StringComparison.Ordinal) && key[5..].All(char.IsAsciiHexDigit)));

    public PaletteColors Colors(bool dark) => dark ? Dark : Light;
}
