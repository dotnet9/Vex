using Vex.Modules.Workspace.Services;

using Xunit;

namespace Vex.Core.Tests;

public sealed class EditorSearchRoutingTests
{
    [Theory]
    [InlineData(true, true, true, EditorSearchTarget.Source)]
    [InlineData(true, true, false, EditorSearchTarget.Source)]
    [InlineData(true, false, true, EditorSearchTarget.Source)]
    [InlineData(false, true, true, EditorSearchTarget.Instant)]
    [InlineData(false, true, false, EditorSearchTarget.Preview)]
    [InlineData(false, false, true, EditorSearchTarget.Preview)]
    [InlineData(false, false, false, EditorSearchTarget.Preview)]
    public void Resolve_RoutesByVisibleEditingSurface(
        bool isSourceVisible,
        bool isInstantEditing,
        bool hasLiveEditor,
        EditorSearchTarget expected)
    {
        Assert.Equal(expected, EditorSearchRouting.Resolve(isSourceVisible, isInstantEditing, hasLiveEditor));
    }
}
