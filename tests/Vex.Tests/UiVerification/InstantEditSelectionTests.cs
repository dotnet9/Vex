using System;
using System.IO;
using System.Linq;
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
public sealed class InstantEditSelectionTests : IDisposable
{
    private const string Sample = "甲乙丙丁\n\n戊己庚辛壬癸\n\n子丑寅卯";

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private readonly string _workspaceRoot;
    private IDisposable? _lifetimeSession;

    public InstantEditSelectionTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-edit-selection", Guid.NewGuid().ToString("N"));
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
            CodeWF.Toolkit.Logging.Logger.Warn($"[EditSelectionCleanup] {error}", error);
        }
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

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, HeadlessPlatform Platform, ManualUIClock Clock) MountInstant()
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
        vm.SetMarkdown(Sample);
        Pump(platform, clock, 12);
        return (root!, vm, window, platform, clock);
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
        }
    }

    private static Element FirstParagraph(UIRoot root) =>
        root.RootElement.CollectByClass("plain-paragraph")[0];

    private static (Point Left, Point Right) EdgePoints(Element block)
    {
        var rect = block.GetBoundingClientRect();
        return (new Point(rect.X + 2f, rect.Y + rect.Height / 2), new Point(rect.X + rect.Width - 2f, rect.Y + rect.Height / 2));
    }

    private static void SendPointer(HeadlessWindow window, RawPointerEventType type, Point point, PointerButtons buttons, PointerButtons pressed)
    {
        window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, buttons, pressed, KeyModifiers.None, TimeSpan.Zero));
    }

    private static void SendDrag(HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock, UIRoot root, Point from, Point to)
    {
        SendPointer(window, RawPointerEventType.Down, from, PointerButtons.Left, PointerButtons.Left);
        Pump(platform, clock, 2);
        for (var step = 1; step <= 6; step++)
        {
            var x = from.X + (to.X - from.X) * step / 6f;
            var y = from.Y + (to.Y - from.Y) * step / 6f;
            SendPointer(window, RawPointerEventType.Move, new Point(x, y), PointerButtons.None, PointerButtons.Left);
            Pump(platform, clock, 3);
        }
        SendPointer(window, RawPointerEventType.Up, to, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);
    }

    [Fact]
    public void DragAcrossBlocks_SelectsAndCopiesInEditMode()
    {
        var (root, vm, window, platform, clock) = MountInstant();
        var first = FirstParagraph(root);
        var second = root.RootElement.CollectByClass("plain-paragraph")[1];
        var from = EdgePoints(first).Left;
        var secondRect = second.GetBoundingClientRect();
        SendDrag(window, platform, clock, root, from, new Point(secondRect.X + secondRect.Width - 2f, secondRect.Y + secondRect.Height / 2));

        Assert.True(root.RootElement.CollectByClass("instant-sel").Count >= 2, "selection should span two blocks");

        window.TypeKey(PhysicalKey.KeyC, KeyModifiers.Control);
        PumpAll(platform, clock, root);
        var clipboard = root.Input.Clipboard ?? throw new InvalidOperationException("clipboard unavailable");
        var text = clipboard.GetTextAsync().GetAwaiter().GetResult();
        Assert.Contains("甲乙丙丁", text);
        Assert.Contains("戊己庚辛壬癸", text);
    }

    [Fact]
    public void ClickWithoutDrag_StartsBlockEdit()
    {
        var (root, vm, window, platform, clock) = MountInstant();
        var (point, other) = EdgePoints(FirstParagraph(root));
        SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, other, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);

        Assert.Empty(root.RootElement.CollectByClass("instant-sel"));
        Assert.Equal(Sample, vm.Markdown);
        Assert.NotEmpty(root.RootElement.CollectByClass("instant-editor"));
    }

    [Fact]
    public void DragThenClick_ClearsSelectionAndStartsEdit()
    {
        var (root, vm, window, platform, clock) = MountInstant();
        var first = FirstParagraph(root);
        var second = root.RootElement.CollectByClass("plain-paragraph")[1];
        var from = EdgePoints(first).Left;
        var secondRect = second.GetBoundingClientRect();
        SendDrag(window, platform, clock, root, from, new Point(secondRect.X + secondRect.Width - 2f, secondRect.Y + secondRect.Height / 2));
        Assert.NotEmpty(root.RootElement.CollectByClass("instant-sel"));

        var (point, other) = EdgePoints(second);
        SendPointer(window, RawPointerEventType.Down, point, PointerButtons.Left, PointerButtons.Left);
        SendPointer(window, RawPointerEventType.Up, other, PointerButtons.Left, PointerButtons.None);
        PumpAll(platform, clock, root);

        Assert.Empty(root.RootElement.CollectByClass("instant-sel"));
        Assert.NotEmpty(root.RootElement.CollectByClass("instant-editor"));
    }

    [Fact]
    public void EscapeClearsSelectionInEditMode()
    {
        var (root, vm, window, platform, clock) = MountInstant();
        var first = FirstParagraph(root);
        var (from, to) = EdgePoints(first);
        SendDrag(window, platform, clock, root, from, to);
        Assert.NotEmpty(root.RootElement.CollectByClass("instant-sel"));

        window.TypeKey(PhysicalKey.Escape);
        PumpAll(platform, clock, root);

        Assert.Empty(root.RootElement.CollectByClass("instant-sel"));
    }
}
