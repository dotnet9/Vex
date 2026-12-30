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
public sealed class WindowCloseGuardTests
{
    static WindowCloseGuardTests() => TitleBar.WindowsChromeOverride = true;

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

    private static void SendClick(HeadlessWindow window, HeadlessPlatform platform, ManualUIClock clock, Element target,
        int frames = 8)
    {
        var bounds = target.GetBoundingClientRect();
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
        Pump(platform, clock, frames);
    }

    [Fact]
    public void ClosingDirtyRestoredDraftShowsGuardAndDraftRestoresNextSession()
    {
        var directory = Directory.CreateTempSubdirectory("vex-close-guard-");
        try
        {
            var path = Path.Combine(directory.FullName, "来源.md");
            File.WriteAllText(path, "磁盘内容");
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            drafts.SaveDraftAsync(path, "待恢复正文").GetAwaiter().GetResult();
            var vm = CreateViewModel(directory.FullName);
            vm.OpenPathAsync(path).GetAwaiter().GetResult();
            vm.RestoreDetectedDraft();
            Assert.Equal("待恢复正文", vm.Markdown);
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
                    typeof(UIHost).GetProperty("TopLevel", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)!
                        .SetValue(host, new Window(new WindowOptions { Size = new Size(1440, 900) }));
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            Pump(platform, clock, 10);
            var uiRoot = root!;

            var closeButtons = uiRoot.RootElement.CollectByClass("caption-btn")
                .Where(node => (node.GetAttribute("class") ?? string.Empty).Contains("close", StringComparison.Ordinal))
                .ToArray();
            Assert.True(closeButtons.Length > 0, "titlebar close button not found");
            SendClick(window, platform, clock, closeButtons[0]);

            Assert.True(uiRoot.RootElement.CollectByClass("guard-discard").Count > 0, "close guard not shown for dirty document");
            Assert.Equal("待恢复正文", drafts.TryReadDraft(path)?.Markdown);

            var discard = Assert.Single(uiRoot.RootElement.CollectByClass("guard-discard"));
            SendClick(window, platform, clock, discard);

            Assert.Empty(uiRoot.RootElement.CollectByClass("guard-discard"));
            Assert.Equal("待恢复正文", drafts.TryReadDraft(path)?.Markdown);

            var reopened = CreateViewModel(directory.FullName);
            reopened.RestoreDraftAsUnsaved(reopened.ListDrafts().Single(draft => draft.Markdown == "待恢复正文"));
            Assert.Equal("待恢复正文", reopened.Markdown);
            Assert.True(reopened.IsDirty);
            Assert.False(reopened.HasPath);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
