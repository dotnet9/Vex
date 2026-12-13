using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Vex.Core.Theme;

internal static class DocumentPaletteResources
{
    
    public static FuncMultiValueConverter<object, object> ResourceColor { get; } = new(values =>
        values.FirstOrDefault() switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => AvaloniaProperty.UnsetValue
        });

    
    public static FuncMultiValueConverter<Color, Color> TableHeader { get; } = new(colors =>
    {
        var panel = colors[0];
        var soft = colors[1];
        return Color.FromRgb(
            (byte)Math.Round(panel.R * .78 + soft.R * .22),
            (byte)Math.Round(panel.G * .78 + soft.G * .22),
            (byte)Math.Round(panel.B * .78 + soft.B * .22));
    });
}
