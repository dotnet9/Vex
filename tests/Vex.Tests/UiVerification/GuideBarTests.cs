using System;
using System.IO;
using System.Linq;
using System.Reflection;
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
public sealed class GuideBarTests
{
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private static WorkbenchViewModel CreateViewModel(string root)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(root, "recent.json")),
            new AutoSaveDraftService(Path.Combine(root, "drafts")),
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    [Fact]
    public void LiveGuide_TypesDemoTextIntoEditor()
    {
        var directory = Directory.CreateTempSubdirectory("vex-guidebar-type-");
        try
        {
            var vm = CreateViewModel(directory.FullName);
            vm.NewDocument();
            vm.SetMarkdown("草稿正文");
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
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            Pump(platform, clock, 10);
            vm.StartGuide();
            Pump(platform, clock, 4);
            var target = GuideScript.Stage0;
            Assert.NotEqual("草稿正文", target);
            vm.BeginGuide();
            Pump(platform, clock, 4);
            Assert.Equal("live", vm.GuideMode);
            Assert.Equal(0, vm.GuideStep);
            Pump(platform, clock, 8);
            var typed = vm.Markdown;
            Assert.False(vm.GuideGateReady);
            vm.NextGuideStep();
            Assert.Equal("live", vm.GuideMode);
            Assert.True(typed.Length > 0, "typing should have started within a few frames");
            Assert.True(typed.Length < target.Length);
            Assert.Equal(target[..typed.Length], typed);
            Assert.NotEmpty(root!.RootElement.CollectByClass("instant-pane-root"));
            Pump(platform, clock, 24);
            var mid = vm.Markdown;
            Assert.True(mid.Length > typed.Length, "typed text must grow across frames");
            Assert.Equal(target[..mid.Length], mid);
            for (var i = 0; vm.Markdown.Length < target.Length && i < 400; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Assert.Equal(target, vm.Markdown);
            Assert.NotEmpty(root.RootElement.CollectByClass("heading-label"));
            void Click(string selector, int count = 12)
            {
                var targets = root.RootElement.CollectByClass(selector);
                Assert.True(targets.Count > 0, $"step={vm.GuideStep} missing={selector} hint={root.RootElement.ByClass("guide-desc").TextContent}");
                var bounds = targets[0].GetBoundingClientRect();
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Pump(platform, clock, count);
            }
            void Complete(int step)
            {
                for (var i = 0; i < 160 && !vm.GuideGateReady; i++)
                {
                    clock.Advance(TimeSpan.FromMilliseconds(100));
                    platform.RunFrame();
                }
                Assert.True(vm.GuideGateReady, $"step={step} layout={vm.Layout} hint={root.RootElement.ByClass("guide-desc").TextContent}");
                Pump(platform, clock, 4);
                Click("guide-primary");
                Assert.True(vm.GuideMode is "result" or "final");
                if (step >= 1)
                {
                    var ghost = root.RootElement.ByClass("guide-ghost");
                    Assert.True(ghost.TextContent.StartsWith("←", StringComparison.Ordinal), $"result card previous button should carry the arrow prefix: {ghost.TextContent}");
                }
                Click("guide-primary");
                if (step < 5)
                {
                    Assert.Equal(step + 1, vm.GuideStep);
                    Assert.False(vm.GuideGateReady);
                }
            }
            Pump(platform, clock, 8);
            Click("guide-map");
            Assert.Equal("instant", vm.Layout);
            Assert.False(vm.GuideGateReady);
            window.TypeKey(PhysicalKey.Tab);
            Assert.NotNull(root.FocusManager.FocusedElement);
            Click("layout-trigger");
            Click("preset-map");
            Assert.Equal("instant", vm.Layout);
            Click("preset-source");
            Assert.Equal("source", vm.Layout);
            Click("layout-trigger");
            Click("preset-instant");
            Complete(0);
            Click("outline-toggle");
            Click("guide-map");
            Complete(1);
            Click("type-trigger");
            Click("type-card", 60);
            Complete(2);
            for (var i = 0; i < 24; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Click("layout-trigger");
            Click("preset-source-render");
            Complete(3);
            Click("guide-view");
            Click("present");
            Assert.True(vm.IsPresenting);
            Click("deck-exit");
            Complete(4);
            Click("guide-file");
            Click("file-export");
            Complete(5);
            Assert.False(vm.IsGuiding);
            Assert.False(vm.IsPresenting);
            Assert.Equal("草稿正文", vm.Markdown);
            Assert.True(vm.IsDirty);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void LiveGuide_ShowsLightTipAfterDwellAndDismissesOnStepExit()
    {
        var directory = Directory.CreateTempSubdirectory("vex-guidebar-tip-");
        try
        {
            var vm = CreateViewModel(directory.FullName);
            vm.NewDocument();
            vm.SetMarkdown("草稿正文");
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
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            Pump(platform, clock, 10);
            vm.StartGuide();
            Pump(platform, clock, 4);
            vm.BeginGuide();
            Pump(platform, clock, 8);
            Assert.Empty(root!.RootElement.CollectByClass("guide-light-tip"));
            vm.SetGuideGateReady(true);
            vm.NextGuideStep();
            Pump(platform, clock, 2);
            vm.NextGuideStep();
            Assert.Equal("live", vm.GuideMode);
            Assert.Equal(1, vm.GuideStep);
            Pump(platform, clock, 10);
            Assert.Empty(root.RootElement.CollectByClass("guide-light-tip"));
            Element? tip = null;
            for (var i = 0; i < 200; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                var found = root.RootElement.CollectByClass("guide-light-tip");
                if (found.Count > 0 && found[0].GetAttribute("data-placed") is "true")
                {
                    tip = found[0];
                    break;
                }
            }
            Assert.NotNull(tip);
            var tips = root.RootElement.CollectByClass("guide-light-tip");
            Assert.Single(tips);
            Assert.Equal("1", tip!.GetAttribute("data-tip"));
            vm.SetGuideGateReady(true);
            vm.NextGuideStep();
            Pump(platform, clock, 6);
            Assert.Empty(root.RootElement.CollectByClass("guide-light-tip"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

}
