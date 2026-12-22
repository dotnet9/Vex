using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class TypographyBlockCssTests
{
    private static TypographyService CreateService()
    {
        return new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json"));
    }

    [Fact]
    public void BuiltInInkBlack_GeneratesContainerLabelSplitAndFontFamily()
    {
        var service = CreateService();
        var css = service.BuildBlockCss("InkBlack");

        Assert.Contains("[data-typography=\"InkBlack\"] .instant-heading[data-level=\"1\"]{font-size:2.15em}", css);
        Assert.Contains("[data-typography=\"InkBlack\"] .instant-heading[data-level=\"2\"]{font-size:1.45em;margin-top:1.6em}", css);
        Assert.Contains("[data-typography=\"InkBlack\"] .instant-heading[data-level=\"2\"] .heading-label{font-weight:600;color:var(--fg)}", css);
        Assert.Contains("[data-typography=\"InkBlack\"] .plain-paragraph{text-align:justify;text-indent:2em}", css);
        Assert.Contains(".heading-label", css);
        Assert.Contains(".paragraph-text", css);
        Assert.Contains(".preview-body", css);
        Assert.Contains("font-family:\"Noto Serif SC\",\"Songti SC\",SimSun,serif", css);
    }

    [Fact]
    public void BuiltInSoftSage_GeneratesHeadingDecorationAndQuoteStyles()
    {
        var service = CreateService();
        var css = service.BuildBlockCss("SoftSage");

        Assert.Contains("[data-typography=\"SoftSage\"] .instant-heading[data-level=\"1\"]{font-size:1.9em}", css);
        Assert.Contains(".heading-label{text-align:center;font-weight:700;border-bottom:1.5px solid color-mix(in srgb,var(--typography-accent) 35%,transparent);padding-bottom:.5em}", css);
        Assert.Contains("[data-typography=\"SoftSage\"] .instant-heading[data-level=\"2\"] .heading-label{text-align:center;font-weight:650;background-color:color-mix(in srgb,var(--typography-accent) 10%,transparent);border-radius:6px;padding:.5em 0}", css);
        Assert.Contains(".plain-quote .paragraph-text{border-left:3px solid var(--typography-accent);background-color:color-mix(in srgb,var(--typography-accent) 8%,transparent);border-radius:0 8px 8px 0;color:var(--fg);padding:.7em 1.1em}", css);
    }

    [Fact]
    public void BuiltInSimple_GeneratesOnlyDeclaredRules()
    {
        var service = CreateService();
        var css = service.BuildBlockCss("Simple");

        Assert.Contains(".instant-heading[data-level=\"1\"] .heading-label{font-weight:650", css);
        Assert.Contains("border-bottom:1px solid var(--border)", css);
        Assert.Contains(".heading-label{color:var(--fg)}", css);
        Assert.DoesNotContain("plain-quote", css);
        Assert.DoesNotContain("font-family", css);
    }

    [Fact]
    public void CustomTheme_GeneratesFullCoverageLikeBuiltIns()
    {
        var service = CreateService();
        service.RegisterCustom(new CustomTypographySpec(
            "user-test", "自测主题", "#4a7dab", "#5a8dbb", "", "", 1.8, "bar", "serif"));

        Assert.False(service.IsBuiltIn("user-test"));
        var css = service.BuildBlockCss("user-test");

        Assert.Contains("[data-typography=\"user-test\"] .instant-heading[data-level=\"2\"] .heading-label", css);
        Assert.Contains(".plain-quote .paragraph-text", css);
        Assert.Contains("font-family", css);
        Assert.True(service.IsBuiltIn("SoftSage"));
    }

    [Fact]
    public void UnknownKey_GeneratesEmptyCss()
    {
        var service = CreateService();
        Assert.Equal(string.Empty, service.BuildBlockCss("不存在主题"));
    }

    [Fact]
    public void BuiltInGeekBlack_SplitsGroupedSelectorsAndDropsCanvasOnlyRules()
    {
        var service = CreateService();
        var css = service.BuildBlockCss("GeekBlack");

        Assert.Contains(".instant-heading[data-level=\"1\"] .heading-label", css);
        Assert.Contains(".instant-heading[data-level=\"3\"] .heading-label", css);
        Assert.DoesNotContain("BODY", css);
        Assert.DoesNotContain("BODY a", css);
    }

    [Fact]
    public void BuiltInYamabuki_EmitsDuplicateSelectorsForCascadeOverride()
    {
        var service = CreateService();
        var css = service.BuildBlockCss("Yamabuki");

        Assert.Contains(".instant-heading[data-level=\"2\"]{font-size:1.625em}", css);
        Assert.Contains(".instant-heading[data-level=\"2\"] .heading-label{color:var(--typography-accent);background-color:color-mix(in srgb,var(--type-decoration) 10%,transparent);padding:.4em .7em;border-radius:4px}", css);
        Assert.Contains(".plain-quote .paragraph-text{border-left-color:var(--type-decoration)}", css);
    }

    [Fact]
    public void BuiltInTechnologyBlue_DropsCanvasInternalRules()
    {
        var service = CreateService();
        var css = service.BuildBlockCss("TechnologyBlue");

        Assert.DoesNotContain("code", css);
        Assert.DoesNotContain("pre", css);
        Assert.DoesNotContain("th{", css);
        Assert.DoesNotContain("td{", css);
    }

    [Fact]
    public void IsBuiltIn_DistinguishesBuiltInCustomUnknownAndOverrides()
    {
        var service = CreateService();
        Assert.True(service.IsBuiltIn("SoftSage"));
        Assert.True(service.IsBuiltIn("Simple"));
        Assert.False(service.IsBuiltIn("user-x"));
        Assert.False(service.IsBuiltIn("不存在主题"));
        service.RegisterCustom(new CustomTypographySpec(
            "SoftSage", "覆盖内建", "#4a7dab", "#5a8dbb", "", "", 1.8, "none", "sans"));
        Assert.False(service.IsBuiltIn("SoftSage"));
    }

    [Fact]
    public void SansCustomTheme_KeepsDefaultFontFamilyVariable()
    {
        var service = CreateService();
        service.RegisterCustom(new CustomTypographySpec(
            "user-sans", "无衬线自测", "#4a7dab", "#5a8dbb", "", "", 1.8, "none", "sans"));

        Assert.Contains(".preview-body{font-family:var(--font)}", service.BuildBlockCss("user-sans"));
    }
}
