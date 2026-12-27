using System.Globalization;
using System.Reflection;
using System.Text.Json;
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

public sealed class DocumentProbeTests
{
    [Fact]
    public void DumpWorkbenchGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var anchorClass = Environment.GetEnvironmentVariable("VEX_PROBE_ANCHOR") ?? "instant-pane-root";
        var depthLimit = int.TryParse(Environment.GetEnvironmentVariable("VEX_PROBE_DEPTH"), out var parsedDepth) ? parsedDepth : 3;
        var styleClasses = Environment.GetEnvironmentVariable("VEX_PROBE_CLASSES")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var directory = Directory.CreateTempSubdirectory("vex-doc-probe-");
        SettingsIsolation.Begin();
        try
        {
            AwA.Arc.ArcTheme.Register();
            TitleBar.WindowsChromeOverride = true;
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            if (Environment.GetEnvironmentVariable("VEX_PROBE_DRAFTS") == "1")
                drafts.SaveDraftAsync(Path.Combine(directory.FullName, "昨日写作手记.md"), "# 昨日写作手记\n\n草稿正文。").GetAwaiter().GetResult();
            theme.SetPalette("indigo");
            theme.Set("light");
            var language = new I18nService();
            language.SetCulture("zh-CN");
            var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
            var vm = new WorkbenchViewModel(store, files, language, recent, drafts, theme,
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));
            foreach (var (name, filenames) in new (string, string[])[]
            {
                ("演示文档", [".NET 历史与版本关系", "Avalonia 跨平台之道", "C# 语言之美", "Mermaid 图表图鉴", "主题设计笔记", "图文与链接", "排版与写作", "数学与化学"]),
                ("写作项目", ["写作路线图", "发布与元数据", "素材清单", "访谈纪要"]),
            })
            {
                var folder = directory.CreateSubdirectory(name);
                foreach (var filename in filenames)
                    File.WriteAllText(Path.Combine(folder.FullName, filename + ".md"), string.Empty);
                vm.MountRoot(folder.FullName);
            }
            var filePath = Path.Combine(directory.FullName, "演示文档", "排版与写作.md");
            store.SaveAsync(filePath, sample).GetAwaiter().GetResult();
            vm.SetLayout(Environment.GetEnvironmentVariable("VEX_PROBE_LAYOUT") ?? "instant");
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
            using var session = lifetime.Attach(new Preview(vm, templates), []);
            Assert.NotNull(root);
            void Pump()
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            for (var i = 0; i < 12; i++) Pump();
            if (Environment.GetEnvironmentVariable("VEX_PROBE_DRAFTS") == "1")
            {
                var act = root.RootElement.ByClass("notice-act");
                var actRect = act.GetBoundingClientRect();
                var actPoint = new Point(actRect.X + actRect.Width / 2, actRect.Y + actRect.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, actPoint, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, actPoint, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                for (var i = 0; i < 10; i++) Pump();
            }
            var clickAria = Environment.GetEnvironmentVariable("VEX_PROBE_CLICK_ARIA");
            if (!string.IsNullOrWhiteSpace(clickAria))
            {
                var rect = root.RootElement.ByAriaLabel(clickAria).GetBoundingClientRect();
                var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                for (var i = 0; i < 10; i++) Pump();
            }
            var lines = new List<string>();
            void Describe(Element element, int depth)
            {
                var rect = element.GetBoundingClientRect();
                var css = element.ComputedStyle;
                var text = element.ElementChildren.Count == 0 ? element.TextContent : string.Empty;
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"{new string(' ', depth * 2)}{element.GetType().Name.Replace("Element", string.Empty)} [{string.Join(" ", element.Classes)}] x={rect.X:F2} y={rect.Y:F2} w={rect.Width:F2} h={rect.Height:F2} fs={css?.FontSize} lh={css?.LineHeight} fw={css?.FontWeight} mt={css?.MarginTop} mb={css?.MarginBottom} pt={css?.PaddingTop} pb={css?.PaddingBottom} pl={css?.PaddingLeft}{(text.Length > 0 ? " \"" + text[..Math.Min(text.Length, 24)] + "\"" : string.Empty)}"));
                if (depth >= depthLimit) return;
                foreach (var child in element.ElementChildren) Describe(child, depth + 1);
            }
            var anchors = root.RootElement.CollectByClass(anchorClass);
            lines.Add($"== anchor {anchorClass} count={anchors.Count}");
            foreach (var anchor in anchors.Take(1)) Describe(anchor, 0);
            if (Environment.GetEnvironmentVariable("VEX_PROBE_SCROLL") == "1")
            {
                for (var round = 0; round < 4; round++)
                {
                    for (var i = 0; i < 40; i++) Pump();
                    var scrolls = new List<Element>();
                    void CollectScroll(Element element)
                    {
                        if (element.ScrollController is { } controller)
                        {
                            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                            var opacity = typeof(ScrollController).GetField("_scrollbarOpacity", flags)?.GetValue(controller);
                            var activity = typeof(ScrollController).GetField("_lastActivity", flags)?.GetValue(controller);
                            scrolls.Add(element);
                            lines.Add($"== scroll round={round} [{string.Join(" ", element.Classes)}] opacity={opacity} lastActivity={activity} offsetY={controller.OffsetY}");
                        }
                        foreach (var child in element.ElementChildren) CollectScroll(child);
                    }
                    CollectScroll(root.RootElement);
                }
            }
            if (styleClasses.Length > 0)
            {
                var all = new List<Element>();
                void Collect(Element element)
                {
                    all.Add(element);
                    foreach (var child in element.ElementChildren) Collect(child);
                }
                Collect(root.RootElement);
                foreach (var element in all.Where(item => item.Classes.Any(styleClasses.Contains)).Take(12))
                {
                    var css = element.ComputedStyle;
                    lines.Add($"== style [{string.Join(" ", element.Classes)}]");
                    if (css is null) continue;
                    foreach (var property in css.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    {
                        object? value;
                        try { value = property.GetValue(css); }
                        catch (Exception exception) { value = "!" + exception.GetType().Name; }
                        if (value is null) continue;
                        var text = value.ToString() ?? string.Empty;
                        if (text.Length is 0 or > 160) continue;
                        lines.Add($"   {property.Name} = {text}");
                    }
                }
            }
            File.WriteAllLines(output, lines);
        }
        finally
        {
            SettingsIsolation.End();
            TestDirectory.Delete(directory);
        }
    }

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }
}
