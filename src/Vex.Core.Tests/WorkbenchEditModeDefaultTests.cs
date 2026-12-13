using Vex.Core.Models;
using Xunit;

namespace Vex.Core.Tests;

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
