using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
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
public sealed class TitleBarMenuProbeTests
{
    [Fact]
    public void DumpMenuSceneGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var scene = int.Parse(Environment.GetEnvironmentVariable("VEX_PROBE_SCENE") ?? "14", CultureInfo.InvariantCulture);
        var themeName = Environment.GetEnvironmentVariable("VEX_PROBE_THEME") ?? "light";
        var directory = Directory.CreateTempSubdirectory("vex-tbprobe-");
        SettingsIsolation.Begin();
        try
        {
            AwA.Arc.ArcTheme.Register();
            TitleBar.WindowsChromeOverride = true;
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            theme.SetPalette("indigo");
            theme.Set(themeName);
            var language = new I18nService();
            language.SetCulture("zh-CN");
            var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
            var vm = new WorkbenchViewModel(store, files, language, recent, drafts, theme,
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            void AddRoot(string name, string[] filenames)
            {
                var folder = directory.CreateSubdirectory(name);
                foreach (var filename in filenames) File.WriteAllText(Path.Combine(folder.FullName, filename + ".md"), string.Empty);
                vm.MountRoot(folder.FullName);
            }
            AddRoot("samples", [".NET 历史与版本关系", "Avalonia 跨平台之道", "C# 语言之美", "Mermaid 图表图鉴", "主题设计笔记", "图文与链接", "排版与写作", "数学与化学"]);
            AddRoot("写作项目", ["写作路线图", "发布与元数据", "素材清单", "访谈纪要"]);
            var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));
            var filePath = Path.Combine(directory.FullName, "samples", "排版与写作.md");
            store.SaveAsync(filePath, sample).GetAwaiter().GetResult();
            if (scene == 16)
            {
                recent.Record(Path.Combine(directory.FullName, "samples", "数学与化学.md"));
                recent.Record(Path.Combine(directory.FullName, "samples", "图文与链接.md"));
                recent.Record(filePath);
            }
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
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Probe(vm, templates), []);
            Assert.NotNull(root);
            void Pump()
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            for (var i = 0; i < 12; i++) Pump();
            Element WaitFor(string name)
            {
                Assert.True(SpinWait.SpinUntil(() =>
                {
                    Pump();
                    return root!.RootElement.CollectByClass(name).Count > 0;
                }, TimeSpan.FromSeconds(7)), "missing " + name);
                return root!.RootElement.ByClass(name);
            }
            void Click(Element element)
            {
                var rect = element.GetBoundingClientRect();
                var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Pump();
            }
            if (scene is >= 14 and <= 18)
            {
                Click(root.RootElement.CollectByClass("tb-menuitem")[scene == 15 ? 1 : 0]);
                if (scene >= 16) Click(WaitFor(scene switch { 16 => "file-recent", 17 => "file-export", _ => "file-reopen-encoding" }));
            }
            else if (scene == 39)
            {
                Click(WaitFor("tb-document"));
            }
            WaitFor(scene switch
            {
                14 => "file-flyout", 15 => "view-flyout", 16 => "recent-list", 17 => "export-list",
                18 => "encoding-list", _ => "save-details"
            });
            for (var frame = 0; frame < 10; frame++) Pump();
            var lines = new List<string>();
            void Describe(Element element, int depth)
            {
                var rect = element.GetBoundingClientRect();
                var css = element.ComputedStyle;
                var text = element.ElementChildren.Count == 0 ? element.TextContent : string.Empty;
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"{new string(' ', depth * 2)}{element.GetType().Name.Replace("Element", string.Empty)} [{string.Join(" ", element.Classes)}] x={rect.X:F2} y={rect.Y:F2} w={rect.Width:F2} h={rect.Height:F2} fs={css?.FontSize} lh={css?.LineHeight} fw={css?.FontWeight} mt={css?.MarginTop} mb={css?.MarginBottom} pt={css?.PaddingTop} pl={css?.PaddingLeft} pr={css?.PaddingRight} pb={css?.PaddingBottom}{(text.Length > 0 ? " \"" + text[..Math.Min(text.Length, 22)] + "\"" : string.Empty)}"));
                if (depth >= 6) return;
                foreach (var child in element.ElementChildren) Describe(child, depth + 1);
            }
            var titlebar = root.RootElement.ByClass("titlebar");
            Describe(titlebar, 0);
            foreach (var name in new[] { "file-flyout", "view-flyout", "recent-list", "export-list", "encoding-list", "save-details" })
            {
                var matches = root.RootElement.CollectByClass(name);
                if (matches.Count > 0)
                {
                    lines.Add($"== {name} count={matches.Count}");
                    foreach (var flyout in matches.Take(1)) Describe(flyout, 0);
                }
            }
            File.WriteAllLines(output, lines);
        }
        finally
        {
            SettingsIsolation.End();
            directory.Delete(true);
        }
    }

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }
}
