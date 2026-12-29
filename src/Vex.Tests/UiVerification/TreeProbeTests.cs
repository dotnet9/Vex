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

public sealed class TreeProbeTests
{
    [Fact]
    public void DumpTreeViewGeometry()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output)) return;
        var directory = Directory.CreateTempSubdirectory("vex-tree-probe-");
        SettingsIsolation.Begin();
        try
        {
            if (Environment.GetEnvironmentVariable("VEX_PROBE_LIST") == "1")
                Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { FileListKey = "list" });
            AwA.Arc.ArcTheme.Register();
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            var language = new I18nService();
            var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
            var vm = new WorkbenchViewModel(store, files, language, recent, drafts, theme,
                new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());
            var folder = directory.CreateSubdirectory("演示文档");
            foreach (var name in new[] { "Avalonia 跨平台之道", "图文与链接", "一个足够长的文件名用来验证列表模式不会撑宽侧栏栏位" })
                File.WriteAllText(Path.Combine(folder.FullName, name + ".md"), "# x\n");
            vm.MountRoot(folder.FullName);
            var second = directory.CreateSubdirectory("写作项目");
            foreach (var name in new[] { "写作路线图", "发布与元数据" })
                File.WriteAllText(Path.Combine(second.FullName, name + ".md"), "# x\n");
            vm.MountRoot(second.FullName);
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
            for (var i = 0; i < 12; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            var entries = new List<object>();
            void Walk(Element element, int depth)
            {
                if (depth > 13) return;
                var rect = element.GetBoundingClientRect();
                var css = element.ComputedStyle;
                entries.Add(new
                {
                    depth,
                    type = element.GetType().Name,
                    classes = string.Join(" ", element.Classes),
                    part = element.GetAttribute("part"),
                    text = element.ElementChildren.Count == 0 ? element.TextContent : null,
                    x = Math.Round(rect.X, 2), y = Math.Round(rect.Y, 2),
                    w = Math.Round(rect.Width, 2), h = Math.Round(rect.Height, 2),
                    font = css?.FontSize, line = css?.LineHeight.ToString(),
                    pad = css is null ? null : $"{css.PaddingTop} {css.PaddingRight} {css.PaddingBottom} {css.PaddingLeft}",
                    margin = css is null ? null : $"{css.MarginTop} {css.MarginRight} {css.MarginBottom} {css.MarginLeft}",
                    gap = css?.RowGap.ToString(), color = css?.Color.ToString(), weight = css?.FontWeight.ToString()
                });
                foreach (var child in element.ElementChildren) Walk(child, depth + 1);
            }
            Walk(root.RootElement.ByClass("left-column"), 0);
            Walk(root.RootElement.ByClass("tree-pane"), 0);
            File.WriteAllText(output, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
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
