using Vex.Modules.Workspace.Services;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class ChapterMapTests
{
    private const string Sample = "# 计划\n\n引言正文。\n\n## 背景\n\n背景正文。\n\n### 由来\n\n### 现状\n\n## 方案\n\n## 收尾\n";

    private static MarkdownChapterDocument Document(string markdown) => new(markdown);

    [Fact]
    public void Tree_UsesSingleFirstLevelOneHeadingAsRoot()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        Assert.True(tree.Root.IsRoot);
        Assert.Equal(1, tree.Root.Level);
        Assert.Equal("计划", tree.Root.Title);
        Assert.Equal(["背景", "方案", "收尾"], tree.Root.Children.Select(item => item.Title));
        Assert.Equal(["由来", "现状"], tree.Root.Children[0].Children.Select(item => item.Title));
        Assert.Equal(6, tree.Nodes.Count);
    }

    [Fact]
    public void Tree_UsesVirtualRootWithoutUniqueFirstHeading()
    {
        var tree = ChapterMapTree.From(Document("## 甲\n\n## 乙\n"), "示例文档");
        Assert.Equal(0, tree.Root.Level);
        Assert.Equal(-1, tree.Root.Start);
        Assert.Equal("示例文档", tree.Root.Title);
        Assert.Equal(["甲", "乙"], tree.Root.Children.Select(item => item.Title));
    }

    [Fact]
    public void Tree_KeepsSameNameHeadingsDistinct()
    {
        var tree = ChapterMapTree.From(Document("# 总览\n\n## 笔记\n\n## 笔记\n"), "未命名文档");
        Assert.Equal(2, tree.Root.Children.Count);
        Assert.NotEqual(tree.Root.Children[0].Start, tree.Root.Children[1].Start);
    }

    [Fact]
    public void Tree_FindReturnsNodeByStartOffset()
    {
        var document = Document(Sample);
        var tree = ChapterMapTree.From(document, "未命名文档");
        var chapter = document.Chapters.First(item => item.Title == "方案");
        Assert.Equal("方案", tree.Find(chapter.Start)?.Title);
        Assert.Null(tree.Find(-5));
    }

    [Fact]
    public void RightLayoutSharesVerticalSpaceAcrossDifferentDepths()
    {
        var tree = ChapterMapTree.From(Document("# root\n## A\n## B\n### C\n### D\n### E\n### F\n## G"), "root");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var a = graph.Items.Single(item => item.Node.Title == "A");
        var b = graph.Items.Single(item => item.Node.Title == "B");
        var c = graph.Items.Single(item => item.Node.Title == "C");
        var g = graph.Items.Single(item => item.Node.Title == "G");
        Assert.True(c.Cy < a.Cy);
        Assert.Equal(ChapterMapLayout.Gap, b.Y - a.Y - a.Height, 2);
        Assert.Equal(ChapterMapLayout.Gap, g.Y - b.Y - b.Height, 2);
    }

    [Fact]
    public void Layout_RightStacksChildrenBelowParent()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var root = graph.Items.Single(item => item.Node.IsRoot);
        Assert.True(root.X >= 40f);
        var child = root.Children[0];
        Assert.True(child.Cx > root.Cx);
        var secondChild = root.Children[1];
        Assert.True(secondChild.Cy > child.Cy + child.Height / 2 + ChapterMapLayout.Gap - 1f);
        Assert.All(graph.Items, item =>
        {
            Assert.True(item.X >= 0);
            Assert.True(item.Y >= 0);
        });
        Assert.Equal(graph.Items.Count - 1, graph.Links.Count);
    }

    [Fact]
    public void Layout_RightLinksTouchNodeEdges()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        foreach (var link in graph.Links)
        {
            var numbers = ExtractNumbers(link.Path);
            Assert.Equal(8, numbers.Count);
            Assert.Equal((double)(link.Parent.Cx + link.Parent.Width / 2), (double)numbers[0], 2);
            Assert.Equal((double)link.Parent.Cy, (double)numbers[1], 2);
            Assert.Equal((double)(link.Child.Cx - link.Child.Width / 2), (double)numbers[6], 2);
            Assert.Equal((double)link.Child.Cy, (double)numbers[7], 2);
        }
    }

    [Fact]
    public void Layout_BalancedSplitsSidesAroundCenteredRoot()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n\n### 甲一\n\n### 甲二\n\n## 乙\n\n## 丙\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Balanced);
        var root = graph.Items.Single(item => item.Node.IsRoot);
        var left = graph.Items.Where(item => item.Side == "left").ToList();
        var right = graph.Items.Where(item => item.Side == "right" && item != root).ToList();
        Assert.NotEmpty(left);
        Assert.NotEmpty(right);
        Assert.All(left, item => Assert.True(item.Cx < root.Cx));
        Assert.All(right, item => Assert.True(item.Cx > root.Cx));
        Assert.Equal((double)root.Cx, (double)((left.Max(item => item.Cx) + right.Min(item => item.Cx)) / 2), 1);
    }

    [Fact]
    public void Layout_RadialKeepsBoxesApart()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Radial);
        for (var i = 0; i < graph.Items.Count; i++)
        {
            for (var j = i + 1; j < graph.Items.Count; j++)
            {
                var a = graph.Items[i];
                var b = graph.Items[j];
                var apart = MathF.Abs(a.Cx - b.Cx) >= (a.Width + b.Width) / 2 - 0.5f
                    || MathF.Abs(a.Cy - b.Cy) >= (a.Height + b.Height) / 2 - 0.5f;
                Assert.True(apart, $"节点 {a.Node.Title} 与 {b.Node.Title} 重叠");
            }
        }
    }

    [Fact]
    public void Layout_DownStacksLevelsAndSpreadsBreadth()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Down);
        var root = graph.Items.Single(item => item.Node.IsRoot);
        var child = root.Children[0];
        Assert.True(child.Cy > root.Cy);
        Assert.All(graph.Items, item => Assert.True(item.Cx >= -0.01f));
    }

    [Fact]
    public void Layout_OutlineListsNodesTopDownIndented()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Outline);
        for (var i = 1; i < graph.Items.Count; i++)
        {
            Assert.True(graph.Items[i].Cy > graph.Items[i - 1].Cy);
        }
        var root = graph.Items[0];
        Assert.All(graph.Items, item => Assert.Equal((double)(item.Depth * 64f + 152f), (double)item.Cx, 2));
        Assert.True(root.Cx < graph.Items[1].Cx);
    }

    [Fact]
    public void Layout_FishboneAlternatesBranchesWithSpine()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n\n### 甲一\n\n## 乙\n\n### 乙一\n\n## 丙\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Fishbone);
        var root = graph.Items.Single(item => item.Node.IsRoot);
        Assert.All(graph.Items.Where(item => item != root), item => Assert.True(item.Cx < root.Cx));
        var upBranches = graph.Items.Where(item => item.Side == "up").ToList();
        var downBranches = graph.Items.Where(item => item.Side == "down").ToList();
        Assert.NotEmpty(upBranches);
        Assert.NotEmpty(downBranches);
        Assert.Contains(graph.Links, link => link.IsSpine);
        Assert.Equal(graph.Items.Count, graph.Links.Count);
    }

    [Fact]
    public void Layout_RespectsMeasureCallback()
    {
        var tree = ChapterMapTree.From(Document(Sample), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right, node => (120f, 40f));
        Assert.All(graph.Items, item =>
        {
            Assert.Equal(120f, item.Width);
            Assert.Equal(40f, item.Height);
        });
    }

    [Fact]
    public void Layout_ModeKeysRoundTrip()
    {
        foreach (var (mode, key) in ChapterMapLayoutModeCatalog.Items)
        {
            Assert.True(ChapterMapLayoutModeCatalog.TryParse(key, out var parsed));
            Assert.Equal(mode, parsed);
        }
        Assert.False(ChapterMapLayoutModeCatalog.TryParse("spiral", out _));
    }

    [Fact]
    public void Tree_AndLayout_HandleCrlfDocuments()
    {
        var crlf = Sample.Replace("\n", "\r\n");
        var tree = ChapterMapTree.From(Document(crlf), "未命名文档");
        Assert.Equal("计划", tree.Root.Title);
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        Assert.Equal(graph.Items.Count - 1, graph.Links.Count);
    }

    [Fact]
    public void Drop_ResolvesPositionsByVerticalRatio()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n\n## 乙\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var jia = graph.Items.First(item => item.Node.Title == "甲");
        var yi = graph.Items.First(item => item.Node.Title == "乙");
        var top = ChapterMapDrop.Resolve(graph.Items, yi, jia.Cx, jia.Y + 2f);
        Assert.Equal("before", top.Position);
        Assert.True(top.Valid);
        Assert.Equal(2, top.NewLevel);
        var middle = ChapterMapDrop.Resolve(graph.Items, yi, jia.Cx, jia.Cy);
        Assert.Equal("child", middle.Position);
        Assert.Equal(3, middle.NewLevel);
        var bottom = ChapterMapDrop.Resolve(graph.Items, yi, jia.Cx, jia.Y + jia.Height - 2f);
        Assert.Equal("after", bottom.Position);
    }

    [Fact]
    public void Drop_OnRootAlwaysBecomesChild()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n\n## 乙\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var root = graph.Items.Single(item => item.Node.IsRoot);
        var yi = graph.Items.First(item => item.Node.Title == "乙");
        var decision = ChapterMapDrop.Resolve(graph.Items, yi, root.Cx, root.Y + 1f);
        Assert.Equal("child", decision.Position);
        Assert.True(decision.Valid);
        Assert.Equal(2, decision.NewLevel);
    }

    [Fact]
    public void Drop_IntoOwnSubtreeIsInvalid()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n\n### 甲一\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var jia = graph.Items.First(item => item.Node.Title == "甲");
        var jiaChild = graph.Items.First(item => item.Node.Title == "甲一");
        var decision = ChapterMapDrop.Resolve(graph.Items, jia, jiaChild.Cx, jiaChild.Cy);
        Assert.False(decision.Valid);
        Assert.Same(jiaChild, decision.Target);
    }

    [Fact]
    public void Drop_ExceedingLevelSixIsInvalid()
    {
        var tree = ChapterMapTree.From(Document("# 一\n\n## 二\n\n### 三\n\n#### 四\n\n##### 五\n\n###### 六\n\n## 乙\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var er = graph.Items.First(item => item.Node.Title == "二");
        var liu = graph.Items.First(item => item.Node.Title == "六");
        var decision = ChapterMapDrop.Resolve(graph.Items, er, liu.Cx, liu.Cy);
        Assert.False(decision.Valid);
    }

    [Fact]
    public void Drop_MissingTargetYieldsNone()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var yi = graph.Items.First(item => item.Node.Title == "甲");
        var decision = ChapterMapDrop.Resolve(graph.Items, yi, -1000f, -1000f);
        Assert.Null(decision.Target);
        Assert.False(decision.Valid);
    }

    [Fact]
    public void BranchIndexOf_AssignsPerTopLevelBranch()
    {
        var tree = ChapterMapTree.From(Document("# 根\n\n## 甲\n\n### 甲一\n\n## 乙\n\n## 丙\n"), "未命名文档");
        var graph = ChapterMapLayout.Layout(tree, ChapterMapLayoutMode.Right);
        var byTitle = graph.Items.ToDictionary(item => item.Node.Title);
        Assert.Equal(-1, ChapterMapLayout.BranchIndexOf(byTitle["根"]));
        Assert.Equal(0, ChapterMapLayout.BranchIndexOf(byTitle["甲"]));
        Assert.Equal(0, ChapterMapLayout.BranchIndexOf(byTitle["甲一"]));
        Assert.Equal(1, ChapterMapLayout.BranchIndexOf(byTitle["乙"]));
        Assert.Equal(2, ChapterMapLayout.BranchIndexOf(byTitle["丙"]));
    }

    [Theory]
    [InlineData("right")]
    [InlineData("balanced")]
    [InlineData("radial")]
    [InlineData("down")]
    [InlineData("outline")]
    [InlineData("fishbone")]
    public void MiniatureSvg_RendersRectsAndLinksPerMode(string key)
    {
        ChapterMapLayoutModeCatalog.TryParse(key, out var mode);
        var svg = ChapterMapLayout.MiniatureSvg(mode, "quiet");
        Assert.Contains("<svg", svg);
        Assert.Contains("<rect", svg);
        Assert.Contains("currentColor", svg);
        Assert.EndsWith("</svg>", svg);
    }

    [Fact]
    public void MiniatureSvg_StyleChangesFill()
    {
        var quiet = ChapterMapLayout.MiniatureSvg(ChapterMapLayoutMode.Right, "quiet");
        var outline = ChapterMapLayout.MiniatureSvg(ChapterMapLayoutMode.Right, "outline");
        Assert.Contains("fill=\"currentColor\"", quiet);
        Assert.DoesNotContain("fill=\"currentColor\" stroke=\"currentColor\"", outline.Split('r')[0]);
        Assert.Contains("stroke=\"currentColor\"", outline);
    }

    private static List<float> ExtractNumbers(string path)
    {
        var numbers = new List<float>();
        foreach (var part in path.Split(['M', 'C', 'L', 'V', 'H', ',', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (float.TryParse(part, System.Globalization.CultureInfo.InvariantCulture, out var value))
            {
                numbers.Add(value);
            }
        }
        return numbers;
    }
}
