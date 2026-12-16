using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class I18nServiceTests
{
    [Fact]
    public void DefaultCulture_IsZhCN()
    {
        var service = new I18nService();
        Assert.Equal("zh-CN", service.Culture);
        Assert.Equal("简体中文", service.DisplayName);
    }

    [Fact]
    public void T_ReturnsKnownValueForExistingKey()
    {
        var service = new I18nService();
        Assert.Equal("打开文件夹…", service.T("Vex.VexL.OpenFolder"));
    }

    [Fact]
    public void T_ReturnsKeyItselfForMissingKey()
    {
        var service = new I18nService();
        Assert.Equal("Vex.VexL.DefinitelyMissing", service.T("Vex.VexL.DefinitelyMissing"));
    }

    [Fact]
    public void T_FormatsArguments()
    {
        var service = new I18nService();
        Assert.Equal("已保存 10:05", service.T("Vex.VexL.WorkbenchSavedFormat", "10:05"));
    }

    [Fact]
    public void SetCulture_SwitchesLanguageAndRaisesEvent()
    {
        var service = new I18nService();
        var changes = 0;
        service.LanguageChanged += () => changes++;
        service.SetCulture("en-US");
        Assert.Equal(1, changes);
        Assert.Equal("en-US", service.Culture);
        Assert.NotEqual("打开文件夹", service.T("Vex.VexL.OpenFolder"));
    }

    [Fact]
    public void SetCulture_SameCultureDoesNotRaiseEvent()
    {
        var service = new I18nService();
        var changes = 0;
        service.LanguageChanged += () => changes++;
        service.SetCulture("zh-CN");
        Assert.Equal(0, changes);
    }

    [Fact]
    public void SetCulture_RejectsUnknownCulture()
    {
        var service = new I18nService();
        Assert.Throws<ArgumentOutOfRangeException>(() => service.SetCulture("xx-XX"));
    }
}
