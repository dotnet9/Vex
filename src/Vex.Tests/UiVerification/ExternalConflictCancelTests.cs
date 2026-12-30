using System;
using System.IO;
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
public sealed class ExternalConflictCancelTests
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

    private static void Click(UIRoot root, HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock,
        string className, int frames = 8)
    {
        var targets = root.RootElement.CollectByClass(className);
        Assert.True(targets.Count > 0, $"missing={className}");
        var bounds = targets[0].GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(platform, clock, frames);
    }

    [Fact]
    public void CancelConflictKeepsMemoryEditsAndOriginalFile()
    {
        var directory = Directory.CreateTempSubdirectory("vex-conflict-cancel-");
        try
        {
            var rootDirectory = directory.CreateSubdirectory("根");
            var path = Path.Combine(rootDirectory.FullName, "冲突.md");
            File.WriteAllText(path, "original");
            var vm = CreateViewModel(directory.FullName);
            vm.MountRoot(rootDirectory.FullName);
            vm.NewDocument();
            vm.OpenPathAsync(path).GetAwaiter().GetResult();
            vm.SetMarkdown("local edit");
            File.WriteAllText(path, "external");
            Assert.True(vm.HasExternalChanges);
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

            EventBus.Default.Publish(new WorkspaceFilesChangedCommand(rootDirectory.FullName));
            Pump(platform, clock, 12);

            Assert.Single(uiRoot.RootElement.CollectByClass("review-dialog"));
            Click(uiRoot, window, platform, clock, "conflict-cancel");

            Assert.Empty(uiRoot.RootElement.CollectByClass("review-dialog"));
            Assert.Single(uiRoot.RootElement.CollectByClass("notice-row"));
            Assert.Equal("local edit", vm.Markdown);
            Assert.Equal("original", vm.Store.SavedBaseline);
            Assert.Equal("external", File.ReadAllText(path));
            Assert.True(vm.IsDirty);
            Assert.True(vm.HasExternalChanges);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
