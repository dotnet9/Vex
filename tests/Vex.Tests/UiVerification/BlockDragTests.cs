using System;
using System.IO;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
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
public sealed class BlockDragTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public BlockDragTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-block-drag-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        try { _directory.Delete(recursive: true); } catch { }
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

    private static Point Center(Element element)
    {
        var rect = element.GetBoundingClientRect();
        return new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    private static void SendPointer(HeadlessWindow window, RawPointerEventType type, Point point, PointerButtons buttons, PointerButtons pressed)
    {
        window.SendPointer(new RawPointerEvent(type, PointerType.Mouse, 1, point, buttons, pressed, KeyModifiers.None, TimeSpan.Zero));
    }

    private static void DragHandle(UIRoot root, HeadlessWindow window, ManualUIClock clock, HeadlessPlatform platform, Element handle, float targetY)
    {
        var block = handle.Parent!;
        var rect = block.GetBoundingClientRect();
        SendPointer(window, RawPointerEventType.Move, new Point(rect.X + 6f, rect.Y + rect.Height / 2), PointerButtons.None, PointerButtons.None);
        Pump(root, clock, platform);
        var start = Center(handle);
        SendPointer(window, RawPointerEventType.Move, start, PointerButtons.None, PointerButtons.None);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Down, start, PointerButtons.Left, PointerButtons.Left);
        Pump(root, clock, platform);
        for (var step = 1; step <= 6; step++)
        {
            var y = start.Y + (targetY - start.Y) * step / 6f;
            SendPointer(window, RawPointerEventType.Move, new Point(start.X, y), PointerButtons.None, PointerButtons.Left);
            Pump(root, clock, platform);
        }
        SendPointer(window, RawPointerEventType.Up, new Point(start.X, targetY), PointerButtons.Left, PointerButtons.None);
        Pump(root, clock, platform);
    }

    [Fact]
    public void HandleDragMovesLastParagraphToTop()
    {
        var (root, vm, window, clock, platform) = Mount("第一段\n\n第二段\n\n第三段");
        var handles = root.RootElement.CollectByClass("block-handle");
        Assert.Equal(3, handles.Count);
        var firstBlock = root.RootElement.CollectByClass("plain-paragraph")[0];
        var targetY = firstBlock.GetBoundingClientRect().Y - 4f;
        DragHandle(root, window, clock, platform, handles[2], targetY);
        Assert.Equal("第三段\n\n第一段\n\n第二段\n\n", vm.Markdown);
        Assert.Empty(root.RootElement.CollectByClass("drop-before"));
        Assert.Empty(root.RootElement.CollectByClass("drop-after"));
    }

    [Fact]
    public void HandleDragKeepsTightListSeparators()
    {
        var (root, vm, window, clock, platform) = Mount("- 甲\n- 乙\n- 丙\n");
        var handles = root.RootElement.CollectByClass("block-handle");
        Assert.Equal(3, handles.Count);
        var rows = root.RootElement.CollectByClass("instant-block");
        Assert.True(rows.Count >= 3, "rows=" + rows.Count);
        var targetY = rows[2].GetBoundingClientRect().Bottom + 6f;
        DragHandle(root, window, clock, platform, handles[0], targetY);
        Assert.Equal("- 乙\n- 丙\n- 甲\n", vm.Markdown);
    }

    [Fact]
    public void EscapeCancelsDragWithoutReorder()
    {
        var (root, vm, window, clock, platform) = Mount("第一段\n\n第二段\n\n第三段");
        var handles = root.RootElement.CollectByClass("block-handle");
        var block = handles[1].Parent!;
        var rect = block.GetBoundingClientRect();
        SendPointer(window, RawPointerEventType.Move, new Point(rect.X + 6f, rect.Y + rect.Height / 2), PointerButtons.None, PointerButtons.None);
        Pump(root, clock, platform);
        var start = Center(handles[1]);
        SendPointer(window, RawPointerEventType.Move, start, PointerButtons.None, PointerButtons.None);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Down, start, PointerButtons.Left, PointerButtons.Left);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Move, new Point(start.X, start.Y - 40f), PointerButtons.None, PointerButtons.Left);
        Pump(root, clock, platform);
        window.TypeKey(PhysicalKey.Escape);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Move, new Point(start.X, start.Y - 80f), PointerButtons.None, PointerButtons.Left);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Up, new Point(start.X, start.Y - 80f), PointerButtons.Left, PointerButtons.None);
        Pump(root, clock, platform);
        Assert.Equal("第一段\n\n第二段\n\n第三段", vm.Markdown);
        Assert.Empty(root.RootElement.CollectByClass("drop-before"));
    }

    [Fact]
    public void ShortHandlePressDoesNotReorderOrEdit()
    {
        var (root, vm, window, clock, platform) = Mount("第一段\n\n第二段");
        var handles = root.RootElement.CollectByClass("block-handle");
        Assert.Equal(2, handles.Count);
        var block = handles[0].Parent!;
        var rect = block.GetBoundingClientRect();
        SendPointer(window, RawPointerEventType.Move, new Point(rect.X + 6f, rect.Y + rect.Height / 2), PointerButtons.None, PointerButtons.None);
        Pump(root, clock, platform);
        var start = Center(handles[0]);
        SendPointer(window, RawPointerEventType.Move, start, PointerButtons.None, PointerButtons.None);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Down, start, PointerButtons.Left, PointerButtons.Left);
        Pump(root, clock, platform);
        SendPointer(window, RawPointerEventType.Up, start, PointerButtons.Left, PointerButtons.None);
        Pump(root, clock, platform);
        Assert.Equal("第一段\n\n第二段", vm.Markdown);
        Assert.Empty(root.RootElement.CollectByClass("instant-editor"));
    }
}
