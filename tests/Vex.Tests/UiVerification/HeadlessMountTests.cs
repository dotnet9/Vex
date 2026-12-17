using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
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

internal static class HeadlessMountExtensions
{
    public static Element ByClass(this Element root, string cls)
    {
        var stack = new Stack<Element>();
        for (var i = root.Children.Count - 1; i >= 0; i--) stack.Push(root.Children[i]);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (e.HasClass(cls)) return e;
            for (var i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
        }
        throw new InvalidOperationException("元素不存在：." + cls);
    }

    public static Element ByAriaLabel(this Element root, string label)
    {
        var stack = new Stack<Element>();
        for (var i = root.Children.Count - 1; i >= 0; i--) stack.Push(root.Children[i]);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (string.Equals(e.AriaLabel, label, StringComparison.Ordinal)) return e;
            for (var i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
        }
        throw new InvalidOperationException("元素不存在：aria-label=" + label);
    }
}

[Collection("VexSequential")]
public sealed class HeadlessMountTests : IDisposable
{
    private const float ViewportWidth = 1180;
    private const float ViewportHeight = 760;

    private readonly string _workspaceRoot;

    public HeadlessMountTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-headless-ws", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_workspaceRoot, "章节"));
        File.WriteAllText(Path.Combine(_workspaceRoot, "欢迎.md"), "# 欢迎\n\n这是无头挂载验证的样例文档。\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_workspaceRoot, recursive: true); } catch { }
    }

    private static string[] StyleSources()
    {
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Vex", "Styles");
        return Directory.GetFiles(stylesDirectory, "*.css");
    }

    private (UIRoot Root, WorkbenchViewModel Vm) MountWorkbench(string theme)
    {
        return MountWorkbench(theme, restylePulse: false);
    }

    private (UIRoot Root, WorkbenchViewModel Vm) MountWorkbench(string theme, bool restylePulse)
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
        vm.ThemeService.Set(theme);

        root.Mount(new WorkbenchView { Vm = vm });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        if (restylePulse)
        {
            pipeline.SetViewport(new Size(ViewportWidth, ViewportHeight + 1), 1);
            pipeline.SetViewport(new Size(ViewportWidth, ViewportHeight), 1);
            for (var i = 0; i < 10 && root.NeedsFrame; i++)
            {
                root.RunFrame();
            }
        }
        vm.OpenFolder(_workspaceRoot);
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        return (root, vm);
    }

    [Fact]
    public void Workbench_MountsFullShell_AtViewportSize()
    {
        var (root, _) = MountWorkbench("light");
        var ws = root.RootElement.ByClass("ws-root");
        Assert.Equal(ViewportWidth, ws.BoundingRect.Width);
        Assert.Equal(ViewportHeight, ws.BoundingRect.Height);
    }

    [Fact]
    public void Workbench_TreePane_HasPrototypeWidth()
    {
        var (root, _) = MountWorkbench("light");
        var tree = root.RootElement.ByClass("tree-pane");
        var column = tree.Parent;
        Console.WriteLine($"[DIAG] column={column.BoundingRect} tree={tree.BoundingRect}");
        Console.WriteLine($"[DIAG] tree-parent-tag={column.Tag} tree-tag={tree.Tag} tree-parent-classes=[{string.Join(",", column.Classes)}]");
        var frame = root.RootElement.ByClass("ws-frame");
        Console.WriteLine($"[DIAG] frame-children=[{string.Join(",", frame.Children.Select(c => c.Tag + ":" + string.Join("/", c.Classes)))}]");
        Assert.Equal(240, tree.BoundingRect.Width);
        var outline = root.RootElement.ByClass("outline-pane");
        var columnHeight = column.BoundingRect.Height;
        Assert.True(tree.BoundingRect.Height >= columnHeight * 0.45f, "树栏应占据左栏主体高度");
        Assert.True(outline.BoundingRect.Height >= columnHeight * 0.3f, "大纲面板应占据左栏下部");
    }

    [Fact]
    public void Workbench_SidebarSplitter_PresentBetweenPanes()
    {
        var (root, _) = MountWorkbench("light");
        var splitter = root.RootElement.ByClass("sidebar-splitter");
        Assert.True(splitter.BoundingRect.Width >= 4, "分隔条应可见");
        var tree = root.RootElement.ByClass("tree-pane");
        Assert.True(splitter.BoundingRect.X >= tree.BoundingRect.Right - 6, "分隔条应紧邻树栏右侧");
    }

    [Fact]
    public void Workbench_ShellContainsCorePanes()
    {
        var (root, _) = MountWorkbench("light");
        Assert.NotNull(root.RootElement.ByClass("ws-toolbar"));
        Assert.NotNull(root.RootElement.ByClass("tree-pane"));
        Assert.NotNull(root.RootElement.ByClass("instant-pane-root"));
        Assert.NotNull(root.RootElement.ByClass("document-tools"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("preview-pane"));
    }

    [Fact]
    public void Workbench_LayoutInstant_RendersMarkdownBlocks()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown("# 标题一\n\n段落正文，带 **加粗** 与 `代码`。\n\n- 列表项甲\n- 列表项乙\n");
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
        var blocks = root.RootElement.CollectByClass("instant-block");
        Assert.True(blocks.Count >= 4, "块数量应与文档块对应");
        Assert.All(blocks, block => Assert.True(block.Children.Count > 0, "每个块应有渲染内容"));
    }

    [Fact]
    public void Workbench_ThemeSwitch_PropagatesToRoot()
    {
        var (root, vm) = MountWorkbench("light");
        vm.ThemeService.Set("dark");

        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }

        var ws = root.RootElement.ByClass("ws-root");
        var attribute = ws.Attributes.FirstOrDefault(kv => kv.Key == "data-theme").Value;
        Assert.Equal("dark", attribute);
    }

    private static List<string> CollectTexts(Element element)
    {
        var result = new List<string>();
        if (element is TextNodeElement text)
        {
            result.Add(text.Text);
        }
        if (element is AwAUI.UI.TextElement paragraph && !string.IsNullOrEmpty(paragraph.Content))
        {
            result.Add(paragraph.Content);
        }
        foreach (var child in element.Children)
        {
            result.AddRange(CollectTexts(child));
        }
        return result;
    }

    [Fact]
    public void Workbench_LayoutRead_HidesEditorShowsPreviewOnly()
    {
        var (root, vm) = MountWorkbench("light");
        Console.WriteLine("[DIAG] before SetLayout needsFrame=" + root.NeedsFrame);
        vm.SetLayout("read");
        Console.WriteLine("[DIAG] after SetLayout needsFrame=" + root.NeedsFrame);
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        var frameEl = root.RootElement.ByClass("ws-frame");
        Console.WriteLine("[DIAG] frame children=" + string.Join(",", frameEl.Children.Select(c => c.Tag + "/" + string.Join("/", c.Classes))));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("editor-pane"));
        Assert.NotNull(root.RootElement.ByClass("preview-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("left-column"));
    }

    [Fact]
    public void Workbench_LayoutMap_ShowsMapPlaceholder()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetLayout("map");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("map-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("editor-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("preview-pane"));
    }

    [Fact]
    public void Workbench_LayoutThree_ShowsEditorAndPreview()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetLayout("three");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("editor-pane"));
        Assert.NotNull(root.RootElement.ByClass("preview-pane"));
        Assert.NotNull(root.RootElement.ByClass("map-pane"));
    }

    [Fact]
    public void Workbench_LayoutFlags_CoverAllEightKeys()
    {
        var vm = MountWorkbench("light").Vm;
        foreach (var key in WorkbenchViewModel.LayoutKeys)
        {
            vm.SetLayout(key);
            var editor = key is "instant" or "source" or "three" or "source-render" or "source-map" or "instant-map";
            var preview = key is "read" or "three" or "source-render";
            var map = key is "map" or "three" or "source-map" or "instant-map";
            Assert.Equal(editor, vm.ShowEditor);
            Assert.Equal(preview, vm.ShowPreview);
            Assert.Equal(map, vm.ShowMap);
        }
    }

    [Fact]
    public void Workbench_LayoutSource_ShowsEditorOnly()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetLayout("source");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        var editor = root.RootElement.ByClass("editor-pane");
        Assert.NotNull(editor);
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("preview-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("map-pane"));
        Assert.True(editor.BoundingRect.Width >= 800, $"编辑区应占主区宽度，实际 {editor.BoundingRect.Width}");
        var frame = root.RootElement.ByClass("ws-frame");
        var toolbar = root.RootElement.ByClass("edit-options");
        Assert.True(toolbar.BoundingRect.Width >= 800, $"格式工具条应占主区宽度，实际 {toolbar.BoundingRect.Width}");
    }

    [Fact]
    public void Workbench_LayoutSourceRender_ShowsEditorAndPreview()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetLayout("source-render");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("editor-pane"));
        Assert.NotNull(root.RootElement.ByClass("preview-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("map-pane"));
    }

    [Fact]
    public void Workbench_LayoutSourceMap_ShowsEditorAndMap()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetLayout("source-map");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("editor-pane"));
        Assert.NotNull(root.RootElement.ByClass("map-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("preview-pane"));
    }

    [Fact]
    public void Workbench_LayoutInstantMap_ShowsInstantAndMap()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetLayout("instant-map");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        Assert.NotNull(root.RootElement.ByClass("instant-pane-root"));
        Assert.NotNull(root.RootElement.ByClass("map-pane"));
        Assert.Throws<InvalidOperationException>(() => root.RootElement.ByClass("editor-pane"));
    }

    [Fact]
    public void Workbench_WorkspaceTree_ListsWorkspaceFiles()
    {
        var (_, vm) = MountWorkbench("light");
        Assert.NotNull(vm.TreeRoot);
        var names = vm.TreeRoot!.Children.Select(c => c.Name).ToList();
        Assert.Contains("欢迎.md", names);
        Assert.Contains("章节", names);
    }

    [Fact]
    public void Workbench_FormatToolbar_HasHeadingBand()
    {
        var (root, _) = MountWorkbench("light");
        var band = root.RootElement.ByClass("band-heading");
        Assert.DoesNotContain(band.Attributes, kv => kv.Key == "data-placeholder");
        var texts = CollectTexts(band);
        Assert.Contains("正文", texts);
    }

    [Fact]
    public void Workbench_FormatToolbar_UndoDisabledUntilFirstEdit()
    {
        var (root, vm) = MountWorkbench("light");
        Assert.True(root.RootElement.ByAriaLabel("撤销").IsDisabled, "空文档时撤销按钮应禁用");

        vm.SetMarkdown("# 标题\n\n正文。\n");
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }

        Assert.False(root.RootElement.ByAriaLabel("撤销").IsDisabled, "产生编辑后撤销按钮应启用");
    }

    [Fact]
    public void Workbench_FrontMatter_RendersCardInInstantAndRead()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown("---\ntitle: 测试文档\ntags: 笔记\n---\n\n# 标题\n\n正文。\n");
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }

        var card = root.RootElement.ByClass("md-frontmatter");
        var texts = CollectTexts(card);
        Assert.Contains("元数据", texts);
        Assert.Contains("title", texts);
        Assert.Contains("测试文档", texts);

        vm.SetLayout("read");
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        var readCard = root.RootElement.ByClass("md-frontmatter");
        Assert.Contains("tags", CollectTexts(readCard));
    }
}
