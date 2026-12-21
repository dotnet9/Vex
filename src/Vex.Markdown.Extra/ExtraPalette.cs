using Mermaider.Models;

using MermaidRenderOptions = Mermaider.Models.RenderOptions;

namespace Vex.ExtraDiagrams;

public sealed class ExtraPalette
{
    public const string BgToken = "var(--bg)";
    public const string NodeFill = "var(--_node-fill)";
    public const string NodeStroke = "var(--_node-stroke)";
    public const string GroupFill = "var(--_group-fill)";
    public const string GroupHdr = "var(--_group-hdr)";
    public const string GroupStroke = "var(--_group-stroke)";
    public const string InnerStroke = "var(--_inner-stroke)";
    public const string Line = "var(--_line)";
    public const string LineSoft = "var(--_line-soft)";
    public const string LineStrong = "var(--_line-strong)";
    public const string Text = "var(--_text)";
    public const string TextSec = "var(--_text-sec)";
    public const string TextMuted = "var(--_text-muted)";
    public const string AccentToken = "var(--accent)";
    public const string AccentFill = "var(--_accent-fill)";
    public const string AccentStroke = "var(--_accent-stroke)";
    public const string AccentText = "var(--_accent-text)";

    public string Bg { get; }
    public string Fg { get; }
    public string Accent { get; }

        public string[] DataTypes { get; }

    private readonly Rgb _bgRgb;
    private readonly Rgb _fgRgb;
    private readonly Rgb _accentRgb;

    private ExtraPalette(MermaidRenderOptions options)
    {
        _bgRgb = Parse(options.Bg ?? "#FFFFFF");
        _fgRgb = Parse(options.Fg ?? "#27272A");
        _accentRgb = Parse(options.Accent ?? "#3B82F6");
        Bg = options.Bg ?? "#FFFFFF";
        Fg = options.Fg ?? "#27272A";
        Accent = options.Accent ?? "#3B82F6";
        DataTypes = options.DataPalette is { Length: >= 5 } palette
            ? palette
            :
            [
                Hex(_accentRgb),
                Hex(Mix(_accentRgb, 45, _bgRgb)),
                Hex(Mix(_fgRgb, 45, _bgRgb)),
                Hex(Mix(_accentRgb, 22, _bgRgb)),
                Hex(Mix(_fgRgb, 22, _bgRgb)),
            ];
    }

    public static ExtraPalette From(MermaidRenderOptions options) => new(options);

    public static System.Collections.Generic.IReadOnlyDictionary<string, string> InlineTokens(MermaidRenderOptions options)
    {
        var palette = From(options);
        var bg = palette._bgRgb;
        var fg = palette._fgRgb;
        var acc = palette._accentRgb;
        return new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["bg"] = Hex(bg),
            ["fg"] = Hex(fg),
            ["accent"] = Hex(acc),
            ["line"] = Hex(Mix(fg, 32, bg)),
            ["border"] = Hex(Mix(fg, 10, bg)),
            ["surface"] = Hex(Mix(fg, 4, bg)),
            ["muted"] = Hex(Mix(fg, 55, bg)),
            ["fs-xs"] = "12",
            ["fs-s"] = "14",
            ["fs-m"] = "16",
            ["fs-l"] = "18",
            ["_text"] = Hex(fg),
            ["_text-sec"] = Hex(Mix(fg, 55, bg)),
            ["_text-muted"] = Hex(Mix(fg, 35, bg)),
            ["_text-faint"] = Hex(Mix(fg, 20, bg)),
            ["_line"] = Hex(Mix(fg, 32, bg)),
            ["_line-soft"] = Hex(Mix(fg, 14, bg)),
            ["_line-strong"] = Hex(Mix(fg, 68, bg)),
            ["_arrow"] = Hex(acc),
            ["_node-fill"] = Hex(Mix(fg, 4, bg)),
            ["_node-stroke"] = Hex(Mix(fg, 22, bg)),
            ["_group-fill"] = Hex(bg),
            ["_group-hdr"] = Hex(Mix(fg, 4, bg)),
            ["_group-stroke"] = Hex(Mix(fg, 10, bg)),
            ["_inner-stroke"] = Hex(Mix(fg, 10, bg)),
            ["_key-badge"] = Hex(Mix(fg, 8, bg)),
            ["_accent-fill"] = Hex(Mix(acc, 8, bg)),
            ["_accent-stroke"] = Hex(Mix(acc, 20, bg)),
            ["_accent-text"] = Hex(Mix(acc, 65, bg)),
        };
    }

        public string MixFg(double percent) => Hex(Mix(_fgRgb, percent, _bgRgb));

    public string MixAccent(double percent) => Hex(Mix(_accentRgb, percent, _bgRgb));

    private readonly record struct Rgb(byte R, byte G, byte B);

    private static Rgb Parse(string hex)
    {
        hex = hex.TrimStart('#');
        return new Rgb(
            Convert.ToByte(hex[..2], 16),
            Convert.ToByte(hex[2..4], 16),
            Convert.ToByte(hex[4..6], 16));
    }

    private static Rgb Mix(Rgb a, double aPercent, Rgb b)
    {
        double bPercent = 100 - aPercent;
        return new Rgb(
            (byte)(a.R * aPercent / 100 + b.R * bPercent / 100),
            (byte)(a.G * aPercent / 100 + b.G * bPercent / 100),
            (byte)(a.B * aPercent / 100 + b.B * bPercent / 100));
    }

    private static string Hex(Rgb color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
