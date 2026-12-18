using System;
using System.IO;
using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class TypographyCustomTests : IDisposable
{
    private readonly string _catalogPath;

    public TypographyCustomTests()
    {
        _catalogPath = Path.Combine(Path.GetTempPath(), "vex-typo-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(_catalogPath, """
        [
          {"key":"Basic","label":"文档","en":"Document","light":"#376C9A","dark":"#97BDE0","rules":"BODY{--type-size:15px;--type-leading:1.85}"}
        ]
        """);
    }

    public void Dispose()
    {
        try { File.Delete(_catalogPath); } catch { }
    }

    [Fact]
    public void RegisterCustom_AddsThemeWithComposedRules()
    {
        var service = new TypographyService(_catalogPath);
        var theme = service.RegisterCustom(new CustomTypographySpec(
            "user-1", "我的排版", "#4338CA", "#818CF8", "#0F766E", "#5EEAD4", 2.1, "underline"));
        Assert.Equal(2, service.Themes.Count);
        Assert.Equal("我的排版", theme.Label);
        Assert.Contains("--type-leading:2.1", theme.Rules);
        Assert.Contains("h2{border-bottom:1.5px solid", theme.Rules);
        Assert.Equal("#4338CA", theme.LightColor);
        Assert.Equal("#0F766E", theme.DecorationLight);
    }

    [Fact]
    public void BuildCss_UsesIndependentDecorationColor()
    {
        var service = new TypographyService(_catalogPath);
        service.RegisterCustom(new CustomTypographySpec(
            "user-1", "自定义", "#4338CA", "#818CF8", "#0F766E", "#5EEAD4", 1.9, "bar"));
        var css = service.BuildExportCss("user-1", dark: false);
        Assert.Contains("--typography-accent:#4338CA", css);
        Assert.Contains("--type-decoration:#0F766E", css);
        var darkCss = service.BuildExportCss("user-1", dark: true);
        Assert.Contains("--typography-accent:#818CF8", darkCss);
        Assert.Contains("--type-decoration:#5EEAD4", darkCss);
    }

    [Fact]
    public void RegisterSameKey_ReplacesPrevious()
    {
        var service = new TypographyService(_catalogPath);
        service.RegisterCustom(new CustomTypographySpec("user-1", "第一版", "#111111", "#222222", "", "", 1.7, "bar"));
        service.RegisterCustom(new CustomTypographySpec("user-1", "第二版", "#333333", "#444444", "", "", 1.9, "none"));
        Assert.Equal(2, service.Themes.Count);
        Assert.Equal("第二版", service.Find("user-1")!.Label);
        Assert.Single(service.CustomSpecs);
    }

    [Fact]
    public void RemoveCustom_DeletesThemeAndSpec()
    {
        var service = new TypographyService(_catalogPath);
        service.RegisterCustom(new CustomTypographySpec("user-1", "自定义", "#111111", "#222222", "", "", 1.9, "bar"));
        Assert.True(service.RemoveCustom("user-1"));
        Assert.Single(service.Themes);
        Assert.Empty(service.CustomSpecs);
        Assert.False(service.RemoveCustom("user-1"));
    }

    [Fact]
    public void RestoreCustom_RebuildsRegisteredThemes()
    {
        var service = new TypographyService(_catalogPath);
        service.RegisterCustom(new CustomTypographySpec("user-1", "自定义", "#111111", "#222222", "", "", 2.1, "block"));
        var restored = new TypographyService(_catalogPath);
        restored.RestoreCustom(service.CustomSpecs);
        Assert.Equal(2, restored.Themes.Count);
        Assert.Contains("h2{background:", restored.Find("user-1")!.Rules);
    }

    [Fact]
    public void IsValidColor_AcceptsThreeAndSixDigitHexOnly()
    {
        Assert.True(TypographyService.IsValidColor("#4338CA"));
        Assert.True(TypographyService.IsValidColor("#ABC"));
        Assert.False(TypographyService.IsValidColor("4338CA"));
        Assert.False(TypographyService.IsValidColor("#4338A"));
        Assert.False(TypographyService.IsValidColor(string.Empty));
    }

    [Fact]
    public void HeadingDecorationCss_CoversAllFourStyles()
    {
        Assert.Contains("border-left", TypographyService.HeadingDecorationCss("bar"));
        Assert.Contains("border-bottom", TypographyService.HeadingDecorationCss("underline"));
        Assert.Contains("background", TypographyService.HeadingDecorationCss("block"));
        Assert.Contains("color:var(--fg)", TypographyService.HeadingDecorationCss("none"));
        Assert.Contains("border-left", TypographyService.HeadingDecorationCss("unknown"));
    }
}
