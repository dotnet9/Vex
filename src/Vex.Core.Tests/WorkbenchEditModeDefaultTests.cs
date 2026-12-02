using Vex.Core.Models;
using Xunit;

namespace Vex.Core.Tests;

/// <summary>编辑席位缺省形态：2026-12-02 拍板反转为「默认源码，显式配置过即时才进即时」
/// （即时编辑定位为体验性功能）。</summary>
public sealed class WorkbenchEditModeDefaultTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public void MissingOrUnknownPreferenceDefaultsToSource(string? savedMode)
    {
        Assert.Equal(WorkbenchLayoutKeys.Source, WorkbenchLayoutKeys.ResolveEditMode(savedMode));
    }

    [Fact]
    public void ExplicitInstantPreferenceIsPreserved()
    {
        Assert.Equal(WorkbenchLayoutKeys.Instant, WorkbenchLayoutKeys.ResolveEditMode(WorkbenchLayoutKeys.Instant));
    }

    [Fact]
    public void ExplicitSourcePreferenceIsPreserved()
    {
        Assert.Equal(WorkbenchLayoutKeys.Source, WorkbenchLayoutKeys.ResolveEditMode(WorkbenchLayoutKeys.Source));
    }
}
