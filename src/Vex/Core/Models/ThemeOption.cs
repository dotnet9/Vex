using CodeWF.Avalonia.Controls.Themes;
using Avalonia.Media;

namespace Vex.Core.Models;

public sealed record ThemeOption(string Key, StudioThemeMode Mode);

public sealed record PaletteOption(
    string Key, string Name, string Purpose, bool IsRecommended, IBrush Swatch, StudioPaletteDefinition Definition);
