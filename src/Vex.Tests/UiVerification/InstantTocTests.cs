using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
using AwAUI.Text.Testing;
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
public sealed class InstantTocTests : IDisposable
{
    private const string Document = "[TOC]\n\n# 一级标题\n\n引导段落。\n\n## 二级标题\n\n收尾正文。\n";

    private readonly string _workspaceRoot;

    public InstantTocTests()
    {
        _workspaceRoot = Path.Combine(Path.GetTempPath(), "vex-instant-toc", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workspaceRoot);
    }

    public void Dispose()
    {
        TestDirectory.Delete(_workspaceRoot);
    }

    private WorkbenchViewModel CreateVm()
    {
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
        vm.SetMarkdown(Document);
        return vm;
    }

    private static void Pump(UIRoot root, ManualUIClock clock, HeadlessPlatform platform, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            root.RunFrame();
        }
    }

    private static Element? FindByClass(Element element, string className)
    {
        if (element.GetAttribute("class")?.Contains(className) == true) return element;
        foreach (var child in element.Children)
        {
            var found = FindByClass(child, className);
            if (found is not null) return found;
        }
        return null;
    }

    [Fact]
    public void InstantPane_TocBlockRendersOutlineEntries()
    {
        var pipeline = new RenderPipeline(new TestTextEngine());
        var stylesDirectory = Path.Combine(AppContext.BaseDirectory, "Styles");
        foreach (var css in Directory.GetFiles(stylesDirectory, "*.css"))
        {
            pipeline.AddStyleSheet(File.ReadAllText(css), Path.GetFileName(css));
        }
        pipeline.SetViewport(new Size(1180, 760), 1);
        var root = new UIRoot { Pipeline = pipeline };
        var pane = new InstantPane { Vm = CreateVm(), Reader = true };
        root.Mount(pane);
        for (var i = 0; i < 10; i++)
        {
            root.RunFrame();
        }
        var entries = root.RootElement.CollectByClass("instant-toc-entry");
        Assert.NotEmpty(entries);
        var text = string.Join("|", entries.Select(entry => entry.TextContent));
        Assert.Contains("一级标题", text);
        Assert.Contains("二级标题", text);
        Assert.Empty(root.RootElement.CollectByClass("instant-toc-empty"));
    }

    private sealed class Host(InstantPane pane) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = pane;
        }
    }

    [Fact]
    public void InstantPane_TocEntryClickDoesNotOpenEditor()
    {
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(900, 640) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var pane = new InstantPane { Vm = CreateVm(), Reader = true };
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
        using var session = lifetime.Attach(new Host(pane), []);
        Pump(root!, clock, platform, 12);

        var entry = FindByClass(root!.RootElement, "instant-toc-entry");
        Assert.NotNull(entry);
        var rect = entry!.GetBoundingClientRect();
        var press = new Point(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, press, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, press, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(root!, clock, platform, 6);

        var activeField = typeof(InstantPane).GetField("_activeIndex", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(activeField);
        var state = (AwAUI.UI.State<int>)activeField!.GetValue(pane)!;
        Assert.Equal(-1, state.Peek());
        Assert.NotNull(FindByClass(root.RootElement, "instant-toc-entry"));
    }
}
