using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

public sealed class SingleInstanceArgumentsTests
{
    [Fact]
    public void NewWindowRequestIsDetected()
    {
        Assert.True(SingleInstance.IsNewWindowRequest(new[] { "--new-window" }));
        Assert.True(SingleInstance.IsNewWindowRequest(new[] { "note.md", "--new-window" }));
        Assert.False(SingleInstance.IsNewWindowRequest(new[] { "note.md" }));
        Assert.False(SingleInstance.IsNewWindowRequest(Array.Empty<string>()));
    }

    [Fact]
    public void NewWindowArgumentIsStripped()
    {
        Assert.Equal(new[] { "note.md" }, SingleInstance.StripNewWindowArgument(new[] { "note.md", "--new-window" }));
        Assert.Equal(Array.Empty<string>(), SingleInstance.StripNewWindowArgument(new[] { "--new-window" }));
        Assert.Equal(new[] { "a.md", "b.md" }, SingleInstance.StripNewWindowArgument(new[] { "a.md", "b.md" }));
    }

    [Fact]
    public void ArgumentConstantsAreStable()
    {
        Assert.Equal("--new-window", SingleInstance.NewWindowArgument);
        Assert.Equal("--new-document", SingleInstance.NewDocumentArgument);
    }
}
