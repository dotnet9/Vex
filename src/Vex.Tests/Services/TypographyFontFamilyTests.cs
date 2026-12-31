using System;
using System.IO;
using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class TypographyFontFamilyTests : IDisposable
{
    private readonly string _catalogPath;

    public TypographyFontFamilyTests()
    {
        _catalogPath = Path.Combine(Path.GetTempPath(), "vex-typo-font-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(_catalogPath, """
        [
          {"key":"Basic","label":"文档","en":"Document","light":"#376C9A","dark":"#97BDE0","rules":"BODY{--type-size:15px;--type-leading:1.85}"}
        ]
        """);
    }

    public void Dispose()
    {
        File.Delete(_catalogPath);
    }

    [Fact]
    public void NormalizeFontFamily_PassesThroughExplicitNames()
    {
        Assert.Equal("sans", TypographyService.NormalizeFontFamily(null));
        Assert.Equal("sans", TypographyService.NormalizeFontFamily("sans"));
        Assert.Equal("serif", TypographyService.NormalizeFontFamily("serif"));
        Assert.Equal("mono", TypographyService.NormalizeFontFamily("mono"));
        Assert.Equal("微软雅黑", TypographyService.NormalizeFontFamily(" 微软雅黑 "));
        Assert.True(TypographyService.IsExplicitFontFamily("思源宋体"));
        Assert.False(TypographyService.IsExplicitFontFamily("serif"));
    }

    [Fact]
    public void FontStack_ExplicitFamilyLeadsWithFallbacks()
    {
        Assert.Equal("var(--font)", TypographyService.FontStack("sans"));
        Assert.Equal("var(--serif)", TypographyService.FontStack("serif"));
        Assert.Equal("var(--mono)", TypographyService.FontStack("mono"));
        var stack = TypographyService.FontStack("微软雅黑");
        Assert.StartsWith("\"微软雅黑\"", stack);
        Assert.Contains("sans-serif", stack);
    }

    [Fact]
    public void EditorFontStack_ExplicitFamilyLeadsWithFallbacks()
    {
        Assert.StartsWith("\"Microsoft YaHei\"", TypographyService.EditorFontStack("system"));
        Assert.StartsWith("\"Iowan Old Style\"", TypographyService.EditorFontStack("serif"));
        Assert.StartsWith("\"Cascadia Code\"", TypographyService.EditorFontStack("mono"));
        var stack = TypographyService.EditorFontStack("LXGW WenKai");
        Assert.StartsWith("\"LXGW WenKai\"", stack);
        Assert.Contains("sans-serif", stack);
    }

    [Fact]
    public void ReadingTheme_ExplicitFamilyPrependsToFontFamilies()
    {
        var service = new TypographyService(_catalogPath);
        service.RegisterCustom(new CustomTypographySpec(
            "user-1", "自定义", "#4338CA", "#818CF8", "#0F766E", "#5EEAD4", 1.9, "bar", FontFamily: "思源宋体"));
        var theme = service.ReadingTheme("user-1", dark: false);
        Assert.Equal("思源宋体", theme.FontFamilies[0]);
        Assert.Contains("sans-serif", theme.FontFamilies);
        var presetTheme = service.ReadingTheme("Basic", dark: false);
        Assert.Equal("Microsoft YaHei UI", presetTheme.FontFamilies[0]);
    }

    [Fact]
    public void BuildPlatformExportStyle_CarriesExplicitFamily()
    {
        var service = new TypographyService(_catalogPath);
        service.RegisterCustom(new CustomTypographySpec(
            "user-1", "自定义", "#4338CA", "#818CF8", "#0F766E", "#5EEAD4", 1.9, "bar", FontFamily: "思源宋体"));
        var style = service.BuildPlatformExportStyle("user-1", "normal");
        Assert.StartsWith("思源宋体", style.BodyFontFamily);
    }

    [Fact]
    public void ComposeRules_ExplicitFamilyWritesQuotedFontFamily()
    {
        var rules = TypographyService.ComposeRules(1.9, "bar", "LXGW WenKai");
        Assert.Contains("font-family:\"LXGW WenKai\"", rules);
        var presetRules = TypographyService.ComposeRules(1.9, "bar");
        Assert.Contains("var(--font)", presetRules);
    }
}
