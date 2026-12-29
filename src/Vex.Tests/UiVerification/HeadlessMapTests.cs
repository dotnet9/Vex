using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
using AwAUI.Text.Testing;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

internal static class HeadlessMapElementExtensions
{
    public static bool MapHas(this Element element, string cls) => element.Classes.Contains(cls);

    public static List<Element> CollectByClass(this Element rootElement, string cls)
    {
        var result = new List<Element>();
        var stack = new Stack<Element>();
        stack.Push(rootElement);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (e.MapHas(cls)) result.Add(e);
            for (var i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
        }
        return result;
    }
}

[Collection("VexSequential")]
public sealed class HeadlessMapTests : IDisposable
{
    private const float ViewportWidth = 1180;
    private const float ViewportHeight = 760;

    private readonly string _workspaceRoot;

    public HeadlessMapTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-headless-map", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_workspaceRoot);
    }

    private static string[] StyleSources()
    {
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        return Directory.GetFiles(stylesDirectory, "*.css");
    }

    private (UIRoot Root, WorkbenchViewModel Vm) MountMap(string markdown)
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        foreach (var css in StyleSources())
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(ViewportWidth, ViewportHeight), 1);
        var root = new UIRoot { Pipeline = pipeline };

        var vm = new WorkbenchViewModel(
            new DocumentStore(),
            new FileTreeService(new DocumentStore()),
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "Drafts")),
            new ThemeService(),
            new WorkspaceRootsService(new FileTreeService(new DocumentStore())),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.SetLayout("map");
        vm.SetMarkdown(markdown);

        root.Mount(new WorkbenchView { Vm = vm });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return (root, vm);
    }

    private static List<string> CollectTexts(Element element)
    {
        var result = new List<string>();
        if (element is TextNodeElement text)
        {
            result.Add(text.Text);
        }
        foreach (var child in element.Children)
        {
            result.AddRange(CollectTexts(child));
        }
        return result;
    }

    private const string Sample = "# 计划\n\n引言。\n\n## 背景\n\n正文。\n\n## 方案\n\n正文。\n";

    [Fact]
    public void Map_ShowsChapterNodesWithRootStyling()
    {
        var (root, _) = MountMap(Sample);
        var nodes = root.RootElement.CollectByClass("map-node");
        Assert.Equal(6, nodes.Count);
        Assert.Equal(3, nodes.Count(node => node.MapHas("content")));
        Assert.Single(nodes, node => node.MapHas("root"));
        var rootText = string.Join("", CollectTexts(nodes.First(node => node.MapHas("root"))));
        Assert.Contains("计划", rootText);
        var all = string.Join("", CollectTexts(root.RootElement.ByClass("map-scene")));
        Assert.Contains("背景", all);
        Assert.Contains("方案", all);
    }

    [Fact]
    public void Map_SelectChapterMarksNodeSelected()
    {
        var (root, vm) = MountMap(Sample);
        var start = new MarkdownChapterDocument(vm.Markdown).Chapters.First(item => item.Title == "背景").Start;
        vm.SelectChapter(start);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var selected = root.RootElement.CollectByClass("map-node").Where(node => node.MapHas("selected")).ToList();
        Assert.Single(selected);
    }

    [Fact]
    public void Map_CycleMapLayoutRotatesStructureLabel()
    {
        var (root, vm) = MountMap(Sample);
        var toolbar = root.RootElement.ByClass("map-toolbar");
        Assert.Contains("单侧树形", CollectTexts(toolbar));
        vm.CycleMapLayout();
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        Assert.Contains("双侧平衡", CollectTexts(toolbar));
    }

    [Fact]
    public void Map_TextChangeRebuildsNodes()
    {
        var (root, vm) = MountMap(Sample);
        vm.SetMarkdown("# 甲\n\n## 乙\n\n## 丙\n\n## 丁\n");
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var nodes = root.RootElement.CollectByClass("map-node");
        Assert.Equal(4, nodes.Count);
        Assert.Contains("丁", string.Join("", CollectTexts(root.RootElement.ByClass("map-scene"))));
    }

    [Fact]
    public void Map_EmptyDocumentOffersEditorInsteadOfCoveringTheVirtualRoot()
    {
        var (root, vm) = MountMap("");
        Assert.Contains("未命名", vm.BuildChapterMap().Root.Title);
        Assert.Empty(root.RootElement.CollectByClass("map-node"));
        Assert.Single(root.RootElement.CollectByClass("map-empty-hint"));
        Assert.Single(root.RootElement.CollectByClass("map-empty-return"));
    }

    [Theory]
    [InlineData("# 标题")]
    [InlineData("# 标题\n\n这段是正文。")]
    [InlineData("这段是正文。")]
    public void Map_ContentDoesNotShowEmptyHintOverNodes(string markdown)
    {
        var (root, _) = MountMap(markdown);
        Assert.NotEmpty(root.RootElement.CollectByClass("map-node"));
        Assert.Empty(root.RootElement.CollectByClass("map-empty-hint"));
    }

    [Fact]
    public void Map_ShowsZoomDockAndLegend()
    {
        var (root, vm) = MountMap(Sample);
        var dock = root.RootElement.ByClass("map-zoom");
        var texts = CollectTexts(dock);
        Assert.Contains("适应画布", texts);
        Assert.Contains("回到中心", texts);
        Assert.Equal(Math.Round(vm.MapZoom) + "%", root.RootElement.ByClass("zoom-value").TextContent);
        Assert.Single(root.RootElement.ByClass("document-tools").CollectByClass("map-zoom"));
        Assert.Empty(root.RootElement.ByClass("map-viewport").CollectByClass("map-zoom"));
        Assert.NotNull(root.RootElement.ByClass("map-legend"));
    }

    [Fact]
    public void Map_ZoomDockFollowsTheViewModel()
    {
        var (root, vm) = MountMap(Sample);
        var fitted = vm.MapZoom;
        var scene = root.RootElement.ByClass("map-scene");
        var width = scene.GetBoundingClientRect().Width;
        vm.SetMapZoom(fitted * 1.2);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        Assert.True(scene.GetBoundingClientRect().Width > width);
        Assert.Equal(Math.Round(vm.MapZoom) + "%", root.RootElement.ByClass("zoom-value").TextContent);
        vm.RequestMapFit();
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        Assert.Equal(fitted, vm.MapZoom);
        Assert.Equal(width, scene.GetBoundingClientRect().Width, 1);
    }

    [Fact]
    public void Map_ColorfulStyleTagsBranchClasses()
    {
        var (root, vm) = MountMap(Sample);
        vm.SetMapStyle("colorful");
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var branchNodes = root.RootElement.CollectByClass("map-branch-0");
        Assert.NotEmpty(branchNodes);
        Assert.All(branchNodes, node => Assert.True(node.MapHas("map-node"), "分支类应挂在节点上"));
    }

    [Fact]
    public void Map_MountsInAllMapLayouts()
    {
        foreach (var layout in new[] { "map", "three", "source-map", "instant-map" })
        {
            var (root, vm) = MountMap(Sample);
            vm.SetLayout(layout);
            for (var i = 0; i < 10 && root.NeedsFrame; i++)
            {
                root.RunFrame();
            }
            Assert.NotNull(root.RootElement.ByClass("map-pane"));
            Assert.NotEmpty(root.RootElement.CollectByClass("map-node"));
        }
    }

    [Fact]
    public void Map_SelectionShowsChapterInspector()
    {
        var (root, vm) = MountMap(Sample);
        var background = new MarkdownChapterDocument(vm.Markdown).Chapters.First(item => item.Title == "背景");
        vm.SelectChapter(background.Start);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var inspector = root.RootElement.ByClass("node-inspector");
        var texts = CollectTexts(inspector);
        Assert.Contains("章节标题", texts);
        Assert.Contains("本节正文", texts);
        Assert.Contains("＋ 同级", texts);
        Assert.Contains("← 提升", texts);
        Assert.Contains("删除章节", texts);
        Assert.Contains("章节 · H2", texts);
        Assert.Contains("H2", string.Join("", texts));
        var title = FindPartInput(inspector, "chapter-title-input");
        Assert.Equal("背景", title?.Value);
    }

    [Fact]
    public void Map_SelectionResetHidesInspector()
    {
        var (root, vm) = MountMap(Sample);
        vm.SelectChapter(new MarkdownChapterDocument(vm.Markdown).Chapters.First(item => item.Title == "背景").Start);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("node-inspector"));
        vm.SelectChapter(-1);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("node-inspector"));
    }

    internal static AwAUI.UI.InputElement? FindPartInput(Element? element, string hostId)
    {
        if (element is null)
        {
            return null;
        }
        if (element.Id == hostId)
        {
            return FindNestedInput(element);
        }
        foreach (var child in element.Children)
        {
            var found = FindPartInput(child, hostId);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    internal static AwAUI.UI.InputElement? FindNestedInput(AwAUI.UI.Element element)
    {
        if (element is AwAUI.UI.InputElement input)
        {
            return input;
        }
        foreach (var child in element.Children)
        {
            var found = FindNestedInput(child);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }
}
