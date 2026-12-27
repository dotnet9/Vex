using System;
using System.IO;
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
public sealed class PaletteAuditTests
{
    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    [Fact]
    public void PaletteEditor_ReportsContrastIssuesAndPersistsNote()
    {
        var directory = Directory.CreateTempSubdirectory("vex-palette-audit-");
        try
        {
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            var vm = new WorkbenchViewModel(
                store,
                files,
                new I18nService(),
                new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
                new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
                theme,
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            vm.NewDocument();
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
            void Pump()
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            void Click(string className, int frames = 6)
            {
                var targets = root!.RootElement.CollectByClass(className);
                Assert.True(targets.Count > 0, "missing " + className);
                var bounds = targets[0].GetBoundingClientRect();
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                for (var frame = 0; frame < frames; frame++) Pump();
            }
            Element WaitFor(string className)
            {
                Assert.True(SpinWait.SpinUntil(() =>
                {
                    Pump();
                    return root!.RootElement.CollectByClass(className).Count > 0;
                }, TimeSpan.FromSeconds(7)), "missing " + className);
                return root!.RootElement.ByClass(className);
            }
            string ReportText()
            {
                Pump();
                return root!.RootElement.ByClass("palette-report").TextContent;
            }
            for (var frame = 0; frame < 12; frame++) Pump();
            Click("appearance-trigger");
            Click("new-palette");
            var passText = vm.T(Lang.AppearanceMenu.WBPaletteAuditPass);
            Assert.Equal(passText, ReportText());
            var ink = HeadlessMapTests.FindNestedInput(WaitFor("palette-ink-light"));
            Assert.NotNull(ink);
            Assert.True(ink!.Focus());
            Pump();
            for (var index = 0; index < 7; index++) window.TypeKey(PhysicalKey.Backspace);
            window.TypeText("#B9BAC6");
            for (var frame = 0; frame < 4; frame++) Pump();
            Assert.StartsWith("⚠", ReportText());
            Assert.Contains(vm.T(Lang.AppearanceMenu.WBPaletteIssueInkPaper, "1.58").Split(' ')[0], ReportText());
            var note = HeadlessMapTests.FindNestedInput(WaitFor("palette-note"));
            Assert.NotNull(note);
            Assert.True(note!.Focus());
            Pump();
            window.TypeText("深夜写作配色");
            Pump();
            var name = HeadlessMapTests.FindNestedInput(WaitFor("palette-name"));
            Assert.NotNull(name);
            Assert.True(name!.Focus());
            Pump();
            window.TypeText("夜间模式");
            Pump();
            Click("palette-save");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                Pump();
                return theme.CurrentCustom is not null;
            }, TimeSpan.FromSeconds(5)), "custom palette missing after save");
            Assert.Equal("夜间模式", theme.CurrentCustom!.Name);
            Assert.Equal("深夜写作配色", theme.CurrentCustom.Note);
            Assert.Empty(root!.RootElement.CollectByClass("palette-report"));
        }
        finally
        {
            TestDirectory.Delete(directory);
        }
    }
}
