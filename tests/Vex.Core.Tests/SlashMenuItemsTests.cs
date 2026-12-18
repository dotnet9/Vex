using Vex.Core.Paste;
using Xunit;

namespace Vex.Core.Tests;

public sealed class SlashMenuItemsTests
{
    [Fact]
    public void Default_HasElevenItems()
    {
        Assert.Equal(11, SlashMenuItems.Default.Length);
    }

    [Fact]
    public void Default_InsertsAreNonEmpty()
    {
        Assert.All(SlashMenuItems.Default, item => Assert.NotEmpty(item.Insert));
    }

    [Fact]
    public void Default_LabelsAreUnique()
    {
        var labels = SlashMenuItems.Default.Select(item => item.Label).ToArray();
        Assert.Equal(labels.Length, labels.Distinct().Count());
    }
}
