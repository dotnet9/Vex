using Vex.Core.Models;

namespace Vex.Core.Services;

public interface IThemeService
{
    IReadOnlyList<ThemeOption> GetThemeOptions();

    IReadOnlyList<PaletteOption> GetPaletteOptions();

    void ApplyTheme(ThemeOption theme, PaletteOption palette);

        string RegisterCustomPalette(string key, string name, string note,
        string lightPaper, string lightSurface, string lightInk, string lightAccent,
        string darkPaper, string darkSurface, string darkInk, string darkAccent);

        bool RemoveCustomPalette(string key);

        void InvalidatePaletteOptions();
}
