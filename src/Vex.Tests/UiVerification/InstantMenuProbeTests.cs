using System;
using System.Collections.Generic;
using System.Globalization;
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
public sealed class InstantMenuProbeTests : IDisposable
{
    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public InstantMenuProbeTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-instant-menu-probe-");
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

    [Fact]
    public void DumpBlockMenuGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var depthLimit = int.TryParse(Environment.GetEnvironmentVariable("VEX_PROBE_DEPTH"), out var parsedDepth) ? parsedDepth : 3;
        SettingsIsolation.Begin();
        try
        {
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            theme.SetPalette("indigo");
            theme.Set(Environment.GetEnvironmentVariable("VEX_PROBE_THEME") ?? "light");
            var language = new I18nService();
            language.SetCulture("zh-CN");
            var vm = new WorkbenchViewModel(store, files, language,
                new RecentFilesService(Path.Combine(_directory.FullName, "recent.json")),
                new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts")),
                theme, new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));
            var filePath = Path.Combine(_directory.FullName, "排版与写作.md");
            store.SaveAsync(filePath, sample).GetAwaiter().GetResult();
            vm.SetMarkdown(sample);
            vm.SetStatus(vm.T(Lang.WorkbenchViewModel.WorkbenchReady));
            vm.SetLayout("instant");
            vm.SetTypography("Simple");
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
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
            _session = lifetime.Attach(new Preview(vm, templates), []);
            Assert.NotNull(root);
            void Pump()
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            for (var i = 0; i < 12; i++) Pump();
            var paragraph = root.RootElement.CollectByClass("paragraph-text").FirstOrDefault()
                ?? (Element)root.RootElement.CollectByClass("instant-block").First();
            Assert.True(paragraph is not null, "paragraph missing");
            var rect = paragraph.GetBoundingClientRect();
            var point = new Point(rect.X + rect.Width / 2 - 1, rect.Y + rect.Height / 2);
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.Right, KeyModifiers.None, TimeSpan.Zero));
            window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            for (var i = 0; i < 12; i++) Pump();
            Assert.True(root.RootElement.CollectByClass("block-context-menu").Count > 0, "block menu missing");
            var lines = new List<string>();
            void Describe(Element element, int depth)
            {
                var box = element.GetBoundingClientRect();
                var css = element.ComputedStyle;
                var text = element.ElementChildren.Count == 0 ? element.TextContent : string.Empty;
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"{new string(' ', depth * 2)}{element.GetType().Name.Replace("Element", string.Empty)} [{string.Join(" ", element.Classes)}] x={box.X:F2} y={box.Y:F2} w={box.Width:F2} h={box.Height:F2} fs={css?.FontSize} lh={css?.LineHeight} fw={css?.FontWeight} mt={css?.MarginTop} mb={css?.MarginBottom} pt={css?.PaddingTop} pb={css?.PaddingBottom} pl={css?.PaddingLeft}{(text.Length > 0 ? " \"" + text[..Math.Min(text.Length, 24)] + "\"" : string.Empty)}"));
                if (depth >= depthLimit) return;
                foreach (var child in element.ElementChildren) Describe(child, depth + 1);
            }
            foreach (var anchor in root.RootElement.CollectByClass("block-context-menu").Take(1)) Describe(anchor, 0);
            File.WriteAllLines(output, lines);
        }
        finally
        {
            SettingsIsolation.End();
        }
    }
}
