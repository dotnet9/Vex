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
            new ThemeService());
        vm.ThemeService.Set(theme);

        root.Mount(new WorkbenchView { Vm = vm });
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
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
        Assert.Equal(240, tree.BoundingRect.Width);
        var outline = root.RootElement.ByClass("outline-pane");
        Assert.True(tree.BoundingRect.Height >= 300, "树栏应占据左栏主体高度");
        Assert.True(outline.BoundingRect.Height >= 150, "大纲面板应占据左栏下部");
    }

    [Fact]
    public void Workbench_ShellContainsAllPanes()
    {
        var (root, _) = MountWorkbench("light");
        Assert.NotNull(root.RootElement.ByClass("ws-toolbar"));
        Assert.NotNull(root.RootElement.ByClass("tree-pane"));
        Assert.NotNull(root.RootElement.ByClass("editor-pane"));
        Assert.NotNull(root.RootElement.ByClass("preview-pane"));
        Assert.NotNull(root.RootElement.ByClass("statusbar"));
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
        foreach (var child in element.Children)
        {
            result.AddRange(CollectTexts(child));
        }
        return result;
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
}
