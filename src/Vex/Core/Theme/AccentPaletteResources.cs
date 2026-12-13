using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Vex.Core.Theme;

internal static class AccentPaletteResources
{
        public static FuncMultiValueConverter<Color, Color> AccentProgress { get; } = new(colors =>
    {
        var accent = colors[0];
        var ink = colors[1];
        return Mix(accent, ink, 0.26);
    });

        public static FuncValueConverter<double, GridLength> ProgressTrack { get; } =
        new(value => new GridLength(Math.Clamp(value, 0, 100), GridUnitType.Star));

    private static Color Mix(Color left, Color right, double rightRatio)
    {
        byte Mix(byte a, byte b) => (byte)Math.Round(a * (1 - rightRatio) + b * rightRatio);
        return Color.FromRgb(Mix(left.R, right.R), Mix(left.G, right.G), Mix(left.B, right.B));
    }
}
