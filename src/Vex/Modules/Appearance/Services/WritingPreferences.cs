using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Vex.Modules.Appearance.Services;

public sealed record WritingPreferences
{
    public int Motion { get; init; }
    public int Radius { get; init; } = 2;
    public bool LineNumbers { get; init; } = true;
    public bool SyntaxHighlight { get; init; } = true;
    public bool ToolbarPinned { get; init; } = true;
    public bool MapToolbarPinned { get; init; } = true;
    public bool Wrap { get; init; }
    public bool ShowCount { get; init; } = true;
    public bool OutlineNumbers { get; init; }
    public bool ShowWatermark { get; init; }
    public string? Watermark { get; init; }
    public int Size { get; init; } = 21;
    public int Opacity { get; init; } = 12;
    public int Weight { get; init; } = 400;
    public string Color { get; init; } = "#24766B";
    public string AssetFolder { get; init; } = "assets";

    public static bool ValidFolder(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 80 && name.Trim() == name &&
        !name.EndsWith('.') && name.AsSpan().IndexOfAny("<>:\"/\\|?*") < 0 && !name.Any(char.IsControl);

    public static bool ValidColor(string? color) => color is { Length: 7 } && color[0] == '#' &&
        color.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") == -1;

    public WritingPreferences Normalize() => this with
    {
        Motion = Math.Clamp(Motion, 0, 2),
        Radius = Math.Clamp(Radius, 0, 2),
        Size = Math.Clamp(Size, 12, 36),
        Opacity = Math.Clamp(Opacity, 0, 50),
        Weight = Weight is 300 or 700 ? Weight : 400,
        Color = ValidColor(Color) ? Color : "#24766B",
        AssetFolder = ValidFolder(AssetFolder) ? AssetFolder : "assets",
        Watermark = Watermark is null ? null : string.Concat(Watermark.EnumerateRunes().Take(60))
    };

    public string WatermarkStyle()
    {
        var rgb = int.Parse(Color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return FormattableString.Invariant($"color:rgba({rgb >> 16},{rgb >> 8 & 255},{rgb & 255},{Opacity / 100d});font-size:{Size}px;font-weight:{Weight};");
    }
}
