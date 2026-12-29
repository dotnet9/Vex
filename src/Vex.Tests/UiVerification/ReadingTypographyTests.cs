using System;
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

[Collection("VexSequential")]
public sealed class ReadingTypographyTests : IDisposable
{
    private const string Sample =
        "# 排版探针\n\n## 二级标题\n\n普通段落，验证正文通道。\n\n> 引用内容，验证引用装饰。\n\n- 列表项甲\n- 列表项乙\n\n**粗体强调**的富段落。\n\n### 三级标题\n";

    private readonly string _workspaceRoot;

    public ReadingTypographyTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-reading-typo", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"[ReadingTypographyTests] {error}");
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm) MountWorkbench(string theme)
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        foreach (var css in Directory.GetFiles(stylesDirectory, "*.css"))
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(1180, 760), 1);
        var root = new UIRoot { Pipeline = pipeline };

        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(stylesDirectory, "typography-themes.json")),
            new AttachmentService());
        vm.ThemeService.Set(theme);

        root.Mount(new WorkbenchView { Vm = vm });
        Pump(root);
        return (root, vm);
    }

    private static void Pump(UIRoot root)
    {
        for (var i = 0; i < 10 && root.NeedsFrame; i++)
        {
            root.RunFrame();
        }
    }

    private static void PumpAll(UIRoot root)
    {
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
    }

    [Fact]
    public void ReaderView_UsesSingleInstanceAndCarriesScope()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(root);

        Assert.NotNull(root.RootElement.ByClass("preview-body"));
        Assert.Empty(root.RootElement.CollectByClass("instant-pane-root"));
        Assert.Equal(vm.TypographyKey, root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
    }

    [Fact]
    public void ReaderThemeSwitch_UpdatesScopeMarkerOnSingleInstance()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(root);
        vm.SetTypography("GeekBlack");
        PumpAll(root);
        Assert.Equal("GeekBlack", root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
        Assert.NotEmpty(root.RootElement.CollectByClass("preview-body"));

        vm.SetTypography("InkBlack");
        PumpAll(root);
        Assert.Equal("InkBlack", root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
        Assert.NotNull(root.RootElement.ByClass("preview-body"));
    }

    [Fact]
    public void OversizedBody_FallsBackToMarkdownPreview()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(new string('字', 24001));
        vm.SetLayout("read");
        PumpAll(root);

        Assert.NotNull(root.RootElement.ByClass("preview-body"));
        Assert.Empty(root.RootElement.CollectByClass("instant-pane-root"));
        Assert.Equal(vm.TypographyKey, root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
    }

    [Fact]
    public void LinkTableDocument_RendersThroughSingleInstance()
    {
        const string document =
            "# 链接测试\n\n普通段落。\n\n| 类型 | 链接 |\n| --- | --- |\n| 网页 | [example](https://example.com) |\n| 文档 | [子文档](./子文档.md) |\n";
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(document);
        vm.SetTypography("GeekBlack");
        vm.SetLayout("read");
        PumpAll(root);

        Assert.Equal("GeekBlack", root.RootElement.ByClass("preview-pane").GetAttribute("data-typography"));
        Assert.NotNull(root.RootElement.ByClass("preview-body"));
        Assert.Empty(root.RootElement.CollectByClass("instant-pane-root"));
    }

    [Fact]
    public void ReaderTable_AppliesPrototypeChrome()
    {
        const string document =
            "# 表格探针\n\n| 时间 | 地点 |\n| --- | --- |\n| 09:00 | 人民公园 |\n| 14:00 | 宽窄巷子 |\n";
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(document);
        vm.SetLayout("read");
        PumpAll(root);
        PumpAll(root);

        Assert.NotNull(root.RootElement.ByClass("reader-table-actions"));
        var slot = root.RootElement.CollectByClass("preview-body")
            .SelectMany(body => Collect(body))
            .First(element => element.ComputedStyle?.Visibility == AwAUI.Css.Values.CssVisibility.Hidden);
        Assert.Equal(AwAUI.Css.Values.SizeValue.FromPx(47), slot.ComputedStyle!.Height);
        var holder = slot.Parent!;
        var wrapper = holder.Parent!;
        Assert.Equal(AwAUI.Css.Values.SizeValue.FromPx(-3), wrapper.ComputedStyle!.MarginBottom);
        var table = holder.ElementChildren.Single(child => !ReferenceEquals(child, slot));
        var inner = table.ElementChildren[0];
        Assert.Equal(2, inner.ComputedStyle!.BorderTopWidth);
        var header = inner.ElementChildren[0];
        Assert.Equal(0, header.ComputedStyle!.BorderTopWidth);
        var bodyRow = inner.ElementChildren[1];
        Assert.Equal(1, bodyRow.ComputedStyle!.BorderTopWidth);
        Assert.All(bodyRow.ElementChildren, cell => Assert.Equal(1, cell.ComputedStyle!.BorderLeftWidth));
        Assert.Equal(1, bodyRow.ElementChildren[^1].ComputedStyle!.BorderRightWidth);
    }

    private static IEnumerable<Element> Collect(Element element)
    {
        yield return element;
        foreach (var child in element.ElementChildren)
        {
            foreach (var nested in Collect(child))
            {
                yield return nested;
            }
        }
    }

    [Fact]
    public void ReadingThemeLinkColorFollowsPaletteAccent()
    {
        var typography = new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json"));
        var theme = new ThemeService(typography);
        theme.SetPalette("indigo");
        Assert.Equal(AwAUI.Color.Parse("#4338CA"), typography.ReadingTheme("Simple", false).LinkForeground);
        Assert.Equal(AwAUI.Color.Parse("#A5B4FC"), typography.ReadingTheme("Simple", true).LinkForeground);
        theme.SetPalette("amber");
        Assert.Equal(AwAUI.Color.Parse("#B45309"), typography.ReadingTheme("Simple", false).LinkForeground);
        Assert.Equal(AwAUI.Color.Parse("#FCD34D"), typography.ReadingTheme("Simple", true).LinkForeground);
        Assert.Equal(AwAUI.Color.Parse("#FCD34D").WithAlpha(0.05f), typography.ReadingTheme("Simple", true).TableHeaderBackground);
    }
}
