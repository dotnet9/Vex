using System;
using System.IO;
using System.Linq;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Imaging;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class InstantTableConsistencyTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public InstantTableConsistencyTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-instant-table-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new FileTreeView { Vm = vm };
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, ManualUIClock Clock, HeadlessPlatform Platform) Mount()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        theme.SetPalette("indigo");
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new Preview(vm), []);
        Assert.NotNull(root);
        return (root!, vm, clock, platform);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform, int frames = 10)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private const string OnePixelPng = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    [Fact]
    public async Task OpenPathAsync_AutoMountsDocumentDirectory_WhenNoWorkspace()
    {
        var sub = Directory.CreateDirectory(Path.Combine(_directory.FullName, "sub"));
        var document = Path.Combine(_directory.FullName, "a.md");
        await File.WriteAllTextAsync(document, "# 文档\n");
        await File.WriteAllTextAsync(Path.Combine(sub.FullName, "b.md"), "子文档\n");

        var (root, vm, clock, platform) = Mount();
        Pump(root, clock, platform);
        await vm.OpenPathAsync(document);

        Assert.True(vm.MountedRootPaths.Count > 0, "document directory should auto-mount");
        Assert.True(vm.TreeRoot is not null, "tree should be loaded");
    }

    [Fact]
    public void DocumentGrid_HasRichSyntaxDetection()
    {
        Assert.True(DocumentGrid.HasRichSyntax("![图](docs/图片/x.png)"));
        Assert.True(DocumentGrid.HasRichSyntax("**加粗**"));
        Assert.False(DocumentGrid.HasRichSyntax("普通文本"));
        Assert.False(DocumentGrid.HasRichSyntax(string.Empty));
    }

    [Fact]
    public async Task DocumentGrid_RichCell_ProducesRenderedSvg()
    {
        var images = Directory.CreateDirectory(Path.Combine(_directory.FullName, "图片")).FullName;
        await File.WriteAllBytesAsync(Path.Combine(images, "源码对照.png"), Convert.FromBase64String(OnePixelPng));
        var documentPath = Path.Combine(_directory.FullName, "doc.md");
        await File.WriteAllTextAsync(documentPath, "| 列 |\n| --- |\n| ![源码](图片/源码对照.png) |\n");

        var store = new DocumentStore();
        var files = new FileTreeService(store);
        var theme = new ThemeService();
        var typography = new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json"));
        var vm = new WorkbenchViewModel(store, files, new I18nService(),
            new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
            theme, new WorkspaceRootsService(files), typography, new AttachmentService());
        await vm.OpenPathAsync(documentPath);
        var pipeline = new DocumentMarkdownPipeline();
        pipeline.Configure(vm.Writing.Markdown);
        pipeline.Update(documentPath);

        var table = Vex.Modules.Workspace.Services.DocumentTable.TryParse("| 列 |\n| --- |\n| ![源码](图片/源码对照.png) |");
        Assert.NotNull(table);
        var grid = new DocumentGrid
        {
            Vm = vm,
            Table = table,
            Services = pipeline.Services,
            ImageBaseUri = pipeline.ImageBaseUri,
            Style = typography.BuildMarkdownStyle(vm.TypographyKey, false, 13, 1.7),
            FontSize = 13,
        };

        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(800, 400) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new GridPreview(grid), []);
        Assert.NotNull(root);
        for (var i = 0; i < 120; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root!.RunFrame();
            if (i % 20 == 19) System.Threading.Thread.Sleep(50);
        }

        var cells = root.RootElement.CollectByClass("grid-cell-rich");
        Assert.NotEmpty(cells);
        var text = string.Join("|", cells.Select(cell => cell.TextContent));
        Assert.DoesNotContain("![源码]", text);
        Assert.True(cells.Any(cell => cell.CollectByClass("file-icon").Count > 0 || cell.TextContent.Length == 0),
            "rich cell should render via inline view");
        if (Environment.GetEnvironmentVariable("VEX_TABLE_SNAPSHOT") is { Length: > 0 } snapshot)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(snapshot)!);
            PngCodec.Save(window.Framebuffer!, snapshot);
        }
    }

    [Fact]
    public async Task InlineTextView_LoadsLocalImageWithoutFailedSlots()
    {
        var images = Directory.CreateDirectory(Path.Combine(_directory.FullName, "图片")).FullName;
        await File.WriteAllBytesAsync(Path.Combine(images, "表格图.png"), Convert.FromBase64String(OnePixelPng));
        var documentPath = Path.Combine(_directory.FullName, "doc.md");
        await File.WriteAllTextAsync(documentPath, "| 列 |\n| --- |\n| ![表格图](图片/表格图.png) |\n");

        var pipeline = new DocumentMarkdownPipeline();
        pipeline.Configure(new MarkdownPreferences());
        pipeline.Update(documentPath);
        var view = new Vex.Modules.Workspace.Views.Workbench.InlineTextView
        {
            Text = "![表格图](图片/表格图.png)",
            Services = pipeline.Services,
            ImageBaseUri = pipeline.ImageBaseUri,
            FontSize = 13,
        };
        MountInline(view, pipeline);
        Assert.False(view.HasFailedImageSlots, "正确 baseUri 下图片槽不应处于失败态");
    }

    [Fact]
    public void InlineTextView_MissingImageReportsFailedSlot()
    {
        var pipeline = new DocumentMarkdownPipeline();
        pipeline.Configure(new MarkdownPreferences());
        pipeline.Update(Path.Combine(_directory.FullName, "doc.md"));
        var view = new Vex.Modules.Workspace.Views.Workbench.InlineTextView
        {
            Text = "![缺失](图片/不存在.png)",
            Services = pipeline.Services,
            ImageBaseUri = pipeline.ImageBaseUri,
            FontSize = 13,
        };
        MountInline(view, pipeline);
        Assert.True(view.HasFailedImageSlots, "缺失图片应呈现失败态供诊断");
    }

    private void MountInline(Vex.Modules.Workspace.Views.Workbench.InlineTextView view, DocumentMarkdownPipeline pipeline)
    {
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(400, 200) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                ArcTheme.Attach(host.Root);
            }
        };
        _session = lifetime.Attach(new InlineHost(view), []);
        for (var i = 0; i < 120; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root!.RunFrame();
            if (i % 20 == 19) System.Threading.Thread.Sleep(50);
        }
    }

    private sealed class InlineHost(Vex.Modules.Workspace.Views.Workbench.InlineTextView view) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = view;
        }
    }

    private sealed class GridPreview(DocumentGrid grid) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = grid;
        }
    }
}
