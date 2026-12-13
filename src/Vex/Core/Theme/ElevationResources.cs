using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Vex.Core.Theme;

public static class ElevationResources
{
    
    public static FuncMultiValueConverter<Color, BoxShadows> Primary { get; } =
        new(colors => AccentShadow(colors[0], 0x26, "0 2 5 0"));
    public static FuncMultiValueConverter<Color, BoxShadows> PrimaryHover { get; } =
        new(colors => AccentShadow(colors[0], 0x38, "0 4 12 0"));

    private static BoxShadows AccentShadow(Color accent, byte alpha, string geometry)
        => BoxShadows.Parse($"{geometry} #{alpha:X2}{accent.R:X2}{accent.G:X2}{accent.B:X2}");

}
