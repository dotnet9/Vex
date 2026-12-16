using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class TypographyServiceTests : IDisposable
{
    private readonly string _catalogPath;

    public TypographyServiceTests()
    {
        _catalogPath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Vex", "Styles", "typography-themes.json");
    }

    public void Dispose()
    {
    }

    [Fact]
    public void Catalog_LoadsSixThemesFromPrototype()
    {
        var service = new TypographyService(_catalogPath);
        Assert.True(service.Themes.Count >= 6, "至少 6 套排版主题：" + service.Themes.Count);
        Assert.Contains(service.Themes, t => t.Key == "InkBlack");
        Assert.Contains(service.Themes, t => t.Label == "鼠尾草");
    }

    [Fact]
    public void BuildExportCss_IncludesAccentForDarkMode()
    {
        var service = new TypographyService(_catalogPath);
        var css = service.BuildExportCss("SoftSage", dark: true);
        Assert.Contains("--typography-accent", css);
        Assert.Contains("#8FB3A3", css);
        Assert.Contains("BODY{", css);
    }

    [Fact]
    public void BuildExportCss_LightUsesLightColor()
    {
        var service = new TypographyService(_catalogPath);
        var css = service.BuildExportCss("Simple", dark: false);
        Assert.Contains("#343B43", css);
    }

    [Fact]
    public void BuildExportCss_UnknownKeyFallsBackToFirst()
    {
        var service = new TypographyService(_catalogPath);
        var css = service.BuildExportCss("不存在", dark: false);
        Assert.Contains("--typography-accent", css);
    }

    [Fact]
    public void Catalog_MissingFileYieldsEmptyThemes()
    {
        var service = new TypographyService(Path.Combine(Path.GetTempPath(), "不存在.json"));
        Assert.Empty(service.Themes);
        Assert.Equal(string.Empty, service.BuildExportCss("Simple", dark: false));
    }
}
