using System;
using System.IO;
using System.Linq;
using System.Reflection;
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
public sealed class TypographyInjectionTests : IDisposable
{
    private const string Sample = "# 排版注入\n\n普通段落正文。\n\n> 引用内容。\n";

    private readonly string _workspaceRoot;

    public TypographyInjectionTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-typo-inject", Guid.NewGuid().ToString("N"));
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
            Console.Error.WriteLine($"[TypographyInjectionTests] {error.Message}");
        }
    }

    private static RenderPipeline CreatePipeline()
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        foreach (var css in Directory.GetFiles(stylesDirectory, "*.css"))
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(1180, 760), 1);
        return pipeline;
    }

    private (UIRoot Root, WorkbenchViewModel Vm) MountWorkbench()
    {
        var root = new UIRoot { Pipeline = CreatePipeline() };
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
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.ThemeService.Set("light");
        root.Mount(new WorkbenchView { Vm = vm });
        PumpAll(root);
        return (root, vm);
    }

    private static void PumpAll(UIRoot root)
    {
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
    }

    private static bool HasSheet(UIRoot root, string sourceName)
    {
        return root.Pipeline is RenderPipeline pipeline
            && pipeline.StyleEngine.StyleSheets.Any(sheet => sheet.Sheet.SourceName == sourceName);
    }

    [Fact]
    public void FallbackPath_InjectsAndReplacesTypographyStylesheetOnSwitch()
    {
        var (root, vm) = MountWorkbench();
        vm.SetMarkdown(new string('字', 24001));
        vm.SetLayout("read");
        PumpAll(root);
        Assert.NotNull(root.RootElement.ByClass("preview-body"));

        vm.SetTypography("InkBlack");
        PumpAll(root);
        Assert.True(HasSheet(root, "vex-preview-typography-InkBlack"), "InkBlack 排版样式表未注入");
        Assert.False(HasSheet(root, "vex-preview-typography-GeekBlack"));

        vm.SetTypography("GeekBlack");
        PumpAll(root);
        Assert.True(HasSheet(root, "vex-preview-typography-GeekBlack"));
        Assert.False(HasSheet(root, "vex-preview-typography-InkBlack"), "旧排版样式表未替换");
    }

    [Fact]
    public void InstantPane_GeometryGateCoversReflowWindow()
    {
        var pipeline = CreatePipeline();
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
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.ThemeService.Set("light");
        vm.SetMarkdown(Sample);
        var pane = new InstantPane { Vm = vm, Reader = true };
        root.Mount(pane);
        PumpAll(root);

        var pendingField = typeof(InstantPane).GetField("_geometryPending",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(pendingField);
        Assert.False((bool)pendingField!.GetValue(pane)!);

        vm.SetTypography("GeekBlack");
        Assert.True((bool)pendingField.GetValue(pane)!, "排版切换未置位几何门禁");

        PumpAll(root);
        Assert.False((bool)pendingField.GetValue(pane)!, "布局收敛后几何门禁未解除");
    }

    [Fact]
    public void InstantPane_CustomThemeInjectsScopedRules()
    {
        var pipeline = CreatePipeline();
        var root = new UIRoot { Pipeline = pipeline };
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var vm = new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent2.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts2")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        vm.ThemeService.Set("light");
        vm.SetMarkdown(Sample);
        root.Mount(new InstantPane { Vm = vm, Reader = true });
        PumpAll(root);

        vm.SetTypography("GeekBlack");
        PumpAll(root);
        Assert.False(HasSheet(root, "vex-typography-GeekBlack"), "内建主题不应走生成通道");

        vm.TypographyService.RegisterCustom(new Vex.Modules.Appearance.Services.CustomTypographySpec(
            "user-e2e", "注入自测", "#4a7dab", "#5a8dbb", "", "", 1.8, "none", "sans"));
        vm.SetTypography("user-e2e");
        PumpAll(root);
        Assert.True(HasSheet(root, "vex-typography-user-e2e"), "自定义主题排版样式表未注入");

        var probe = root.RootElement.ByClass("instant-pane-root");
        Assert.Equal("user-e2e", probe.GetAttribute("data-typography"));
    }
}
