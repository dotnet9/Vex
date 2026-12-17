using AwAUI;
using AwAUI.Headless;
using AwAUI.Imaging;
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
public sealed class WorkbenchParityTests
{
    private sealed class Preview(WorkbenchViewModel vm) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm };
        }
    }

    [Fact]
    public void SampleDocumentRendersAtPrototypeSize()
    {
        var output = Environment.GetEnvironmentVariable("VEX_PARITY_OUTPUT");
        var directory = Directory.CreateTempSubdirectory("vex-ui-");
        try
        {
            AwA.Arc.ArcTheme.Register();
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            theme.SetPalette("indigo");
            var vm = new WorkbenchViewModel(store, files, new I18nService(),
                new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
                new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts")),
                theme, new WorkspaceRootsService(files),
                new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
                new AttachmentService());

            void AddRoot(string name, string[] filenames)
            {
                var folder = directory.CreateSubdirectory(name);
                foreach (var filename in filenames)
                {
                    File.WriteAllText(Path.Combine(folder.FullName, filename + ".md"), string.Empty);
                }
                vm.MountRoot(folder.FullName);
            }

            AddRoot("演示文档", [".NET 历史与版本关系", "Avalonia 跨平台之道", "C# 语言之美", "Mermaid 图表图鉴", "主题设计笔记", "图文与链接", "排版与写作", "数学与化学"]);
            AddRoot("写作项目", ["写作路线图", "发布与元数据", "素材清单", "访谈纪要"]);
            store.SaveAsync(Path.Combine(directory.FullName, "演示文档", "排版与写作.md"), string.Empty).GetAwaiter().GetResult();
            vm.SetMarkdown(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md")));
            vm.SetStatus(vm.T(VexL.WorkbenchReady));
            vm.SetUpdateStatus(vm.T(VexL.UpdateAvailableFormat, "99.0.0"), "https://example.invalid/vex", "99.0.0");

            var platform = new HeadlessPlatform { DefaultScale = 1 };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
            using var renderer = new SoftwareRenderBackend();
            var clock = new ManualUIClock();
            var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
            var errors = new List<string>();
            UIRoot? root = null;
            var lifetime = new SingleViewApplicationLifetime(window, platform, renderer, new DefaultTextEngine(fonts))
            {
                HostConfiguring = host =>
                {
                    root = host.Root;
                    root.Clock = clock;
                    root.Diagnostic += d =>
                    {
                        if (d.Severity == DiagnosticSeverity.Error) errors.Add(d.ToString());
                    };
                    host.UseFluentTheme();
                    AwA.Arc.ArcTheme.Attach(host.Root);
                }
            };
            using var session = lifetime.Attach(new Preview(vm), []);
            void Capture(string name, int width = 1440)
            {
                for (var i = 0; i < 10; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
                Assert.Empty(errors);
                Assert.NotNull(window.Framebuffer);
                Assert.Equal(width, window.Framebuffer.Width);
                Assert.Equal(900, window.Framebuffer.Height);
                if (!string.IsNullOrWhiteSpace(output))
                {
                    Directory.CreateDirectory(output);
                    PngCodec.Save(window.Framebuffer, Path.Combine(output, name + ".png"));
                }
            }

            Capture("01-instant");
            Assert.NotNull(root);
            void Click(Element element)
            {
                var bounds = element.BoundingRect;
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }
            Assert.Equal(34, root.RootElement.ByClass("titlebar").BoundingRect.Height);
            Assert.Equal(36, root.RootElement.ByClass("ws-toolbar").BoundingRect.Height);
            Assert.Equal(36, root.RootElement.ByClass("edit-options").BoundingRect.Height);
            Assert.Equal(106, root.RootElement.ByClass("instant-pane-root").BoundingRect.Y);
            Assert.NotEmpty(root.RootElement.CollectByClass("instant-block"));
            Click(root.RootElement.ByClass("dismiss-update"));
            Capture("dismissed");
            Assert.Empty(root.RootElement.CollectByClass("update-toast"));
            Click(root.RootElement.ByClass("outline-toggle"));
            Capture("outline");
            var outline = root.RootElement.ByClass("outline-pane");
            Assert.Equal(312, outline.BoundingRect.Width);
            Assert.Equal(1440, outline.BoundingRect.Right);
            Assert.Equal(4, outline.CollectByClass("outline-row").Count);
            vm.FilterOutline("行程");
            Capture("outline-filter");
            Click(Assert.Single(outline.CollectByClass("outline-row")));
            Capture("outline-selected");
            Assert.Equal(vm.OutlineItems[2].SourceOffset, vm.SelectedChapterStart);
            vm.FilterOutline("");
            Click(outline.ByClass("panel-close"));
            Capture("outline-closed");
            Assert.Empty(root.RootElement.CollectByClass("outline-pane"));
            vm.SelectChapter(-1);
            Click(root.RootElement.ByClass("layout-trigger"));
            Capture("layouts");
            var choices = root.RootElement.CollectByClass("layout-choice");
            Assert.Equal(8, choices.Count);
            Click(choices.OrderBy(button => button.BoundingRect.Y).ElementAt(1));
            Capture("02-source");
            Assert.Equal("source", vm.Layout);
            vm.NavigateToOutline(vm.OutlineItems[2]);
            Capture("source-navigate");
            var selection = new EditorSelectionQuery();
            EventBus.Default.Query(selection);
            Assert.Equal(vm.OutlineItems[2].SourceOffset, selection.Result.StartOffset);
            vm.SelectChapter(-1);
            Click(root.RootElement.CollectByClass("switch-btn").OrderBy(button => button.BoundingRect.X).ElementAt(1));
            Capture("03-read");
            Assert.Equal("read", vm.Layout);
            var normalHeight = root.RootElement.CollectByClass("paragraph-text")[0].BoundingRect.Height;
            vm.SetReadingZoom(150);
            Capture("magnified");
            Assert.True(root.RootElement.CollectByClass("paragraph-text")[0].BoundingRect.Height > normalHeight);
            Click(root.RootElement.ByClass("reader-reset"));
            Capture("zoom-reset");
            Assert.Equal(100, vm.ReadingZoom);
            Click(root.RootElement.ByClass("show-table"));
            Capture("table-preview");
            Assert.NotEmpty(root.RootElement.CollectByClass("table-preview"));
            Click(root.RootElement.ByClass("close-table"));
            Capture("table-closed");
            Assert.Empty(root.RootElement.CollectByClass("table-preview"));
            vm.SetTypography("InkBlack");
            Capture("book");
            var bookHeight = root.RootElement.CollectByClass("paragraph-text")[0].BoundingRect.Height;
            vm.SetTypography("Simple");
            Capture("simple");
            Assert.True(bookHeight > root.RootElement.CollectByClass("paragraph-text")[0].BoundingRect.Height);
            vm.SetLayout("map");
            Capture("04-map");
            vm.SetLayout("source-render");
            Capture("05-source-render");
            vm.SetLayout("three");
            Capture("06-three");
            var source = root.RootElement.ByClass("editor-pane").BoundingRect;
            var preview = root.RootElement.ByClass("preview-pane").BoundingRect;
            var map = root.RootElement.ByClass("map-pane").BoundingRect;
            Assert.Equal(source.Y, preview.Y);
            Assert.True(source.Right <= preview.X + 1);
            Assert.True(map.Y >= preview.Bottom - 1);
            Assert.Equal(source.Width + preview.Width, map.Width, 1);
            vm.SetLayout("instant");
            Capture("instant-return");
            Click(root.RootElement.ByClass("type-trigger"));
            Capture("09-typography-gallery");
            var cards = root.RootElement.CollectByClass("type-card");
            Assert.Equal(13, cards.Count);
            Click(cards[5]);
            Capture("orange-heart");
            Assert.Equal("OrangeHeart", vm.TypographyKey);
            vm.SetTypography("Simple");
            Capture("reset-typography");
            Click(root.RootElement.ByClass("appearance-trigger"));
            Capture("07-appearance-menu");
            var swatches = root.RootElement.CollectByClass("swatch");
            Assert.Equal(9, swatches.Count);
            Click(root.RootElement.ByClass("new-palette"));
            Capture("palette-editor");
            Click(root.RootElement.ByClass("palette-name"));
            window.SendText("自定义");
            Capture("palette-entered");
            Click(root.RootElement.ByClass("palette-save"));
            Capture("palette-saved");
            Assert.Equal("自定义", theme.CurrentCustom?.Name);
            theme.RemoveCustom(theme.Palette);
            Capture("palette-removed");
            swatches = root.RootElement.CollectByClass("swatch");
            Click(swatches[4]);
            Capture("sky");
            Assert.Equal("sky", theme.Palette);
            Click(root.RootElement.CollectByClass("swatch")[1]);
            Click(root.RootElement.CollectByClass("appearance-option")[0]);
            Capture("compact-density");
            Assert.Equal("compact", theme.Density);
            Click(root.RootElement.CollectByClass("appearance-option")[1]);
            Click(root.RootElement.CollectByClass("appearance-option")[4]);
            Capture("dark-appearance");
            Assert.True(theme.IsDark);
            Click(root.RootElement.ByClass("menu-dismiss"));
            theme.Set("dark");
            Capture("dark");
            theme.Set("light");
            var original = vm.Markdown;
            Click(root.RootElement.CollectByClass("task-mark")[0]);
            Capture("checked");
            Assert.NotEqual(original, vm.Markdown);
            Click(root.RootElement.CollectByClass("task-mark")[0]);
            Capture("unchecked");
            Assert.Equal(original, vm.Markdown);
            vm.NewDocument();
            Capture("empty");
            Click(root.RootElement.ByClass("empty-editor"));
            window.SendText("# 直接保存");
            Capture("typing");
            Assert.Equal("# 直接保存", vm.Markdown);
            Assert.True(vm.IsDirty);
            var saved = Path.Combine(directory.FullName, "typing.md");
            vm.SaveAsAsync(saved).GetAwaiter().GetResult();
            Assert.Equal("# 直接保存", File.ReadAllText(saved));
            Capture("saved");
            Click(root.RootElement.ByClass("instant-heading"));
            Capture("editing");
            Click(root.RootElement.ByClass("instant-editor"));
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.SendText("# 修改标题");
            window.TypeKey(PhysicalKey.Enter, KeyModifiers.Control);
            Capture("accepted");
            Assert.Equal("# 修改标题", vm.Markdown);
            Assert.Empty(root.RootElement.CollectByClass("instant-editor"));
            Click(root.RootElement.ByClass("instant-heading"));
            Capture("editing-again");
            Click(root.RootElement.ByClass("instant-editor"));
            window.SendText("撤销本块");
            window.TypeKey(PhysicalKey.Escape);
            Capture("cancelled");
            Assert.Equal("# 修改标题", vm.Markdown);
            Click(root.RootElement.ByClass("instant-heading"));
            Capture("format-selection");
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.TypeKey(PhysicalKey.KeyB, KeyModifiers.Control);
            Capture("format-bold");
            Assert.Equal("**# 修改标题**", vm.Markdown);
            vm.SetLayout("source");
            Capture("edit-source");
            Click(root.RootElement.ByClass("source-editor"));
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.SendText("源码输入");
            Capture("edited-source");
            Assert.Equal("源码输入", vm.Markdown);
            window.TypeKey(PhysicalKey.KeyS, KeyModifiers.Control);
            Assert.True(SpinWait.SpinUntil(() => !vm.IsDirty, TimeSpan.FromSeconds(3)));
            Assert.Equal("源码输入", File.ReadAllText(saved));
            vm.SetLayout("instant");
            window.Resize(new Size(1180, 900), 1);
            Capture("compact", 1180);
            var before = root.RootElement.ByClass("main-column").BoundingRect.Width;
            Click(root.RootElement.ByClass("outline-toggle"));
            Capture("compact-outline", 1180);
            Assert.Equal(1180, root.RootElement.ByClass("outline-pane").BoundingRect.Right);
            Assert.Equal(before, root.RootElement.ByClass("main-column").BoundingRect.Width);
            Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
            Capture("file-menu", 1180);
            Assert.NotEmpty(root.RootElement.CollectByClass("tb-dropdown"));
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
