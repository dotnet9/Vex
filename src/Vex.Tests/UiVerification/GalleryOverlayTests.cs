using System;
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
public sealed class GalleryOverlayTests
{
    private const int Width = 1440;
    private const int Height = 900;

    private sealed class Harness : IDisposable
    {
        public WorkbenchViewModel Vm = null!;
        public ThemeService Theme = null!;
        public UIRoot Root = null!;
        public HeadlessWindow Window = null!;
        private readonly SingleViewApplicationLifetime _lifetime;
        private readonly IDisposable _session;
        private readonly ManualUIClock _clock;
        private readonly HeadlessPlatform _platform;

        public Harness(bool dark)
        {
            var directory = Directory.CreateTempSubdirectory("vex-gallery-");
            AwA.Arc.ArcTheme.Register();
            TitleBar.WindowsChromeOverride = true;
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            Theme = new ThemeService();
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            Theme.SetPalette("indigo");
            Theme.Set(dark ? "dark" : "light");
            var language = new I18nService();
            language.SetCulture("zh-CN");
            var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
            Vm = new WorkbenchViewModel(store, files, language, recent, drafts, Theme,
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            var folder = directory.CreateSubdirectory("samples");
            foreach (var filename in new[] { "排版与写作" })
            {
                File.WriteAllText(Path.Combine(folder.FullName, filename + ".md"), string.Empty);
                Vm.MountRoot(folder.FullName);
            }
            store.SaveAsync(Path.Combine(folder.FullName, "排版与写作.md"), "# 标题\n\n正文。\n").GetAwaiter().GetResult();
            Vm.SetLayout("instant");
            Vm.SetTypography("Simple");
            _platform = new HeadlessPlatform { DefaultScale = 1 };
            Window = (HeadlessWindow)_platform.CreateWindow(new WindowOptions { Size = new Size(Width, Height) });
            using var renderer = new SoftwareRenderBackend();
            _clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            UIRoot? root = null;
            _lifetime = new SingleViewApplicationLifetime(Window, _platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = _clock;
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            _session = _lifetime.Attach(new Preview(Vm, templates), []);
            Root = root!;
            for (var i = 0; i < 12; i++) Pump();
        }

        public void Pump()
        {
            _clock.Advance(_platform.FrameInterval);
            _platform.RunFrame();
        }

        public Element WaitFor(string name)
        {
            Assert.True(SpinWait.SpinUntil(() =>
            {
                Pump();
                return Root.RootElement.CollectByClass(name).Count > 0;
            }, TimeSpan.FromSeconds(7)), "missing " + name);
            return Root.RootElement.ByClass(name);
        }

        public void Click(Element element)
        {
            var rect = element.GetBoundingClientRect();
            var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            Window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
            Window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            Pump();
        }

        public void Dispose()
        {
            _session.Dispose();
        }
    }

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private static void InRange(float actual, float expected, float tolerance = 1f)
    {
        Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }

    [Fact]
    public void TypographyGallery_AlignedToPrototype()
    {
        using var harness = new Harness(dark: false);
        harness.Click(harness.WaitFor("type-trigger"));
        var gallery = harness.WaitFor("type-gallery");
        var bounds = gallery.GetBoundingClientRect();
        Assert.Equal(Width - 13 - 720, bounds.X, 1);
        Assert.Equal(112, bounds.Y, 1);
        Assert.Equal(720, bounds.Width, 1);
        Assert.Equal(680, bounds.Height, 1);

        var cards = harness.Root.RootElement.CollectByClass("type-card");
        Assert.Equal(14, cards.Count);
        var first = cards[0].GetBoundingClientRect();
        InRange(first.X, 725);
        Assert.Equal(181, first.Y, 1);
        InRange(first.Width, 162.5f, 1);
        Assert.Equal(150, first.Height, 1);
        Assert.Equal(339, cards[4].GetBoundingClientRect().Y, 1);
        Assert.Equal(501, cards[8].GetBoundingClientRect().Y, 1);
        Assert.Equal(664, cards[12].GetBoundingClientRect().Y, 1);
        Assert.Equal(125, cards[12].GetBoundingClientRect().Height, 1);
        var add = cards[13].GetBoundingClientRect();
        Assert.Equal(797, add.Y, 1);
        InRange(add.Width, 674, 1);
        Assert.Equal(44, add.Height, 1);

        var softSample = cards[0].CollectByClass("type-sample")[0];
        InRange(softSample.GetBoundingClientRect().Height, 45.6f, 1);
        var softColor = softSample.ComputedStyle!.Color.Resolve(default);
        Assert.InRange(softColor.R, 0.27f, 0.30f);
        Assert.InRange(softColor.G, 0.35f, 0.38f);
        Assert.InRange(softColor.B, 0.33f, 0.36f);

        var inkSample = cards[3].CollectByClass("type-sample")[0];
        Assert.Equal(18.85, (double)inkSample.ComputedStyle!.FontSize, 1);
        Assert.Equal(600, inkSample.ComputedStyle!.FontWeight);
        Assert.Equal(3, cards[0].CollectByClass("type-quote")[0].ComputedStyle!.BorderLeftWidth, 1);
        Assert.Equal(0, cards[12].CollectByClass("type-quote")[0].ComputedStyle!.BorderLeftWidth, 1);
        Assert.Equal(13, cards[0].CollectByClass("type-quote")[0].ComputedStyle!.PaddingBottom.Resolve(100), 1);
        Assert.Equal(600, cards[0].CollectByClass("type-badge")[0].ComputedStyle!.FontWeight);

        var density = harness.Root.RootElement.ByClass("type-density");
        var densityBounds = density.GetBoundingClientRect();
        Assert.Equal(320, densityBounds.Width, 1);
        Assert.Equal(30, densityBounds.Height, 1);
        var options = density.CollectByClass("appearance-option");
        Assert.Equal(3, options.Count);
        InRange(options[0].GetBoundingClientRect().Width, 100.7f, 1);
        InRange(options[1].GetBoundingClientRect().X - options[0].GetBoundingClientRect().Right, 6, 1);
        var activeBackground = options[1].ComputedStyle!.BackgroundColor.Resolve(default);
        Assert.InRange(activeBackground.R, 0.99f, 1f);

        var activeTrigger = harness.Root.RootElement.ByClass("type-trigger");
        Assert.Contains("active", activeTrigger.Classes);
        harness.Click(activeTrigger);
        Assert.Empty(harness.Root.RootElement.CollectByClass("type-gallery"));
    }

    [Fact]
    public void TypographyGallery_AccentsFollowTheme()
    {
        using var harness = new Harness(dark: true);
        harness.Click(harness.WaitFor("type-trigger"));
        var gallery = harness.WaitFor("type-gallery");
        var background = gallery.ComputedStyle!.BackgroundColor.Resolve(default);
        Assert.InRange(background.R, 0.07f, 0.09f);
        Assert.InRange(background.G, 0.07f, 0.09f);
        Assert.InRange(background.B, 0.07f, 0.09f);
        var cards = harness.Root.RootElement.CollectByClass("type-card");
        var softColor = cards[0].CollectByClass("type-sample")[0].ComputedStyle!.Color.Resolve(default);
        Assert.InRange(softColor.R, 0.58f, 0.62f);
        Assert.InRange(softColor.G, 0.70f, 0.74f);
        Assert.InRange(softColor.B, 0.64f, 0.68f);
        var yamabuki = cards[8].CollectByClass("type-sample")[0];
        Assert.Equal(650, yamabuki.ComputedStyle!.FontWeight);
        Assert.Equal(21.125, (double)yamabuki.ComputedStyle.FontSize, 1);
    }

    [Fact]
    public void AppearancePopup_AlignedToPrototype()
    {
        using var harness = new Harness(dark: false);
        harness.Click(harness.WaitFor("appearance-trigger"));
        var popup = harness.WaitFor("appearance-popup");
        var bounds = popup.GetBoundingClientRect();
        Assert.Equal(777, bounds.X, 1);
        Assert.Equal(36, bounds.Y, 1);
        Assert.Equal(430, bounds.Width, 1);
        Assert.InRange(bounds.Height, 515f, 518f);
        var background = popup.ComputedStyle!.BackgroundColor.Resolve(default);
        Assert.InRange(background.R, 0.99f, 1f);
        Assert.InRange(background.G, 0.99f, 1f);
        Assert.Equal(1, background.B, 0.01f);

        var headings = popup.CollectByClass("appearance-heading");
        Assert.Equal(3, headings.Count);
        Assert.Equal(51, headings[0].GetBoundingClientRect().Y, 1);
        Assert.Equal(112, headings[1].GetBoundingClientRect().Y, 1);
        Assert.Equal(172, headings[2].GetBoundingClientRect().Y, 1);
        var switches = popup.CollectByClass("appearance-switch");
        Assert.Equal(2, switches.Count);
        Assert.Equal(79, switches[0].GetBoundingClientRect().Y, 1);
        Assert.Equal(138, switches[1].GetBoundingClientRect().Y, 1);
        var options = switches[0].CollectByClass("appearance-option");
        InRange(options[0].GetBoundingClientRect().Width, 127.3f, 1);
        var activeThumb = options[1].ComputedStyle!.BackgroundColor.Resolve(default);
        Assert.InRange(activeThumb.R, 0.99f, 1f);
        Assert.Equal(600, options[1].ComputedStyle!.FontWeight);

        var swatches = popup.CollectByClass("swatch");
        Assert.Equal(9, swatches.Count);
        var firstSwatch = swatches[0].GetBoundingClientRect();
        Assert.Equal(197, firstSwatch.Y, 1);
        Assert.Equal(129, firstSwatch.Width, 1);
        Assert.Equal(77, firstSwatch.Height, 1);
        var sample = swatches[0].CollectByClass("swatch-sample")[0];
        Assert.Equal(38, sample.GetBoundingClientRect().Height, 1);
        var lines = swatches[0].CollectByClass("swatch-lines")[0];
        Assert.Equal(2, lines.ElementChildren.Count);

        var recommended = swatches[0].CollectByClass("recommended")[0];
        var badge = recommended.GetBoundingClientRect();
        Assert.Equal(14, badge.Height, 1);
        Assert.InRange(badge.Y - firstSwatch.Y, 6, 9);
        Assert.Equal(600, recommended.ComputedStyle!.FontWeight);

        var selected = swatches[1];
        Assert.Contains("selected", selected.Classes);
        Assert.Equal(1, selected.ComputedStyle!.BorderTopWidth, 1);
        Assert.Equal(7, selected.ComputedStyle.PaddingTop.Resolve(100), 1);
        var check = selected.CollectByClass("swatch-check")[0];
        Assert.Equal(15, (double)check.ComputedStyle!.FontSize, 1);

        var addPalette = popup.CollectByClass("new-palette")[0];
        var addBounds = addPalette.GetBoundingClientRect();
        Assert.Equal(446, addBounds.Y, 1);
        Assert.Equal(129, addBounds.Width, 1);
        Assert.Equal(92, addBounds.Height, 1);
    }

    [Fact]
    public void AppearancePopup_DarkUsesPopoverColors()
    {
        using var harness = new Harness(dark: true);
        harness.Click(harness.WaitFor("appearance-trigger"));
        var popup = harness.WaitFor("appearance-popup");
        var background = popup.ComputedStyle!.BackgroundColor.Resolve(default);
        Assert.InRange(background.R, 0.07f, 0.09f);
        Assert.InRange(background.G, 0.07f, 0.09f);
        Assert.InRange(background.B, 0.07f, 0.09f);
        var swatches = popup.CollectByClass("swatch");
        var selected = swatches[1];
        Assert.Contains("selected", selected.Classes);
        Assert.Equal(1, selected.ComputedStyle!.BorderTopWidth, 1);
        var option = popup.CollectByClass("appearance-option").First(item => item.Classes.Contains("active"));
        Assert.Equal(600, option.ComputedStyle!.FontWeight);
    }
}
