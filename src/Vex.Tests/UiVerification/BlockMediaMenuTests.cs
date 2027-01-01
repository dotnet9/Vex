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
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class BlockMediaMenuTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public BlockMediaMenuTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-block-media-menu-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform) Mount(string markdown)
    {
        _session?.Dispose();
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
        vm.SetMarkdown(markdown);
        vm.SetStatus(vm.T(Lang.WorkbenchViewModel.WorkbenchReady));
        vm.SetLayout("instant");
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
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
        _session = lifetime.Attach(new Preview(vm, templates), []);
        Assert.NotNull(root);
        Pump(root, clock, platform);
        return (root, vm, window, clock, platform);
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform)
    {
        for (var i = 0; i < 12 && root.NeedsFrame; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private static void RightClick(HeadlessWindow window, Point point)
    {
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.Right, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private static void LeftClick(HeadlessWindow window, Point point)
    {
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private static Point Center(Element element)
    {
        var rect = element.GetBoundingClientRect();
        return new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    private static Element OpenBlockMenu(UIRoot root, HeadlessWindow window, ManualUIClock clock, HeadlessPlatform platform, string blockClass, int index = 0)
    {
        var block = root.RootElement.CollectByClass(blockClass)[index];
        RightClick(window, Center(block));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("block-context-menu"));
        return block;
    }

    [Fact]
    public void ImageMenuShowsPreviewReplaceAndDescriptionItems()
    {
        var (root, _, window, clock, platform) = Mount("![成都街头](assets/pic.png)\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-preview-image"));
        Assert.Single(root.RootElement.CollectByClass("act-copy-image-url"));
        Assert.Single(root.RootElement.CollectByClass("act-replace-image"));
        Assert.Single(root.RootElement.CollectByClass("act-edit-image-label"));
        Assert.Single(root.RootElement.CollectByClass("act-copy-source"));
        Assert.Single(root.RootElement.CollectByClass("act-block-delete"));
        Assert.Empty(root.RootElement.CollectByClass("act-preview-math"));
        Assert.Empty(root.RootElement.CollectByClass("act-preview-diagram"));
        Assert.Empty(root.RootElement.CollectByClass("act-edit-link"));
        Assert.Empty(root.RootElement.CollectByClass("act-expand-diagram"));
    }

    [Fact]
    public void MathPreviewShowsEditableSourceAndAppliesWriteBack()
    {
        var (root, vm, window, clock, platform) = Mount("$$E=mc^2$$\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-preview-math"));
        LeftClick(window, Center(root.RootElement.ByClass("act-preview-math")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-context-menu"));
        Assert.Single(root.RootElement.CollectByClass("block-preview-dialog"));
        var sourceBox = root.RootElement.ByClass("block-math-source");
        Assert.NotNull(sourceBox);
        LeftClick(window, Center(sourceBox));
        Pump(root, clock, platform);
        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        window.SendText("F=ma");
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("media-save")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-preview-dialog"));
        Assert.Contains("$$F=ma$$", vm.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void ImagePreviewOpensAndEscapeCloses()
    {
        var (root, _, window, clock, platform) = Mount("![成都街头](assets/pic.png)\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        LeftClick(window, Center(root.RootElement.ByClass("act-preview-image")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-context-menu"));
        Assert.Single(root.RootElement.CollectByClass("block-preview-dialog"));
        window.TypeKey(PhysicalKey.Escape);
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-preview-dialog"));
    }

    [Fact]
    public void ImagePreviewClosesOnBackdropClick()
    {
        var (root, _, window, clock, platform) = Mount("![成都街头](assets/pic.png)\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        LeftClick(window, Center(root.RootElement.ByClass("act-preview-image")));
        Pump(root, clock, platform);
        var layer = root.RootElement.ByClass("block-preview-layer");
        var rect = layer.GetBoundingClientRect();
        LeftClick(window, new Point(rect.X + 30, rect.Y + rect.Height / 2));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-preview-dialog"));
    }

    [Fact]
    public void EditImageLabelCommitsAltText()
    {
        var (root, vm, window, clock, platform) = Mount("![旧描述](assets/pic.png)\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        LeftClick(window, Center(root.RootElement.ByClass("act-edit-image-label")));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("block-media-dialog"));
        Assert.Single(root.RootElement.CollectByClass("media-label"));
        Assert.Single(root.RootElement.CollectByClass("media-url"));
        LeftClick(window, Center(root.RootElement.ByClass("media-label")));
        Pump(root, clock, platform);
        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        window.SendText("新描述");
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("media-save")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-media-dialog"));
        Assert.Contains("![新描述](assets/pic.png)", vm.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void EditImageUrlCommitsAddress()
    {
        var (root, vm, window, clock, platform) = Mount("![封面](assets/old.png)\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        LeftClick(window, Center(root.RootElement.ByClass("act-edit-image-label")));
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("media-url")));
        Pump(root, clock, platform);
        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        window.SendText("assets/new.png");
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("media-save")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-media-dialog"));
        Assert.Contains("![封面](assets/new.png)", vm.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("assets/old.png", vm.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void EditLinkCommitsUrlAndText()
    {
        var (root, vm, window, clock, platform) = Mount("[旧文字](https://old.example.com)\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-edit-link"));
        LeftClick(window, Center(root.RootElement.ByClass("act-edit-link")));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("block-media-dialog"));
        Assert.Single(root.RootElement.CollectByClass("media-url"));
        LeftClick(window, Center(root.RootElement.ByClass("media-url")));
        Pump(root, clock, platform);
        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        window.SendText("https://new.example.com/path");
        LeftClick(window, Center(root.RootElement.ByClass("media-label")));
        Pump(root, clock, platform);
        window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
        window.SendText("新文字");
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByClass("media-save")));
        Pump(root, clock, platform);
        Assert.Contains("https://new.example.com/path", vm.Markdown, StringComparison.Ordinal);
        Assert.Contains("[新文字](https://new.example.com/path)", vm.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("https://old.example.com", vm.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("旧文字", vm.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void MediaValidationRejectsUnsafeUrlAndLabel()
    {
        Assert.False(BlockMediaMenuService.IsValidUrl("bad url"));
        Assert.False(BlockMediaMenuService.IsValidUrl("bad(url)"));
        Assert.False(BlockMediaMenuService.IsValidUrl(string.Empty));
        Assert.True(BlockMediaMenuService.IsValidUrl("https://example.com/page"));
        Assert.True(BlockMediaMenuService.IsValidUrl("assets/pic.png"));
        Assert.False(BlockMediaMenuService.IsValidLabel("a[b]c"));
        Assert.False(BlockMediaMenuService.IsValidLabel("a\nb"));
        Assert.True(BlockMediaMenuService.IsValidLabel("成都街头"));
    }

    [Fact]
    public void MathPreviewOpensFormulaOverlayAndEscapeCloses()
    {
        var (root, _, window, clock, platform) = Mount("$$\nx^2 + y^2 = z^2\n$$\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-preview-math"));
        Assert.Single(root.RootElement.CollectByClass("act-copy-source"));
        LeftClick(window, Center(root.RootElement.ByClass("act-preview-math")));
        Pump(root, clock, platform);
        Assert.Single(root.RootElement.CollectByClass("block-preview-dialog"));
        window.TypeKey(PhysicalKey.Escape);
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-preview-dialog"));
    }

    [Fact]
    public void DiagramPreviewRendersSvgAndEscapeCloses()
    {
        var (root, _, window, clock, platform) = Mount("```mermaid\ngraph TD\nA-->B\n```\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-preview-diagram"));
        Assert.Single(root.RootElement.CollectByClass("act-expand-diagram"));
        LeftClick(window, Center(root.RootElement.ByClass("act-preview-diagram")));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return root.RootElement.CollectByClass("block-preview-svg").Count > 0;
        }, TimeSpan.FromSeconds(7)), "diagram svg missing");
        Assert.Single(root.RootElement.CollectByClass("block-preview-dialog"));
        window.TypeKey(PhysicalKey.Escape);
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-preview-dialog"));
    }

    [Fact]
    public void ExpandDiagramOpensInPlaceSourceEditor()
    {
        var (root, vm, window, clock, platform) = Mount("```mermaid\ngraph TD\nA-->B\n```\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        LeftClick(window, Center(root.RootElement.ByClass("act-expand-diagram")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-context-menu"));
        Assert.Single(root.RootElement.CollectByClass("instant-editor"));
        Assert.True(root.RootElement.CollectByClass("instant-block").Any(element => element.Classes.Contains("editing")),
            "editing block missing");
    }

    [Fact]
    public void ReplaceImagePicksFileAndSwapsAddress()
    {
        var source = Path.Combine(_directory.FullName, "incoming", "next.png");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllBytes(source, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var document = Path.Combine(_directory.FullName, "笔记.md");
        File.WriteAllText(document, "# 标题\n\n![旧图](assets/old.png)\n");
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n![旧图](assets/old.png)\n");
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        Pump(root, clock, platform);
        Assert.True(vm.Store.HasPath);
        OpenBlockMenu(root, window, clock, platform, "instant-block", 1);
        platform.HeadlessStorageProvider.EnqueueOpenFile(HeadlessStorageFile.FromTempPath(source));
        LeftClick(window, Center(root.RootElement.ByClass("act-replace-image")));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return vm.Markdown.Contains("![旧图](assets/next.png)", StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(7)), "replaced address missing: " + vm.Markdown);
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(document)!, "assets", "next.png")));
    }

    [Fact]
    public void CodeBlockMenuKeepsCopyItemsWithoutPreviewEntries()
    {
        var (root, _, window, clock, platform) = Mount("```python\nprint(1)\n```\n\n正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-copy-code"));
        Assert.Single(root.RootElement.CollectByClass("act-copy-source"));
        Assert.Empty(root.RootElement.CollectByClass("act-preview-math"));
        Assert.Empty(root.RootElement.CollectByClass("act-preview-diagram"));
        Assert.Empty(root.RootElement.CollectByClass("act-expand-diagram"));
    }

    [Fact]
    public void ImageMenuRefreshContentTriggersRemoteImagesRefreshChain()
    {
        var (root, vm, window, clock, platform) = Mount("![成都街头](assets/pic.png)\n\n正文段落");
        var refreshes = 0;
        vm.RemoteImagesRefreshRequested += () => refreshes++;
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Single(root.RootElement.CollectByClass("act-refresh-content"));
        LeftClick(window, Center(root.RootElement.ByClass("act-refresh-content")));
        Pump(root, clock, platform);
        Assert.Empty(root.RootElement.CollectByClass("block-context-menu"));
        Assert.Equal(1, refreshes);
        Assert.Equal(vm.T(Lang.StatusBarView.StatusPreviewRefreshed), vm.StatusText);
    }

    [Fact]
    public void ParagraphMenuHasNoRefreshContentItem()
    {
        var (root, _, window, clock, platform) = Mount("正文段落");
        OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
        Assert.Empty(root.RootElement.CollectByClass("act-refresh-content"));
    }

    [Fact]
    public void CommandPaletteRegistersRefreshRemoteImagesAndExecutesChain()
    {
        var (root, vm, window, clock, platform) = Mount("![成都街头](assets/pic.png)\n\n正文段落");
        var refreshes = 0;
        vm.RemoteImagesRefreshRequested += () => refreshes++;
        vm.OpenPalette();
        vm.UpdatePaletteQuery(vm.T(Lang.InstantPane.ElementMenuRefreshContent));
        var entry = Assert.Single(vm.FilteredCommands, command => command.Key == "view.refresh-remote-images");
        Assert.Equal(vm.T(Lang.InstantPane.ElementMenuRefreshContent), entry.Title);
        vm.RunCommand("view.refresh-remote-images");
        Assert.Equal(1, refreshes);
        Assert.Equal(vm.T(Lang.StatusBarView.StatusPreviewRefreshed), vm.StatusText);
    }

    [Fact]
    public void ReadLayoutToolbarDropsRefreshRemoteImagesButton()
    {
        var (root, vm, window, clock, platform) = Mount("![成都街头](assets/pic.png)\n\n正文段落");
        var refreshes = 0;
        vm.RemoteImagesRefreshRequested += () => refreshes++;
        vm.SetLayout("read");
        Pump(root, clock, platform);
        Assert.NotNull(root.RootElement.ByClass("ws-toolbar"));
        Assert.Empty(root.RootElement.CollectByClass("refresh-remote-images"));
        vm.RunCommand("view.refresh-remote-images");
        Assert.Equal(1, refreshes);
    }

    [Fact]
    public void DumpBlockMediaDialogShots()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PROBE_MEDIA_OUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        Directory.CreateDirectory(output);
        var shots = new (string Name, string Markdown, string Item)[]
        {
            ("image-menu", "![成都街头](assets/pic.png)\n\n正文段落", string.Empty),
            ("image-preview", "![成都街头](assets/pic.png)\n\n正文段落", "act-preview-image"),
            ("image-label", "![成都街头](assets/pic.png)\n\n正文段落", "act-edit-image-label"),
            ("math-preview", "$$\nx^2 + y^2 = z^2\n$$\n\n正文段落", "act-preview-math"),
            ("diagram-preview", "```mermaid\ngraph TD\nA-->B\n```\n\n正文段落", "act-preview-diagram"),
            ("link-edit", "[旧文字](https://old.example.com)\n\n正文段落", "act-edit-link"),
        };
        foreach (var (name, markdown, item) in shots)
        {
            var (root, _, window, clock, platform) = Mount(markdown);
            OpenBlockMenu(root, window, clock, platform, "instant-block", 0);
            if (item.Length > 0) LeftClick(window, Center(root.RootElement.ByClass(item)));
            for (var i = 0; i < 40 && root.NeedsFrame; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Assert.NotNull(window.Framebuffer);
            PngCodec.Save(window.Framebuffer, Path.Combine(output, name + ".png"));
            _session?.Dispose();
            _session = null;
        }
    }
}
