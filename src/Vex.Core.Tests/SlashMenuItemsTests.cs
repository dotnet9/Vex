using Vex.Core.Paste;
using Xunit;

namespace Vex.Core.Tests;

public sealed class SlashMenuItemsTests
{
    [Fact]
    public void Default_HasFourteenItems()
    {
        Assert.Equal(14, SlashMenuItems.Default.Length);
    }

    [Fact]
    public void Default_InsertsAreNonEmpty()
    {
        Assert.All(SlashMenuItems.Default, item => Assert.NotEmpty(item.Insert));
    }

    [Fact]
    public void Default_KeysAreUniqueAndWellFormed()
    {
        var keys = SlashMenuItems.Default.Select(item => item.Key).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.All(keys, key => Assert.StartsWith("Vex.Lang.", key));
    }

    [Fact]
    public void Default_ContainsMathMermaidAndCallout()
    {
        Assert.Contains(SlashMenuItems.Default, item => item.Key == "Vex.Lang.Slash.SlashMath" && item.Insert.Contains("$$"));
        Assert.Contains(SlashMenuItems.Default, item => item.Key == "Vex.Lang.Slash.SlashMermaid" && item.Insert.StartsWith("```mermaid"));
        Assert.Contains(SlashMenuItems.Default, item => item.Key == "Vex.Lang.Slash.SlashCallout" && item.Insert.StartsWith("> !tip]"));
    }

    [Fact]
    public void Default_CaretOffsetsStayInsideInsert()
    {
        Assert.All(SlashMenuItems.Default, item =>
            Assert.True(item.Caret < 0 || (item.Caret >= 0 && item.Caret <= item.Insert.Length)));
    }
}
