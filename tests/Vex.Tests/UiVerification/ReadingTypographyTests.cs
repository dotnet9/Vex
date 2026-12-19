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
    public void MixedDocument_ReaderPath_CarriesThemeScopeMarkers()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(root);

        var pane = root.RootElement.ByClass("instant-pane-root");
        Assert.True(pane.HasClass("reader"));
        Assert.Equal(vm.TypographyKey, pane.GetAttribute("data-typography"));
        Assert.Empty(root.RootElement.CollectByClass("preview-body"));
        Assert.Equal(8, root.RootElement.CollectByClass("instant-block").Count);
        Assert.Equal(3, root.RootElement.CollectByClass("heading-label").Count);
        Assert.Single(root.RootElement.CollectByClass("plain-quote"));
        Assert.Single(root.RootElement.CollectByClass("plain-paragraph"));
        Assert.Equal(2, root.RootElement.CollectByClass("paragraph-text").Count);
    }

    [Fact]
    public void ReaderThemeSwitch_UpdatesScopeMarkerAndKeepsBlocks()
    {
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(Sample);
        vm.SetLayout("read");
        PumpAll(root);
        vm.SetTypography("GeekBlack");
        PumpAll(root);
        Assert.Equal("GeekBlack", root.RootElement.ByClass("instant-pane-root").GetAttribute("data-typography"));
        Assert.Equal(3, root.RootElement.CollectByClass("heading-label").Count);

        vm.SetTypography("InkBlack");
        PumpAll(root);
        Assert.Equal("InkBlack", root.RootElement.ByClass("instant-pane-root").GetAttribute("data-typography"));
        Assert.True(root.RootElement.ByClass("instant-pane-root").HasClass("reader"));
        Assert.Single(root.RootElement.CollectByClass("plain-quote"));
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
    public void LinkTableDocument_RendersThroughThemedReaderPath()
    {
        const string document =
            "# 链接测试\n\n普通段落。\n\n| 类型 | 链接 |\n| --- | --- |\n| 网页 | [example](https://example.com) |\n| 文档 | [子文档](./子文档.md) |\n";
        var (root, vm) = MountWorkbench("light");
        vm.SetMarkdown(document);
        vm.SetTypography("GeekBlack");
        vm.SetLayout("read");
        PumpAll(root);

        var reader = root.RootElement.ByClass("instant-pane-root");
        Assert.True(reader.HasClass("reader"));
        Assert.Equal("GeekBlack", reader.GetAttribute("data-typography"));
        Assert.NotEmpty(root.RootElement.CollectByClass("heading-label"));
    }
}
