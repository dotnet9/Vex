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
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Workspace.Views.Workbench;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class WorkspaceSearchGroupingTests
{
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private sealed class NavigationProbe
    {
        public FindMatchNavigatedCommand? Last;
        [EventHandler]
        public void Handle(FindMatchNavigatedCommand command) => Last = command;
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

    private static void Click(UIRoot root, HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock,
        Element target, int frames = 8)
    {
        var bounds = target.GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(platform, clock, frames);
    }

    [Fact]
    public void SearchGroupsByRootAndJumpNavigatesToHit()
    {
        var directory = Directory.CreateTempSubdirectory("vex-search-grouping-");
        try
        {
            var rootA = directory.CreateSubdirectory("proj-a");
            var rootB = directory.CreateSubdirectory("proj-b");
            var fileA = Path.Combine(rootA.FullName, "甲.md");
            var fileB = Path.Combine(rootB.FullName, "乙.md");
            File.WriteAllText(fileA, "# 甲标题\nalpha 在第二行\n还有 alpha 第二次");
            File.WriteAllText(fileB, "乙内容 alpha 在首行\n");
            var vm = CreateViewModel(directory.FullName);
            vm.MountRoot(rootA.FullName);
            vm.MountRoot(rootB.FullName);
            vm.SearchWorkspaceAsync("alpha").GetAwaiter().GetResult();
            Assert.Equal(2, vm.WorkspaceSearchResults.Length);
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
            var uiRoot = root!;

            Click(uiRoot, window, platform, clock, uiRoot.RootElement.ByClass("scope-button"), 2);
            Click(uiRoot, window, platform, clock, uiRoot.RootElement.ByClass("filter-text"), 2);
            window.TypeText("alpha");
            Pump(platform, clock, 4);
            var hits = uiRoot.RootElement.CollectByClass("search-hit");
            for (var i = 0; i < 600 && hits.Count == 0; i++)
            {
                System.Threading.Thread.Sleep(10);
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                hits = uiRoot.RootElement.CollectByClass("search-hit");
            }

            Assert.Equal("alpha", vm.WorkspaceSearchQuery);
            for (var i = 0; i < 300; i++)
            {
                if (vm.WorkspaceSearchResults.Length == 2 && vm.WorkspaceSearchResults.All(r => r.FilePath is not null)) break;
                System.Threading.Thread.Sleep(10);
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Assert.True(hits.Count == 3,
                $"hits={hits.Count} results={vm.WorkspaceSearchResults.Length} rows={vm.WorkspaceSearchRows.Length}");
            Assert.Equal(2, vm.WorkspaceSearchResults.Length);
            Assert.Equal(3, vm.WorkspaceSearchResults.Sum(file => file.MatchCount));
            Assert.StartsWith(rootA.FullName, vm.WorkspaceSearchResults[0].FilePath);
            Assert.StartsWith(rootB.FullName, vm.WorkspaceSearchResults[1].FilePath);
            Assert.Null(vm.WorkspaceSearchRows[0].Hit);
            Assert.Null(vm.WorkspaceSearchRows[^2].Hit);
            var rootLabels = uiRoot.RootElement.CollectByClass("search-file-root").Select(node => node.TextContent).ToArray();
            Assert.Equal("proj-a", rootLabels[0]);
            Assert.Equal("proj-b", rootLabels[3]);

            var navigation = new NavigationProbe();
            EventBus.Default.Subscribe(navigation);
            try
            {
                Click(uiRoot, window, platform, clock, hits[0]);
                for (var i = 0; i < 300 && vm.FilePath != fileA; i++)
                {
                    System.Threading.Thread.Sleep(10);
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
                Assert.Equal(fileA, vm.FilePath);
                Assert.NotNull(navigation.Last);
                Assert.Equal(vm.Markdown.IndexOf("alpha", StringComparison.Ordinal), navigation.Last!.Start);
                Assert.Equal("alpha".Length, navigation.Last.Length);
            }
            finally
            {
                EventBus.Default.Unsubscribe(navigation);
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void SidebarSearchToolsMatchPrototype()
    {
        var directory = Directory.CreateTempSubdirectory("vex-search-tools-");
        try
        {
            var root = directory.CreateSubdirectory("proj-a");
            File.WriteAllText(Path.Combine(root.FullName, "甲.md"), "# 甲标题\n正文");
            var vm = CreateViewModel(directory.FullName);
            vm.MountRoot(root.FullName);
            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            UIRoot? ui = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    ui = host.Root;
                    ui.Clock = clock;
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            Pump(platform, clock, 10);
            var uiRoot = ui!;

            var search = uiRoot.RootElement.ByClass("sidebar-search");
            Assert.Equal(28, search.BoundingRect.Height);
            var clear = search.ElementChildren.Single(node => node.Classes.Contains("panel-close"));
            Assert.Equal((18.0, 18.0), (clear.BoundingRect.Width, clear.BoundingRect.Height));
            var clearIcon = clear.ElementChildren.Single(node => node.Classes.Contains("panel-icon"));
            Assert.Equal((13.0, 13.0), (clearIcon.BoundingRect.Width, clearIcon.BoundingRect.Height));
            var scope = uiRoot.RootElement.ByClass("scope-button");
            Assert.True(scope.BoundingRect.Width > 0 && scope.BoundingRect.Height > 0);
            Click(uiRoot, window, platform, clock, scope, 2);
            Assert.True(scope.GetAttribute("aria-pressed") == "true");
            var filterInputAfterScope = (InputElement)uiRoot.RootElement.ByClass("filter-text").ElementChildren[0];
            Assert.Contains("搜索正文与文件名", filterInputAfterScope.GetAttribute("placeholder"));
            Click(uiRoot, window, platform, clock, scope, 2);
            Assert.True(scope.GetAttribute("aria-pressed") == "false");

            Click(uiRoot, window, platform, clock, uiRoot.RootElement.ByClass("filter-text"), 2);
            window.TypeText("甲");
            Pump(platform, clock, 4);
            var filterInput = (InputElement)uiRoot.RootElement.ByClass("filter-text").ElementChildren[0];
            Assert.Equal("甲", filterInput.Value);
            Click(uiRoot, window, platform, clock, clear, 2);
            Assert.Equal(string.Empty, filterInput.Value);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
