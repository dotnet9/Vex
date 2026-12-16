using System;
using AwAUI.Mvvm;

namespace Vex.Modules.Appearance.Services;

public sealed class ThemeService : ObservableObject
{
    private string _theme = "light";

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

    public bool IsDark => Theme == "dark";

    public void Toggle()
    {
        Theme = IsDark ? "light" : "dark";
    }

    public void Set(string theme)
    {
        if (theme is not ("light" or "dark"))
        {
            throw new ArgumentOutOfRangeException(nameof(theme), theme, "主题仅支持 light / dark。");
        }
        Theme = theme;
    }
}
