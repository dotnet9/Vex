using System.Linq;
using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class FileTreeSortTests
{
    private static FileNode Node(string name, bool isDirectory = false) => new()
    {
        Name = name,
        FullPath = name,
        IsDirectory = isDirectory,
        Children = [],
    };

    private static IReadOnlyList<string> SortNames(string sortKey, params FileNode[] nodes)
    {
        var service = new FileTreeService(new DocumentStore()) { SortKey = sortKey };
        return service.SortNodes(nodes).Select(node => node.Name).ToList();
    }

    private static IReadOnlyList<string> SortFileNames(string sortKey, params string[] names) =>
        SortNames(sortKey, names.Select(name => Node(name)).ToArray());

    [Fact]
    public void CompareNatural_OrdersNumericSegmentsByValue()
    {
        Assert.True(FileTreeService.CompareNatural("1-总结.md", "10-计划.md") < 0);
        Assert.True(FileTreeService.CompareNatural("2-方案.md", "10-计划.md") < 0);
        Assert.True(FileTreeService.CompareNatural("10-计划.md", "11-归档.md") < 0);
        Assert.True(FileTreeService.CompareNatural("10-计划.md", "2-方案.md") > 0);
    }

    [Fact]
    public void CompareNatural_HandlesMultiDigitRuns()
    {
        Assert.True(FileTreeService.CompareNatural("a2.md", "a10.md") < 0);
        Assert.True(FileTreeService.CompareNatural("a10.md", "a11.md") < 0);
        Assert.True(FileTreeService.CompareNatural("a100.md", "a99.md") > 0);
    }

    [Fact]
    public void CompareNatural_MixedChineseEnglishPrefixes()
    {
        Assert.True(FileTreeService.CompareNatural("第1章.md", "第2章.md") < 0);
        Assert.True(FileTreeService.CompareNatural("第2章.md", "第10章.md") < 0);
        Assert.True(FileTreeService.CompareNatural("1-notes.md", "2-方案.md") < 0);
        Assert.True(FileTreeService.CompareNatural("2-方案.md", "12-memo.md") < 0);
    }

    [Fact]
    public void CompareNatural_IsCaseInsensitive()
    {
        Assert.Equal(0, FileTreeService.CompareNatural("README.md", "readme.md"));
        Assert.True(FileTreeService.CompareNatural("Plan2.md", "plan10.md") < 0);
        Assert.True(FileTreeService.CompareNatural("A2.md", "a10.md") < 0);
    }

    [Fact]
    public void CompareNatural_TreatsLeadingZerosAsSameValue()
    {
        Assert.Equal(0, FileTreeService.CompareNatural("3-计划.md", "03-计划.md"));
        Assert.Equal(0, FileTreeService.CompareNatural("007.md", "7.md"));
    }

    [Fact]
    public void NaturalComparer_CollectsNumericOrderStably()
    {
        var names = new[] { "11-归档.md", "1-总结.md", "10-计划.md", "2-方案.md" };
        var sorted = names.OrderBy(name => name, FileTreeService.NaturalComparer).ToList();

        Assert.Equal(["1-总结.md", "2-方案.md", "10-计划.md", "11-归档.md"], sorted);
    }

    [Fact]
    public void SortNodes_NaturalKeyOrdersNumericallyAcrossNames()
    {
        var sorted = SortFileNames("natural", "10-计划.md", "1-总结.md", "11-归档.md", "2-方案.md", "a2.md", "a10.md");

        Assert.Equal(["1-总结.md", "2-方案.md", "10-计划.md", "11-归档.md", "a2.md", "a10.md"], sorted);
    }

    [Fact]
    public void SortNodes_NaturalKeyKeepsDigitsBeforeLetters()
    {
        var sorted = SortFileNames("natural", "zzz.md", "10-x.md", "2-y.md", "aaa.md");

        Assert.Equal(["2-y.md", "10-x.md", "aaa.md", "zzz.md"], sorted);
    }

    [Fact]
    public void SortNodes_GroupKeyStillPutsDirectoriesFirstWithOrdinalNames()
    {
        var sorted = SortNames("group", Node("10-x.md"), Node("2-y.md"), Node("aaa.md"), Node("bbb", isDirectory: true), Node("zzz", isDirectory: true));

        Assert.Equal(["bbb", "zzz", "10-x.md", "2-y.md", "aaa.md"], sorted);
    }

    [Fact]
    public void SortNodes_GroupKeyIgnoresNumericValues()
    {
        var sorted = SortFileNames("group", "10-a.md", "9-b.md");

        Assert.Equal(["10-a.md", "9-b.md"], sorted);
    }

    [Fact]
    public void SortNodes_AlphaAscendingKeepsOrdinalOrderWithoutRegression()
    {
        var sorted = SortFileNames("alpha-asc", "2-b.md", "10-a.md", "1-c.md");

        Assert.Equal(["1-c.md", "10-a.md", "2-b.md"], sorted);
    }

    [Fact]
    public void SortNodes_AlphaDescendingKeepsOrdinalOrderWithoutRegression()
    {
        var sorted = SortFileNames("alpha-desc", "2-b.md", "10-a.md", "1-c.md");

        Assert.Equal(["2-b.md", "10-a.md", "1-c.md"], sorted);
    }

    [Fact]
    public void SortNodes_UnknownKeyFallsBackToGroup()
    {
        var sorted = SortNames("unknown", Node("b.md"), Node("a.md"), Node("folder", isDirectory: true));

        Assert.Equal(["folder", "a.md", "b.md"], sorted);
    }

    [Fact]
    public void SortKey_DefaultsToGroup()
    {
        Assert.Equal("group", new FileTreeService(new DocumentStore()).SortKey);
    }
}
