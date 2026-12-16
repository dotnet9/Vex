using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class ThemeServiceTests
{
    [Fact]
    public void Toggle_SwitchesLightDarkAndRaisesEvent()
    {
        var service = new ThemeService();
        var changes = 0;
        service.ThemeChanged += () => changes++;
        service.Toggle();
        Assert.Equal("dark", service.Theme);
        Assert.True(service.IsDark);
        service.Toggle();
        Assert.Equal("light", service.Theme);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Set_RejectsUnknownTheme()
    {
        var service = new ThemeService();
        Assert.Throws<ArgumentOutOfRangeException>(() => service.Set("sepia"));
    }

    [Fact]
    public void CyclePalette_RotatesNinePalettes()
    {
        var service = new ThemeService();
        Assert.Equal("graphite", service.Palette);
        service.CyclePalette();
        Assert.Equal("indigo", service.Palette);
        for (var index = 0; index < 8; index++)
        {
            service.CyclePalette();
        }
        Assert.Equal("graphite", service.Palette);
    }

    [Fact]
    public void CyclePalette_RaisesSingleEvent()
    {
        var service = new ThemeService();
        var changes = 0;
        service.ThemeChanged += () => changes++;
        service.CyclePalette();
        Assert.Equal(1, changes);
    }

    }
}
