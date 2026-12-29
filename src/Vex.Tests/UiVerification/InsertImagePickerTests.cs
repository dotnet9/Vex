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
public sealed class InsertImagePickerTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public InsertImagePickerTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-insert-image-picker-");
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
        theme.Set("light");
        var language = new I18nService();
        language.SetCulture("zh-CN");
        var vm = new WorkbenchViewModel(store, files, language,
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

    [Fact]
    public void ToolbarImagePickerCopiesIntoAssetsAndInsertsLink()
    {
        var source = Path.Combine(_directory.FullName, "incoming", "pic.png");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var bytes = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3 };
        File.WriteAllBytes(source, bytes);
        var document = Path.Combine(_directory.FullName, "笔记.md");
        File.WriteAllText(document, "# 标题\n\n正文。\n");
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n正文。\n");
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        Pump(root, clock, platform);
        Assert.True(vm.Store.HasPath);
        platform.HeadlessStorageProvider.EnqueueOpenFile(HeadlessStorageFile.FromTempPath(source));
        LeftClick(window, Center(root.RootElement.ByAriaLabel(vm.T(Lang.FormatToolbar.Image))));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return vm.Markdown.Contains("![pic](assets/pic.png)", StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(7)), "image link missing: " + vm.Markdown);
        var copied = Path.Combine(Path.GetDirectoryName(document)!, "assets", "pic.png");
        Assert.True(File.Exists(copied));
        Assert.Equal(bytes, File.ReadAllBytes(copied));
        Assert.Equal("![pic](assets/pic.png)# 标题\n\n正文。\n", vm.Markdown);
    }

    [Fact]
    public void ToolbarImagePickerKeepsPlaceholderWhenCanceled()
    {
        var document = Path.Combine(_directory.FullName, "笔记.md");
        File.WriteAllText(document, "# 标题\n\n正文。\n");
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n正文。\n");
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        Pump(root, clock, platform);
        platform.HeadlessStorageProvider.EnqueueOpenFile(null);
        LeftClick(window, Center(root.RootElement.ByAriaLabel(vm.T(Lang.FormatToolbar.Image))));
        for (var i = 0; i < 10; i++) Pump(root, clock, platform);
        Assert.DoesNotContain("](", vm.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void CommandPaletteImageInsertsPickedFile()
    {
        var source = Path.Combine(_directory.FullName, "incoming", "shot.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        var bytes = new byte[] { 255, 216, 255, 224, 7, 8, 9 };
        File.WriteAllBytes(source, bytes);
        var document = Path.Combine(_directory.FullName, "笔记.md");
        File.WriteAllText(document, "# 标题\n\n正文。\n");
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n正文。\n");
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        Pump(root, clock, platform);
        platform.HeadlessStorageProvider.EnqueueOpenFile(HeadlessStorageFile.FromTempPath(source));
        vm.RunCommand("insert.image");
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return vm.Markdown.Contains("![shot](assets/shot.jpg)", StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(7)), "image link missing: " + vm.Markdown);
        var copied = Path.Combine(Path.GetDirectoryName(document)!, "assets", "shot.jpg");
        Assert.True(File.Exists(copied));
        Assert.Equal(bytes, File.ReadAllBytes(copied));
        Assert.Equal("![shot](assets/shot.jpg)# 标题\n\n正文。\n", vm.Markdown);
    }
}
