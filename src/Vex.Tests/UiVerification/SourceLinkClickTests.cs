using System;
using System.IO;
using System.Threading;
using AwA.Arc;
using AwA.Arc.Editor;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Themes.Fluent;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class SourceLinkClickTests : IDisposable
{
    private const string LocalDocument = "[快速开始](指南.md)\n\n正文。";
    private const string WebDocument = "[a.example](https://b.example/path)\n\n正文。";
    private const int LinkSpanEnd = 13;

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private readonly string _workspaceRoot;
    private IDisposable? _lifetimeSession;

    public SourceLinkClickTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-source-links", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        _lifetimeSession?.Dispose();
        _lifetimeSession = null;
        try
        {
            Directory.Delete(_workspaceRoot, recursive: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"[SourceLinkClickTests] {error.Message}");
        }
    }

    [Fact]
    public void CtrlClick_LocalRelativeLink_OpensInApp()
    {
        var document = Path.Combine(_workspaceRoot, "笔记.md");
        File.WriteAllText(document, LocalDocument);
        File.WriteAllText(Path.Combine(_workspaceRoot, "指南.md"), "指南正文\n");
        var (root, vm, window, clock, platform) = Mount();
        vm.SetLayout("source");
        Pump(platform, clock, 8);
        Assert.NotNull(root.RootElement.ByClass("source-editor"));
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        PumpAll(platform, clock, root);
        var point = FindLinkPoint(root, vm, window, platform, clock);
        Assert.True(point is not null, "link line not found");
        string? requested = null;
        vm.DocumentRequested += path => requested = path;
        Send(window, RawPointerEventType.Down, point.Value, KeyModifiers.Control);
        Send(window, RawPointerEventType.Up, point.Value, KeyModifiers.Control);
        PumpAll(platform, clock, root);
        Assert.Equal(Path.Combine(_workspaceRoot, "指南.md"), requested);
    }

    [Fact]
    public void CtrlClick_MismatchedWebLink_RaisesConfirmation()
    {
        var document = Path.Combine(_workspaceRoot, "笔记.md");
        File.WriteAllText(document, WebDocument);
        var (root, vm, window, clock, platform) = Mount();
        vm.SetLayout("source");
        Pump(platform, clock, 8);
        Assert.NotNull(root.RootElement.ByClass("source-editor"));
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        PumpAll(platform, clock, root);
        var point = FindLinkPoint(root, vm, window, platform, clock);
        Assert.True(point is not null, "link line not found");
        string? requested = null;
        string? confirmed = null;
        vm.DocumentRequested += path => requested = path;
        vm.LinkConfirmationRequested += (_, url) => confirmed = url;
        Send(window, RawPointerEventType.Down, point.Value, KeyModifiers.Control);
        Send(window, RawPointerEventType.Up, point.Value, KeyModifiers.Control);
        PumpAll(platform, clock, root);
        Assert.Null(requested);
        Assert.Equal("https://b.example/path", confirmed);
    }

    [Fact]
    public void PlainClick_Link_DoesNotOpenOrConfirm()
    {
        var document = Path.Combine(_workspaceRoot, "笔记.md");
        File.WriteAllText(document, LocalDocument);
        File.WriteAllText(Path.Combine(_workspaceRoot, "指南.md"), "指南正文\n");
        var (root, vm, window, clock, platform) = Mount();
        vm.SetLayout("source");
        Pump(platform, clock, 8);
        vm.OpenPathAsync(document).GetAwaiter().GetResult();
        PumpAll(platform, clock, root);
        var point = FindLinkPoint(root, vm, window, platform, clock);
        Assert.True(point is not null, "link line not found");
        string? requested = null;
        string? confirmed = null;
        vm.DocumentRequested += path => requested = path;
        vm.LinkConfirmationRequested += (_, url) => confirmed = url;
        Send(window, RawPointerEventType.Down, point.Value, KeyModifiers.None);
        Send(window, RawPointerEventType.Up, point.Value, KeyModifiers.None);
        PumpAll(platform, clock, root);
        Assert.Null(requested);
        Assert.Null(confirmed);
        Assert.True(vm.EditorSelection().Length == 0, "plain click must keep caret-only selection");
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, ManualUIClock Clock, HeadlessPlatform Platform) Mount()
    {
        var vm = CreateViewModel();
        vm.ThemeService.Set("light");
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1180, 760) });
        var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_workspaceRoot, "templates"));
        var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
        {
            HostConfiguring = host =>
            {
                root = host.Root;
                root.Clock = clock;
                host.UseFluentTheme();
                AwA.Arc.ArcTheme.Attach(host.Root);
            }
        };
        _lifetimeSession = lifetime.Attach(new Probe(vm, templates), []);
        Pump(platform, clock, 12);
        return (root!, vm, window, clock, platform);
    }

    private WorkbenchViewModel CreateViewModel()
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(_workspaceRoot, "recent.json")),
            new AutoSaveDraftService(Path.Combine(_workspaceRoot, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private Point? FindLinkPoint(UIRoot root, WorkbenchViewModel vm, HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock)
    {
        var pane = root.RootElement.ByClass("editor-pane");
        var rect = pane.GetBoundingClientRect();
        for (var dy = 12f; dy <= 160f; dy += 3f)
        {
            var point = new Point(rect.X + 80f, rect.Y + dy);
            Send(window, RawPointerEventType.Down, point, KeyModifiers.None);
            Send(window, RawPointerEventType.Up, point, KeyModifiers.None);
            PumpAll(platform, clock, root);
            var offset = vm.EditorSelection().StartOffset;
            if (offset is >= 0 and <= LinkSpanEnd)
            {
                Send(window, RawPointerEventType.Down, point, KeyModifiers.None);
                Send(window, RawPointerEventType.Up, point, KeyModifiers.None);
                PumpAll(platform, clock, root);
                return point;
            }
        }
        return null;
    }

    private static void Send(HeadlessWindow window, RawPointerEventType type, Point point, KeyModifiers modifiers)
    {
        var pressed = type == RawPointerEventType.Down ? PointerButtons.Left : PointerButtons.None;
        window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, PointerButtons.Left, pressed, modifiers, TimeSpan.Zero));
    }

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static void PumpAll(HeadlessPlatform platform, ManualUIClock clock, UIRoot root)
    {
        for (var i = 0; i < 30; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root?.RunFrame();
        }
    }

    [Fact]
    public void HoverProvider_ShowsLinkMarkdown_OnlyOnLinkSpan()
    {
        var provider = new SourceLinkHoverProvider(() => LocalDocument);
        var hover = provider.ProvideHoverAsync(null!, new AwA.Arc.Editor.TextPosition(1, 5), CancellationToken.None).GetAwaiter().GetResult();
        Assert.NotNull(hover);
        Assert.Contains("快速开始", hover!.Markdown);
        Assert.Contains("指南.md", hover.Markdown);
        Assert.Equal(1, hover.Range!.Value.StartLineNumber);
        Assert.Equal(1, hover.Range!.Value.EndLineNumber);
        var tail = provider.ProvideHoverAsync(null!, new AwA.Arc.Editor.TextPosition(3, 1), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Null(tail);
    }
}
