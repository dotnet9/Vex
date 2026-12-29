using System.Linq;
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
        Assert.Equal("teal", service.Palette);
        service.CyclePalette();
        Assert.Equal("pine", service.Palette);
        for (var index = 0; index < 8; index++)
        {
            service.CyclePalette();
        }
        Assert.Equal("teal", service.Palette);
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

    [Fact]
    public void AuditCustomPalette_PassesBuiltinIndigoColors()
    {
        var service = new ThemeService();
        var light = new PaletteColors("#FDFDFD", "#F2F2F2", "#1B1D2E", "#4338CA");
        var dark = new PaletteColors("#141414", "#1C1C1C", "#E6E7F2", "#A5B4FC");
        Assert.Empty(service.AuditCustomPalette(light, dark));
    }

    [Fact]
    public void AuditCustomPalette_LowContrastPaletteReportsIssuesPerMode()
    {
        var service = new ThemeService();
        var light = new PaletteColors("#E0E0E0", "#CFCFCF", "#B9BAC6", "#8B8FA8");
        var dark = new PaletteColors("#1A1A1A", "#242424", "#5A5B66", "#6B6F8A");
        var issues = service.AuditCustomPalette(light, dark);
        Assert.Contains(issues, issue => issue.Key == Vex.Lang.AppearanceMenu.WBPaletteIssueInkPaper && !issue.Dark);
        Assert.Contains(issues, issue => issue.Key == Vex.Lang.AppearanceMenu.WBPaletteIssueAccentSurface && !issue.Dark);
        Assert.Contains(issues, issue => issue.Key == Vex.Lang.AppearanceMenu.WBPaletteIssueMutedPaper && !issue.Dark);
        Assert.Contains(issues, issue => issue.Key == Vex.Lang.AppearanceMenu.WBPaletteIssuePaperLumaLight && !issue.Dark);
        Assert.Contains(issues, issue => issue.Key == Vex.Lang.AppearanceMenu.WBPaletteIssueInkPaper && issue.Dark);
    }

    [Fact]
    public void SavePalette_PersistsNoteThroughBlobRoundTrip()
    {
        var service = new ThemeService();
        var colors = new PaletteColors("#ffffff", "#eeeeee", "#000000", "#333399");
        var custom = new CustomPalette("abcdef00abcdef00abcdef00abcdef00", "夜间", "写作夜间配色", colors, colors);
        Assert.True(service.SavePalette(custom));
        Assert.Equal("写作夜间配色", service.CurrentCustom!.Note);
        var other = new ThemeService();
        other.LoadCustomPalettes(service.CustomPalettesBlob);
        other.SetPalette(custom.Key);
        Assert.Equal("写作夜间配色", other.CurrentCustom!.Note);
        var legacy = string.Join(';', service.CustomPalettesBlob.Split(';').Select(record =>
            string.Join('|', record.Split('|').Select((field, index) => index == 2 ? string.Empty : field))));
        var third = new ThemeService();
        third.LoadCustomPalettes(legacy);
        third.SetPalette(custom.Key);
        Assert.Equal("夜间", third.CurrentCustom!.Name);
        Assert.Equal(string.Empty, third.CurrentCustom.Note);
    }
}
