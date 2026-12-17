using Vex.Core.Services;

using Xunit;

namespace Vex.Core.Tests;

public sealed class SingleInstanceNewWindowTests
{
    [Fact]
    public void IsNewWindowRequest_DetectsMarkerAnywhere()
    {
        Assert.True(SingleInstance.IsNewWindowRequest(["--new-window"]));
        Assert.True(SingleInstance.IsNewWindowRequest(["D:\\doc\\a.md", "--new-window"]));
        Assert.True(SingleInstance.IsNewWindowRequest(["--new-window", "D:\\doc\\a.md"]));
    }

    [Fact]
    public void IsNewWindowRequest_RejectsOtherArguments()
    {
        Assert.False(SingleInstance.IsNewWindowRequest(Array.Empty<string?>()));
        Assert.False(SingleInstance.IsNewWindowRequest(["D:\\doc\\a.md"]));
        Assert.False(SingleInstance.IsNewWindowRequest(["--verify-ui", "dir"]));
        Assert.False(SingleInstance.IsNewWindowRequest(["--new"]));
        Assert.False(SingleInstance.IsNewWindowRequest([null!]));
    }

    [Fact]
    public void StripNewWindowArgument_RemovesMarkerAndKeepsRest()
    {
        var stripped = SingleInstance.StripNewWindowArgument(["D:\\doc\\a.md", "--new-window"]);
        Assert.Equal(["D:\\doc\\a.md"], stripped);

        Assert.Empty(SingleInstance.StripNewWindowArgument(["--new-window"]));
        Assert.Equal(["a", "b"], SingleInstance.StripNewWindowArgument(["a", "b"]));
    }
}
