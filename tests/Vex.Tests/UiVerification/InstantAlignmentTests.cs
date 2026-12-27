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
public sealed class InstantAlignmentTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public InstantAlignmentTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-instant-alignment-");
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

    private static string Px(Element element, Func<AwAUI.Css.ComputedStyle, object?> read) =>
        read(element.ComputedStyle ?? throw new InvalidOperationException("no style"))?.ToString() ?? string.Empty;

    [Fact]
    public void InstantBlockRhythmMatchesPrototype()
    {
        var (root, _, window, clock, platform) = Mount("# 标题\n\n段落一。\n\n> 引用一行\n\n### 小节\n\n小节后段落。\n");
        Pump(root, clock, platform);
        var quote = Assert.Single(root.RootElement.CollectByClass("plain-quote"));
        Assert.Equal("12px", Px(quote, css => css?.MarginTop));
        var heading3 = root.RootElement.CollectByClass("instant-heading")
            .Single(item => string.Equals(item.GetAttribute("data-level"), "3"));
        Assert.Equal("11px", Px(heading3, css => css?.MarginTop));
        var follower = root.RootElement.CollectByClass("plain-paragraph").Last();
        Assert.Equal("-5px", Px(follower, css => css?.MarginTop));
        RightClick(window, Center(root.RootElement.CollectByClass("paragraph-text").First()));
        Pump(root, clock, platform);
        var menu = root.RootElement.ByClass("block-context-menu");
        var tool = menu.CollectByClass("block-tool").First();
        var icon = tool.ElementChildren.OfType<SvgElement>().First();
        Assert.Equal(14, icon.GetBoundingClientRect().Width);
        var copyas = menu.CollectByClass("act-copyas").First();
        Assert.Single(copyas.ElementChildren.OfType<SvgElement>().Where(item => item.Classes.Contains("block-expand")));
        Assert.Equal(32, menu.CollectByClass("act-convert").First().GetBoundingClientRect().Height);
        LeftClick(window, new Point(20, 500));
        Pump(root, clock, platform);
    }

    [Fact]
    public void MermaidPickerMatchesPrototypeGeometry()
    {
        var (root, vm, window, clock, platform) = Mount("# 标题\n\n段落一。\n");
        Pump(root, clock, platform);
        LeftClick(window, Center(root.RootElement.ByAriaLabel(vm.T(Lang.FormatToolbar.MenuMermaid))));
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(root, clock, platform);
            return root.RootElement.CollectByClass("dg-card").Count > 0;
        }, TimeSpan.FromSeconds(7)), "picker missing");
        var picker = root.RootElement.ByClass("dg-picker");
        Assert.Equal("10px", Px(picker, css => css?.BorderTopLeftRadius));
        var card = root.RootElement.ByClass("dg-card");
        Assert.Equal("6px", Px(card, css => css?.BorderTopLeftRadius));
        Assert.Equal("1.6", Px(card, css => css?.LineHeight));
        var cardRect = card.GetBoundingClientRect();
        var thumb = card.CollectByClass("dg-thumb").First().GetBoundingClientRect();
        Assert.InRange(thumb.Y - cardRect.Y, 10, 12);
        var activeTab = root.RootElement.CollectByClass("dg-tab").First(item => item.Classes.Contains("on"));
        Assert.NotEqual("rgba(0, 0, 0, 0)", Px(activeTab, css => css?.BackgroundColor));
    }
}
