using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;
using Xunit;

namespace Vex.Core.Tests;

public sealed class NaturalStringComparerTests
{
    private static readonly NaturalStringComparer Comparer = NaturalStringComparer.Ascending;

    [Fact]
    public void TwoSortsBeforeTen()
    {
        Assert.True(Comparer.Compare("2-Branch分支验收.md", "10-Constant常数验收.md") < 0);
        Assert.True(Comparer.Compare("10-Constant常数验收.md", "9-LogicTrigger逻辑触发验收.md") > 0);
    }

    [Fact]
    public void MixedDigitRunsCompareNumericallyWithOrdinalTiebreak()
    {
        Assert.True(Comparer.Compare("a2b.md", "a10b.md") < 0);
        Assert.True(Comparer.Compare("file12.md", "file9.md") > 0);
        
        Assert.True(Comparer.Compare("step01.md", "step1.md") < 0);
    }

    [Fact]
    public void NonDigitSegmentsAreCaseInsensitiveWithOrdinalTiebreak()
    {
        
        Assert.True(Comparer.Compare("Readme.md", "readme.md") < 0);
        Assert.True(Comparer.Compare("apple.md", "Banana.md") < 0);
    }

    [Fact]
    public void DigitPrefixSortsBeforeLetter()
    {
        Assert.True(Comparer.Compare("0-Canvas.md", "SDK验收步骤.md") < 0);
    }

    [Fact]
    public void NullAndEmptyAreEqualAndSmallest()
    {
        Assert.True(Comparer.Compare(null, "a.md") < 0);
        Assert.Equal(0, Comparer.Compare(string.Empty, string.Empty));
    }

    [Fact]
    public void DescendingNegatesAscending()
    {
        var desc = NaturalStringComparer.Descending;
        Assert.True(desc.Compare("2-x.md", "10-x.md") > 0);
    }
}

public sealed class ShellFilesNaturalSortTests
{
    private static DocumentFile File(string path) =>
        new(path, System.IO.Path.GetFileName(path), System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path)) ?? string.Empty,
            "今天", string.Empty);

    [Fact]
    public void GroupedTreeChildrenSortNaturally()
    {
        
        var files = new[]
        {
            File(@"D:\元素\10-Constant常数验收步骤.md"),
            File(@"D:\元素\2-Branch分支验收步骤.md"),
            File(@"D:\元素\SDK验收步骤.md"),
            File(@"D:\元素\1-Pipe管道详细设计.md"),
            File(@"D:\元素\0-Canvas画布详细设计.md"),
            File(@"D:\元素\9-LogicTrigger逻辑触发验收步骤.md"),
        };

        var tree = ShellFilesViewModel.BuildDocumentFileNodes(files, @"D:\元素");
        var names = tree[0].Children.Select(node => node.Name).ToArray();

        Assert.Equal(
        [
            "0-Canvas画布详细设计.md",
            "1-Pipe管道详细设计.md",
            "2-Branch分支验收步骤.md",
            "9-LogicTrigger逻辑触发验收步骤.md",
            "10-Constant常数验收步骤.md",
            "SDK验收步骤.md",
        ], names);
    }

    [Fact]
    public void FoldersSortNaturallyBeforeFiles()
    {
        var files = new[]
        {
            File(@"D:\proj\assets10\readme.md"),
            File(@"D:\proj\assets2\a.md"),
            File(@"D:\proj\zeta.md"),
        };

        var tree = ShellFilesViewModel.BuildDocumentFileNodes(files, @"D:\proj");
        var names = tree[0].Children.Select(node => node.Name).ToArray();

        
        Assert.Equal(["assets2", "assets10", "zeta.md"], names);
    }

    [Fact]
    public void NestedFoldersSortNaturallyAcrossLevels()
    {
        var files = new[]
        {
            File(@"D:\proj\group10\notes.md"),
            File(@"D:\proj\readme.md"),
            File(@"D:\proj\group2\notes.md"),
        };

        var tree = ShellFilesViewModel.BuildDocumentFileNodes(files, @"D:\proj");
        var names = tree[0].Children.Select(node => node.Name).ToArray();

        Assert.Equal(["group2", "group10", "readme.md"], names);
    }
}
