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
using Vex.Core.Mcp;
using Vex.Modules.Mcp.Services;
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
    public WorkbenchParityTests()
    {
        SettingsIsolation.Begin();
    }

    private sealed class Preview(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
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
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            theme.SetPalette("indigo");
            var vm = new WorkbenchViewModel(store, files, new I18nService(),
                new RecentFilesService(Path.Combine(directory.FullName, "recent.json")),
                drafts,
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
            var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(directory.FullName, "templates"));
            using var session = lifetime.Attach(new Preview(vm, templates), []);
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
            var headingHomeY = root.RootElement.CollectByClass("instant-heading")[0].GetBoundingClientRect().Y;
            void WheelAt(Point point, float deltaY)
            {
                window.SendPointer(RawPointerEvent.CreateWheel(point, 0, deltaY, WheelDeltaMode.Line, false,
                    AwAUI.Platform.ScrollPhase.None, AwAUI.Platform.ScrollPhase.None, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }

            void ScrollHome()
            {
                var pane = root.RootElement.ByClass("instant-pane-root").BoundingRect;
                var point = new Point(pane.X + pane.Width / 2, pane.Y + pane.Height / 2);
                for (var attempt = 0; attempt < 8; attempt++)
                {
                    WheelAt(point, 240);
                    for (var frame = 0; frame < 4; frame++) clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
                Assert.Equal(headingHomeY, root.RootElement.CollectByClass("instant-heading")[0].GetBoundingClientRect().Y);
            }

            void CancelCloseGuard()
            {
                var trigger = root.RootElement.ByClass("type-trigger");
                if (root.RootElement.CollectByClass("type-gallery").Count > 0) Click(trigger);
                for (var frame = 0; frame < 4; frame++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }

            void ScrollElementIntoView(Element element)
            {
                const float windowBottom = 900f;
                for (var attempt = 0; attempt < 24; attempt++)
                {
                    var bounds = element.GetBoundingClientRect();
                    if (bounds.Y >= 0 && bounds.Bottom <= windowBottom) return;
                    var wheelPoint = new Point(bounds.X + bounds.Width / 2, Math.Min(Math.Max(bounds.Y, 40f), windowBottom - 40f));
                    window.SendPointer(RawPointerEvent.CreateWheel(wheelPoint, 0, 60, WheelDeltaMode.Line, false,
                        AwAUI.Platform.ScrollPhase.None, AwAUI.Platform.ScrollPhase.None, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                    for (var frame = 0; frame < 4; frame++) clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }

            void Click(Element element)
            {
                var bounds = element.GetBoundingClientRect();
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }
            void Drag(Point start, Point end)
            {
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, start, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Move, PointerType.Mouse, 1, end, PointerButtons.None, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, end, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }
            Assert.Equal(34, root.RootElement.ByClass("titlebar").BoundingRect.Height);
            Assert.Equal(36, root.RootElement.ByClass("ws-toolbar").BoundingRect.Height);
            Click(root.RootElement.ByClass("scope-button"));
            Capture("search-fulltext");
            Click(root.RootElement.ByClass("filter-text"));
            window.SendText("成都");
            Capture("search-wait");
            Assert.True(SpinWait.SpinUntil(() => !vm.IsSearching, TimeSpan.FromSeconds(5)));
            Capture("search-hits");
            Assert.NotEmpty(root.RootElement.CollectByClass("search-hit"));
            Assert.NotEmpty(root.RootElement.CollectByClass("hit-match"));
            var headingTop = root.RootElement.CollectByClass("instant-heading")[0].GetBoundingClientRect().Y;
            Click(root.RootElement.CollectByClass("search-hit")[0]);
            Capture("search-selected");
            Assert.Equal(headingTop, root.RootElement.CollectByClass("instant-heading")[0].GetBoundingClientRect().Y);
            Click(root.RootElement.ByClass("filter-text"));
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.TypeKey(PhysicalKey.Backspace);
            Capture("search-clear");
            Click(root.RootElement.ByClass("scope-button"));
            Capture("search-reset");
            Assert.Equal(36, root.RootElement.ByClass("edit-options").BoundingRect.Height);
            Assert.Equal(106, root.RootElement.ByClass("instant-pane-root").BoundingRect.Y);
            Assert.NotEmpty(root.RootElement.CollectByClass("instant-block"));
            Assert.Equal(12, root.RootElement.CollectByClass("file-row").Count);
            var beforeFind = vm.Markdown;
            var beforeExportPath = vm.FilePath!;
            var beforeUndo = vm.CanUndo;
            var previousStatus = vm.StatusText;
            platform.HeadlessStorageProvider.EnqueueSaveFile(null);
            vm.RunCommand("file.export-pdf");
            Assert.Equal(previousStatus, vm.StatusText);
            platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(beforeExportPath));
            vm.RunCommand("file.export-png");
            Assert.Equal(vm.T(VexL.ErrorMessageCannotExportFormat, Path.GetFileName(beforeExportPath)), vm.StatusText);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("detail-box").Count > 0;
            }, TimeSpan.FromSeconds(5)));
            var errorButtons = root.RootElement.CollectByClass("dlg-btn");
            Click(errorButtons[errorButtons.Count - 1]);
            Capture("export-error-dismissed");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("detail-box").Count == 0;
            }, TimeSpan.FromSeconds(5)));
            foreach (var extension in new[] { "pdf", "png", "docx" })
            {
                var target = Path.Combine(directory.FullName, $"导出.{extension}");
                platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(target));
                Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                Capture("file-menu-" + extension);
                Click(root.RootElement.ByClass("file-export"));
                Capture("export-menu-" + extension);
                ScrollElementIntoView(root.RootElement.ByClass("export-" + extension));
                Click(root.RootElement.ByClass("export-" + extension));
                var success = vm.T(VexL.WorkbenchExportedFormat, Path.GetFileName(target));
                Assert.True(SpinWait.SpinUntil(() =>
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                    return vm.StatusText == success;
                }, TimeSpan.FromSeconds(10)), vm.StatusText);
                Assert.True(new FileInfo(target).Length > 1000);
                Assert.Equal(beforeExportPath, vm.FilePath);
                Assert.Equal(beforeFind, vm.Markdown);
                Assert.True(vm.IsDirty);
                Assert.Equal(beforeUndo, vm.CanUndo);
            }
            var registry = new McpToolRegistry();
            new WorkbenchTools(vm).RegisterAll(registry);
            var exportTool = registry.Find("vex_ui_export_current_document");
            Assert.NotNull(exportTool);
            var authorized = Path.GetDirectoryName(beforeExportPath)!;
            var other = Path.Combine(authorized, "neighbor.md");
            Assert.True(vm.AllowsMcpDocument(beforeExportPath));
            Assert.False(vm.AllowsMcpDocument(other));
            vm.SetMcpAccess("CurrentFolder");
            Assert.True(vm.AllowsMcpDocument(other));
            Assert.False(vm.AllowsMcpDocument(Path.Combine(authorized, "..", "outside.md")));
            vm.SetMcpAccess("CustomFolder", directory.FullName);
            Assert.True(vm.AllowsMcpDocument(other));
            vm.SetMcpAccess("CurrentDocument");
            Assert.Contains("exported", exportTool.Invoke("{\"format\":\"PDF\"}"));
            Assert.True(File.ReadAllBytes(Path.ChangeExtension(beforeExportPath, ".pdf")).AsSpan().StartsWith("%PDF-"u8));
            Assert.Empty(File.ReadAllText(beforeExportPath));
            vm.SetStatus(previousStatus);
            window.TypeKey(PhysicalKey.KeyF, KeyModifiers.Control);
            Capture("12-find");
            Assert.True(vm.FindBarVisible);
            Assert.Equal(106, root.RootElement.ByClass("instant-pane-root").BoundingRect.Y);
            foreach (var (button, tip) in new[] { ("find-case", "区分大小写"), ("find-word", "查找整个单词"), ("find-regex", "正则表达式") })
            {
                var option = root.RootElement.ByClass(button);
                var bounds = option.BoundingRect;
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Move, PointerType.Mouse, 1, point, PointerButtons.None, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Capture(button + "-hover");
                clock.Advance(TimeSpan.FromMilliseconds(650));
                Capture(button + "-tooltip");
                Assert.Contains(tip, root.Overlay.Element.TextContent);
                Click(option);
                Capture(button + "-on");
                Assert.Equal("true", option.GetAttribute("aria-pressed"));
                Click(option);
                Capture(button + "-off");
                Assert.Equal("false", option.GetAttribute("aria-pressed"));
            }
            Click(root.RootElement.ByClass("find-mode"));
            Capture("13-replace");
            Assert.True(vm.ReplaceVisible);
            Assert.Equal(106, root.RootElement.ByClass("instant-pane-root").BoundingRect.Y);
            window.SendText("成都");
            Capture("find-query");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return vm.FindMatches.Count == 2;
            }, TimeSpan.FromSeconds(5)), "find matches should refresh after debounce");
            window.TypeKey(PhysicalKey.Enter);
            Capture("find-next");
            Assert.Equal(1, vm.FindCurrent);
            window.TypeKey(PhysicalKey.F3, KeyModifiers.Shift);
            Capture("find-previous");
            Assert.Equal(0, vm.FindCurrent);
            Click(root.RootElement.ByClass("replace-input"));
            window.SendText("苏州");
            Click(root.RootElement.ByClass("replace-one"));
            Capture("replaced-one");
            Assert.Contains("苏州", vm.Markdown);
            Assert.Single(vm.FindMatches);
            Click(root.RootElement.ByClass("replace-all"));
            Capture("replaced-all");
            Assert.Equal(beforeFind.Replace("成都", "苏州"), vm.Markdown);
            Click(root.RootElement.ByClass("find-close"));
            Capture("find-close");
            Assert.False(vm.FindBarVisible);
            vm.Undo();
            vm.Undo();
            Assert.Equal(beforeFind, vm.Markdown);
            window.TypeKey(PhysicalKey.KeyH, KeyModifiers.Control);
            Capture("find-reopen");
            Assert.True(vm.ReplaceVisible);
            Assert.Equal("成都", vm.FindQuery);
            Click(root.RootElement.CollectByClass("instant-heading")[0]);
            Capture("find-outside");
            Assert.False(vm.FindBarVisible);
            window.TypeKey(PhysicalKey.Escape);
            Capture("find-finished");
            Assert.Empty(root.RootElement.CollectByClass("update-toast"));
            var beforeTemplates = vm.Markdown;
            void OpenTemplates(string capture)
            {
                Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                Capture("menu-templates");
                ScrollElementIntoView(root.RootElement.ByClass("open-templates"));
                Click(root.RootElement.ByClass("open-templates"));
                Capture(capture);
            }
            ScrollHome();
            OpenTemplates("11-templates");
            Assert.Equal(1080, root.RootElement.ByClass("template-window").BoundingRect.Width);
            Assert.Equal(16, templates.Load().Length);
            Assert.Equal(12, templates.Load().Count(entry => !string.IsNullOrWhiteSpace(entry.Outline)));
            Assert.NotEmpty(root.RootElement.CollectByClass("template-item"));
            Click(root.RootElement.ByClass("template-variant"));
            Capture("template-detailed");
            Assert.True(ContainsText(root.RootElement.ByClass("template-variant"), vm.T(VexL.Outline)));
            Click(root.RootElement.ByClass("template-variant"));
            Capture("template-outline");
            Click(root.RootElement.ByClass("template-search"));
            window.SendText("巡检");
            Capture("filtered-templates");
            Assert.Single(root.RootElement.CollectByClass("template-item"));
            Click(root.RootElement.ByClass("template-apply"));
            Capture("template-applied");
            Assert.Contains("巡检", vm.Markdown);
            vm.Undo();
            Capture("template-undone");
            Assert.Equal(beforeTemplates, vm.Markdown);
            OpenTemplates("templates-reopened");
            Click(root.RootElement.ByClass("template-new"));
            Capture("new-template-guard");
            Click(root.RootElement.ByClass("guard-cancel"));
            Capture("new-template-cancel");
            Assert.Equal(beforeTemplates, vm.Markdown);
            OpenTemplates("templates-custom");
            Click(root.RootElement.ByClass("template-save"));
            Capture("save-template");
            Click(root.RootElement.ByClass("template-keywords"));
            window.SendText("旅行，成都");
            Click(root.RootElement.ByClass("template-confirm"));
            Capture("saved-template");
            var custom = Assert.Single(templates.Load().Where(item => !item.BuiltIn));
            Assert.Equal(beforeTemplates, custom.Body);
            Assert.Equal(["旅行", "成都"], custom.Tags);
            Click(root.RootElement.ByClass("template-save"));
            Capture("template-save-again");
            Click(root.RootElement.ByClass("template-confirm"));
            Capture("template-overwrite-warning");
            Assert.NotNull(root.RootElement.ByClass("template-message"));
            Assert.Equal(["旅行", "成都"], Assert.Single(templates.Load().Where(item => !item.BuiltIn)).Tags);
            Click(root.RootElement.ByClass("template-keywords"));
            window.SendText("城市");
            Click(root.RootElement.ByClass("template-confirm"));
            Capture("template-overwrite-reconfirm");
            Assert.NotNull(root.RootElement.ByClass("template-message"));
            Click(root.RootElement.ByClass("template-confirm"));
            Capture("template-overwritten");
            Assert.Equal(["城市"], Assert.Single(templates.Load().Where(item => !item.BuiltIn)).Tags);
            Click(root.RootElement.ByClass("template-edit"));
            Capture("edit-template");
            Click(root.RootElement.ByClass("template-name"));
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.SendText("旅行日记");
            Click(root.RootElement.ByClass("template-confirm"));
            Capture("renamed-template");
            Assert.Equal("旅行日记", Assert.Single(templates.Load().Where(item => !item.BuiltIn)).Name);
            Click(root.RootElement.ByClass("template-delete"));
            Capture("confirm-template-delete");
            Click(root.RootElement.ByClass("template-confirm"));
            Capture("deleted-template");
            Assert.All(templates.Load(), item => Assert.True(item.BuiltIn));
            Click(root.RootElement.ByClass("template-close"));
            Capture("templates-done");
            var originalText = vm.Markdown;
            void OpenLanguages()
            {
                Click(root.RootElement.ByClass("language-trigger"));
                Capture("languages-" + vm.I18n.Culture);
                Assert.Equal(4, root.RootElement.CollectByClass("language-option").Count);
                Assert.Equal(4, root.RootElement.CollectByClass("lang-chip").Count);
            }
            OpenLanguages();
            window.TypeKey(PhysicalKey.Escape);
            Capture("language-dismiss");
            Assert.Empty(root.RootElement.CollectByClass("language-list"));
            foreach (var index in new[] { 1, 2, 3, 0 })
            {
                OpenLanguages();
                if (index == 3)
                {
                    window.TypeKey(PhysicalKey.ArrowDown);
                    window.TypeKey(PhysicalKey.Enter);
                }
                else Click(root.RootElement.CollectByClass("language-option")[index]);
                Capture("language-selected-" + index);
                Assert.Equal(vm.I18n.Cultures[index], vm.I18n.Culture);
                Assert.Empty(root.RootElement.CollectByClass("language-list"));
                Assert.True(ContainsText(root.RootElement.ByClass("tb-menu"), vm.T(VexL.MenuFile)));
                Assert.Equal(originalText, vm.Markdown);
                Assert.True(vm.IsDirty);
                vm.OpenPalette();
                Assert.Equal(vm.T(VexL.WorkbenchSave), vm.FilteredCommands.Single(c => c.Key == "file.save").Title);
            }
            Click(root.RootElement.ByClass("toolbar-pin"));
            Capture("toolbar-unpinned");
            Assert.False(vm.Writing.ToolbarPinned);
            Assert.Equal(70, root.RootElement.ByClass("instant-pane-root").BoundingRect.Y);
            void MovePointer(float x, float y) => window.SendPointer(new RawPointerEvent(RawPointerEventType.Move,
                PointerType.Mouse, 1, new Point(x, y), PointerButtons.None, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            Click(root.RootElement.ByClass("instant-blocks"));
            MovePointer(800, 600);
            Capture("toolbar-hidden");
            Assert.Equal(5, root.RootElement.ByClass("edit-options").BoundingRect.Height);
            MovePointer(800, 72);
            Capture("toolbar-revealed");
            Assert.Equal(36, root.RootElement.ByClass("edit-options").BoundingRect.Height);
            Click(root.RootElement.ByClass("toolbar-pin"));
            Capture("toolbar-pinned");
            Assert.True(vm.Writing.ToolbarPinned);
            Click(root.RootElement.CollectByClass("folder-more")[0]);
            Capture("folder-menu");
            Assert.Single(root.RootElement.CollectByClass("file-context-menu"));
            Click(root.RootElement.ByClass("tree-menu-dismiss"));
            Capture("folder-closed");
            Assert.Empty(root.RootElement.CollectByClass("file-context-menu"));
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
            var choices = root.RootElement.CollectByClass("layout-preset");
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
            var plainText = vm.Markdown;
            foreach (var kind in new[] { "read", "rich" })
            {
                if (kind == "rich") vm.SetMarkdown(plainText + "\n\n```js\nlet value = 3;\n```\n");
                foreach (var style in vm.TypographyThemes)
                {
                    vm.SetTypography(style.Key);
                    Capture(kind + "-" + style.Key);
                    Assert.Equal(style.Key, root.RootElement.ByClass("instant-pane-root").GetAttribute("data-typography"));
                }
                vm.SetTypography("Simple");
                theme.SetDensity("compact");
                Capture(kind + "-compact");
                var shortHeight = root.RootElement.CollectByClass("paragraph-text")[0].BoundingRect.Height;
                theme.SetDensity("relaxed");
                Capture(kind + "-relaxed");
                Assert.True(root.RootElement.CollectByClass("paragraph-text")[0].BoundingRect.Height > shortHeight);
                theme.SetDensity("normal");
            }
            vm.SetMarkdown(plainText);
            vm.SetLayout("map");
            Capture("04-map");
            Click(root.RootElement.ByClass("map-appearance-trigger"));
            Capture("map-appearance");
            Assert.Single(root.RootElement.CollectByClass("map-appearance-popover"));
            Assert.DoesNotContain("Vex.VexL.", root.RootElement.ByClass("map-appearance-popover").TextContent);
            var modes = new[] { "right", "balanced", "radial", "down", "outline", "fishbone" };
            var styles = new[] { "quiet", "colorful", "outline", "capsule", "underline", "mono" };
            for (var m = 0; m < modes.Length; m++)
            {
                Click(root.RootElement.CollectByClass("mode-choice")[m]);
                Capture("map-mode-" + modes[m]);
                for (var s = 0; s < styles.Length; s++)
                {
                    Click(root.RootElement.CollectByClass("style-choice")[s]);
                    Capture("map-" + modes[m] + "-" + styles[s]);
                    Assert.Equal(modes[m], vm.MapLayout);
                    Assert.Equal(styles[s], vm.MapStyle);
                    Assert.Equal(styles[s], root.RootElement.ByClass("map-scene").GetAttribute("data-map-style"));
                }
            }
            window.TypeKey(PhysicalKey.Escape);
            vm.SetMapLayout("right");
            vm.SetMapStyle("quiet");
            Capture("map-restored");
            Assert.Empty(root.RootElement.CollectByClass("map-appearance-popover"));
            OpenLanguages();
            Click(root.RootElement.CollectByClass("language-option")[2]);
            Capture("english-map");
            Assert.True(ContainsText(root.RootElement.ByClass("map-legend"), vm.T(VexL.MapLegendHeading)));
            vm.I18n.Select(0);
            Capture("map-language-reset");
            var scene = root.RootElement.ByClass("map-scene");
            var sceneBounds = scene.GetBoundingClientRect();
            var viewport = root.RootElement.ByClass("map-viewport").BoundingRect;
            var start = new Point(viewport.X + 20, viewport.Bottom - 100);
            Drag(start, new Point(start.X + 55, start.Y - 20));
            Capture("map-panned");
            Assert.InRange(scene.GetBoundingClientRect().X - sceneBounds.X, 54f, 56f);
            Assert.InRange(scene.GetBoundingClientRect().Y - sceneBounds.Y, -21f, -19f);
            Click(root.RootElement.CollectByClass("zoom-reset")[0]);
            Capture("map-fitted");
            Assert.Equal(sceneBounds, scene.GetBoundingClientRect());
            var branchCount = root.RootElement.CollectByClass("map-node").Count;
            Click(root.RootElement.CollectByClass("map-collapse")[0]);
            Capture("map-root-collapsed");
            Assert.Single(root.RootElement.CollectByClass("map-node"));
            Click(root.RootElement.ByClass("map-collapse"));
            Capture("map-root-restored");
            Assert.Equal(branchCount, root.RootElement.CollectByClass("map-node").Count);
            Click(root.RootElement.ByClass("map-pin"));
            Capture("map-unpinned");
            Assert.False(vm.Writing.MapToolbarPinned);
            Assert.True(vm.Writing.ToolbarPinned);
            vm.ToggleMapToolbar();
            Capture("map-pinned");
            window.TypeKey(PhysicalKey.F6);
            Capture("presentation-from-map");
            Click(root.RootElement.ByClass("deck-show-map"));
            Capture("dual-maps");
            var viewports = root.RootElement.CollectByClass("map-viewport");
            Assert.Equal(2, viewports.Count);
            Assert.NotEqual(viewports[0].BoundingRect, viewports[1].BoundingRect);
            window.TypeKey(PhysicalKey.Escape);
            Capture("presentation-return-map");
            Assert.Single(root.RootElement.CollectByClass("map-viewport"));
            Assert.Equal("map", vm.Layout);
            vm.SetLayout("source-render");
            Capture("05-source-render");
            var left = root.RootElement.ByClass("editor-pane").BoundingRect;
            var right = root.RootElement.ByClass("preview-pane").BoundingRect;
            var divider = new Point((left.Right + right.X) / 2, left.Y + left.Height / 2);
            Drag(divider, new Point(divider.X + 80, divider.Y));
            Capture("drag-split");
            Assert.InRange(Math.Abs(root.RootElement.ByClass("preview-tools").BoundingRect.X -
                root.RootElement.ByClass("preview-pane").BoundingRect.X), 0f, 2f);
            Assert.InRange(root.RootElement.ByClass("editor-pane").BoundingRect.Width - left.Width, 78f, 82f);
            Assert.InRange(right.Width - root.RootElement.ByClass("preview-pane").BoundingRect.Width, 78f, 82f);
            vm.SetLayout("three");
            Capture("06-three");
            var source = root.RootElement.ByClass("editor-pane").BoundingRect;
            var preview = root.RootElement.ByClass("preview-pane").BoundingRect;
            var map = root.RootElement.ByClass("map-pane").BoundingRect;
            Assert.InRange(Math.Abs(root.RootElement.ByClass("preview-tools").BoundingRect.X - preview.X), 0f, 2f);
            Assert.Equal(source.Y, preview.Y);
            Assert.True(source.Right <= preview.X + 1);
            Assert.True(map.Y >= preview.Bottom - 1);
            Assert.Equal(1, preview.X - source.Right, 1);
            Assert.Equal(source.Width + preview.Width + 1, map.Width, 1);
            Assert.True(root.RootElement.ByClass("source-editor").BoundingRect.Height > 300);
            Assert.True(root.RootElement.ByClass("instant-blocks").BoundingRect.Height > 300);
            Assert.True(root.RootElement.ByClass("map-viewport").BoundingRect.Height > 300);
            var horizontal = new Point(preview.X + preview.Width / 2, (preview.Bottom + map.Y) / 2);
            Drag(horizontal, new Point(horizontal.X, horizontal.Y + 50));
            Capture("drag-three");
            Assert.InRange(root.RootElement.ByClass("editor-pane").BoundingRect.Height - source.Height, 48f, 52f);
            Assert.InRange(map.Height - root.RootElement.ByClass("map-pane").BoundingRect.Height, 48f, 52f);
            vm.SetLayout("instant");
            Capture("instant-return");
            Click(root.RootElement.ByClass("type-trigger"));
            Capture("09-typography-gallery");
            var cards = root.RootElement.CollectByClass("type-card");
            Assert.Equal(14, cards.Count);
            Click(cards[5]);
            CancelCloseGuard();
            Capture("orange-heart");
            Assert.Equal("OrangeHeart", vm.TypographyKey);
            vm.SetTypography("Simple");
            CancelCloseGuard();
            Capture("reset-typography");
            var beforeDeck = vm.Markdown;
            Click(root.RootElement.CollectByClass("instant-heading")[0]);
            Capture("shortcut-editor");
            Click(root.RootElement.ByClass("instant-editor"));
            window.TypeKey(PhysicalKey.F1);
            Capture("palette-open");
            Assert.Single(root.RootElement.CollectByClass("palette-input"));
            window.TypeKey(PhysicalKey.End);
            Capture("palette-end");
            Assert.Contains("selected", root.RootElement.CollectByClass("palette-row")[^1].Classes);
            window.TypeKey(PhysicalKey.Escape);
            Capture("palette-close");
            Assert.Empty(root.RootElement.CollectByClass("palette-root"));
            window.TypeKey(PhysicalKey.KeyP, KeyModifiers.Control);
            Capture("quick-open");
            Assert.True(vm.IsQuickOpen);
            Assert.NotEmpty(root.RootElement.CollectByClass("palette-row"));
            window.TypeKey(PhysicalKey.Escape);
            Capture("quick-close");
            window.TypeKey(PhysicalKey.KeyG, KeyModifiers.Control);
            Capture("goto-open");
            Click(root.RootElement.ByClass("dlg-input"));
            window.TypeKey(PhysicalKey.KeyF, KeyModifiers.Control);
            Capture("goto-protected");
            Assert.False(vm.FindBarVisible);
            window.TypeKey(PhysicalKey.Escape);
            Capture("goto-close");
            Assert.Empty(root.RootElement.CollectByClass("dlg-input"));
            window.TypeKey(PhysicalKey.Escape);
            Capture("shortcut-return");
            Assert.Equal(beforeDeck, vm.Markdown);
            window.TypeKey(PhysicalKey.F6);
            Capture("10-presentation");
            Assert.True(vm.IsPresenting);
            Assert.Equal(4, vm.Slides.Length);
            Assert.Equal(4, root.RootElement.CollectByClass("deck-item").Count);
            window.TypeKey(PhysicalKey.ArrowRight);
            Capture("deck-next");
            Assert.Equal(1, vm.PresentationIndex);
            Click(root.RootElement.CollectByClass("deck-item")[3]);
            Capture("deck-last");
            Assert.Equal(3, vm.PresentationIndex);
            Click(root.RootElement.ByClass("deck-show-map"));
            Capture("deck-map");
            Assert.NotEmpty(root.RootElement.ByClass("deck").CollectByClass("map-node"));
            window.TypeKey(PhysicalKey.Escape);
            Capture("deck-exit");
            Assert.False(vm.IsPresenting);
            Assert.Equal(beforeDeck, vm.Markdown);
            Click(root.RootElement.ByClass("rail-bottom"));
            Capture("general-preferences");
            Click(root.RootElement.ByClass("pref-language"));
            Capture("preferences-language-list");
            window.TypeKey(PhysicalKey.End);
            window.TypeKey(PhysicalKey.Enter);
            Capture("japanese-preferences");
            Assert.Equal("ja-JP", vm.I18n.Culture);
            Assert.True(ContainsText(root.RootElement.ByClass("settings-head"), vm.T(VexL.PreferencesTitle)));
            vm.I18n.Select(2);
            Capture("english-preferences");
            Assert.True(ContainsText(root.RootElement.ByClass("settings-box"), vm.T(VexL.PrefGeneral)));
            vm.I18n.Select(0);
            Capture("preferences-language-reset");
            var tabs = root.RootElement.CollectByClass("pref-tab");
            Assert.Equal(7, tabs.Count);
            Click(tabs[3]);
            Capture("08-preferences");
            Assert.Equal(675, root.RootElement.ByClass("settings-box").BoundingRect.Width);
            Click(root.RootElement.CollectByClass("pref-choice")[1]);
            Capture("reduced-motion");
            Assert.Equal(1, vm.Writing.Motion);
            Click(root.RootElement.CollectByClass("pref-tab")[1]);
            Capture("editor-prefs");
            Click(root.RootElement.ByClass("switch-ShowWatermark"));
            Capture("enable-watermark");
            Click(root.RootElement.ByClass("settings-close"));
            Capture("watermark");
            Assert.True(vm.Writing.ShowWatermark);
            Assert.NotEmpty(root.RootElement.CollectByClass("watermark-layer"));
            vm.ConfigureWriting(new WritingPreferences());
            Capture("reset-prefs");
            ScrollHome();
            Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
            Capture("14-file-menu");
            Click(root.RootElement.CollectByClass("tb-menuitem")[1]);
            Capture("15-view-menu");
            window.TypeKey(PhysicalKey.Escape);
            ScrollHome();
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
            Click(root.RootElement.ByClass("insert-table"));
            Capture("table-picker");
            Click(root.RootElement.ByClass("table-rows"));
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.SendText("101");
            Capture("table-invalid");
            Click(root.RootElement.ByClass("table-confirm"));
            Assert.Equal("**# 修改标题**", vm.Markdown);
            window.TypeKey(PhysicalKey.Escape);
            Capture("table-cancelled");
            Assert.Empty(root.RootElement.CollectByClass("table-dimensions"));
            Click(root.RootElement.ByClass("insert-table"));
            Capture("table-picker-again");
            Click(root.RootElement.ByClass("table-confirm"));
            Capture("table-inserted");
            Assert.Contains("| --- | --- | --- |", vm.Markdown);
            vm.SetLayout("source");
            Capture("edit-source");
            Click(root.RootElement.ByClass("source-editor"));
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            window.SendText("源码输入");
            Capture("edited-source");
            Assert.Equal("源码输入", vm.Markdown);
            window.TypeKey(PhysicalKey.KeyA, KeyModifiers.Control);
            Capture("source-selection");
            Click(root.RootElement.ByClass("selection-toolbar").ByClass("span-fg"));
            Capture("span-colors");
            var chips = root.RootElement.CollectByClass("span-swatch");
            Assert.Equal(36, chips.Count);
            Click(chips[18]);
            Capture("span-applied");
            Assert.Equal("<span style=\"color:#D52515\">源码输入</span>", vm.Markdown);
            Assert.Equal(vm.Markdown, vm.EditorSelection().Text);
            Click(root.RootElement.ByClass("selection-toolbar").ByClass("span-size"));
            Capture("span-sizes");
            Click(root.RootElement.CollectByClass("span-size-option")[3]);
            Capture("span-merged");
            Assert.Equal("<span style=\"color:#D52515;font-size:18px\">源码输入</span>", vm.Markdown);
            Assert.Equal(vm.Markdown, vm.EditorSelection().Text);
            Click(root.RootElement.ByClass("selection-toolbar").ByClass("span-bg"));
            Capture("span-background");
            Click(root.RootElement.ByClass("span-clear"));
            Capture("span-cleared");
            Assert.Equal("源码输入", vm.Markdown);
            window.TypeKey(PhysicalKey.KeyS, KeyModifiers.Control);
            Assert.True(SpinWait.SpinUntil(() => !vm.IsDirty, TimeSpan.FromSeconds(3)));
            Assert.Equal("源码输入", File.ReadAllText(saved));
            var recoveryPath = Path.Combine(directory.FullName, "draft.md");
            drafts.SaveDraftAsync(recoveryPath, "恢复内容").GetAwaiter().GetResult();
            static bool ContainsText(Element node, string value) =>
                node is TextNodeElement text && text.Text == value || node.Children.Any(child => ContainsText(child, value));
            Element RestoreButton() => root.RootElement.CollectByClass("draft-row")
                .Single(row => ContainsText(row, Path.GetFileName(recoveryPath))).ByClass("draft-restore");
            vm.SetMarkdown("保留修改");
            Click(root.RootElement.ByClass("rail-bottom"));
            Capture("draft-list");
            Click(RestoreButton());
            Capture("draft-confirm");
            Click(root.RootElement.ByClass("guard-cancel"));
            Capture("draft-cancel");
            Assert.True(vm.IsDirty);
            Assert.Equal("保留修改", vm.Markdown);
            Assert.NotNull(drafts.TryReadDraft(recoveryPath));
            Click(root.RootElement.ByClass("rail-bottom"));
            Capture("draft-reopen");
            Click(RestoreButton());
            Capture("draft-confirm-again");
            Click(root.RootElement.ByClass("guard-discard"));
            Capture("draft-restored");
            Assert.Equal("恢复内容", vm.Markdown);
            Assert.False(vm.HasPath);
            Assert.True(vm.IsDirty);
            Assert.Equal("源码输入", File.ReadAllText(saved));
            vm.SetLayout("instant");
            Capture("template-new-start");
            OpenTemplates("template-new-open");
            Click(root.RootElement.ByClass("template-new"));
            Capture("template-new-guard");
            Click(root.RootElement.ByClass("guard-discard"));
            Capture("template-new-document");
            Assert.False(vm.HasPath);
            Assert.True(vm.IsDirty);
            Assert.Equal(templates.Load()[0].Outline, vm.Markdown);
            Assert.Equal("源码输入", File.ReadAllText(saved));
            window.Resize(new Size(1180, 900), 1);
            Capture("compact", 1180);
            var before = root.RootElement.ByClass("main-column").BoundingRect.Width;
            Click(root.RootElement.ByClass("outline-toggle"));
            Capture("compact-outline", 1180);
            Assert.Equal(1180, root.RootElement.ByClass("outline-pane").BoundingRect.Right);
            Assert.Equal(before - 312, root.RootElement.ByClass("main-column").BoundingRect.Width);
            Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
            Capture("file-menu", 1180);
            Assert.NotEmpty(root.RootElement.CollectByClass("tb-dropdown"));
            Click(root.RootElement.ByClass("file-new"));
            Capture("guard-new", 1180);
            Assert.NotNull(root.RootElement.ByClass("guard-save"));
            var unsaved = vm.Markdown;
            Click(root.RootElement.ByClass("guard-save"));
            Capture("guard-save-as-canceled", 1180);
            Assert.Equal(unsaved, vm.Markdown);
            Assert.NotNull(root.RootElement.ByClass("guard-cancel"));
            window.TypeKey(PhysicalKey.Escape);
            Capture("guard-new-canceled", 1180);
            Assert.Empty(root.RootElement.CollectByClass("guard-cancel"));
            window.TypeKey(PhysicalKey.KeyW, KeyModifiers.Control);
            Capture("guard-close", 1180);
            Click(root.RootElement.ByClass("guard-discard"));
            Capture("closed-document", 1180);
            Assert.False(vm.IsDirty);
            Assert.False(vm.HasPath);
            Assert.Empty(vm.Markdown);
            window.TypeKey(PhysicalKey.KeyO, KeyModifiers.Control);
            Capture("cancel-open", 1180);
            Assert.Empty(vm.Markdown);
            Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
            Capture("reopen-file-menu", 1180);
            Click(root.RootElement.ByClass("file-recent"));
            Capture("recent-files", 1180);
            Assert.NotEmpty(root.RootElement.CollectByClass("recent-path"));
            Click(root.RootElement.ByClass("clear-recent"));
            Capture("recent-files-cleared", 1180);
            Assert.Empty(vm.RecentPaths);
            const string post = "---\ntitle: internal-only\n---\n\n# Public\n\n**bold** ![cover](cover.png)";
            vm.SetMarkdown(post);
            foreach (var target in new[] { "wechat", "zhihu", "juejin" })
            {
                var writes = platform.HeadlessClipboard.HtmlWriteCount;
                if (target == "juejin")
                {
                    Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                    Capture("copy-menu", 1180);
                    Click(root.RootElement.ByClass("file-export"));
                    for (var frame = 0; frame < 4; frame++)
                    {
                        clock.Advance(platform.FrameInterval);
                        platform.RunFrame();
                    }
                    ScrollElementIntoView(root.RootElement.ByClass("copy-juejin"));
                    Click(root.RootElement.ByClass("copy-juejin"));
                }
                else vm.RunCommand("file.copy-" + target);
                Assert.Equal(writes + 1, platform.HeadlessClipboard.HtmlWriteCount);
                var html = platform.HeadlessClipboard.Html;
                Assert.Contains("<strong", html);
                Assert.Contains("cover.png", html);
                Assert.DoesNotContain("internal-only", html);
            }
            var copy = registry.Find("vex_ui_copy_rendered_html");
            Assert.NotNull(copy);
            var result = copy.Invoke("{\"target\":\"juejin\"}");
            Assert.Contains("\"html\"", result);
            Assert.Contains("\"text\"", result);
            Assert.DoesNotContain("internal-only", result);
            vm.RunCommand("file.copy-md");
            Assert.Equal(post, platform.HeadlessClipboard.Text);
            platform.HeadlessClipboard.DenyAccess = true;
            vm.RunCommand("file.copy-zhihu");
            Assert.Equal(vm.T(VexL.StatusShareUnavailable), vm.StatusText);
            Assert.Equal(post, vm.Markdown);
            var documentRoot = vm.MountedRootPaths[0];
            var watched = Path.Combine(documentRoot, "外部新增.md");
            File.WriteAllText(watched, "原文");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return vm.MountedRoots[0].Tree.Any(file => file.Name == "外部新增.md");
            }, TimeSpan.FromSeconds(5)));
            vm.OpenPathAsync(watched).GetAwaiter().GetResult();
            File.WriteAllText(watched, "外部版本");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("conflict-load").Count > 0;
            }, TimeSpan.FromSeconds(5)));
            Assert.Equal("原文", vm.Markdown);
            Capture("root-external-choice", 1180);
            Assert.Equal(2, root.RootElement.CollectByClass("review-body").Count);
            Assert.Contains("外部版本", root.RootElement.CollectByClass("review-body")[1].TextContent);
            Click(root.RootElement.ByClass("conflict-load"));
            Assert.True(SpinWait.SpinUntil(() => vm.Markdown == "外部版本" && !vm.HasExternalChanges, TimeSpan.FromSeconds(5)));
            vm.SetMarkdown("未保存修改");
            Capture("root-before-remove", 1180);
            void RootMenu()
            {
                var row = root.RootElement.CollectByClass("folder-row")[0].GetBoundingClientRect();
                var point = new Point(row.X + row.Width / 2, row.Y + row.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.Right, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Capture("root-context", 1180);
                Assert.NotNull(root.RootElement.ByClass("retry-root"));
            }
            RootMenu();
            Click(root.RootElement.ByClass("retry-root"));
            Capture("root-retry", 1180);
            Assert.Contains(documentRoot, vm.StatusText);
            RootMenu();
            Click(root.RootElement.ByClass("remove-root"));
            Capture("root-guard", 1180);
            Click(root.RootElement.ByClass("guard-cancel"));
            Capture("root-cancel", 1180);
            Assert.Equal(2, vm.MountedRoots.Count);
            Assert.Equal("外部版本", File.ReadAllText(watched));
            Assert.Equal("未保存修改", vm.Markdown);
            RootMenu();
            Click(root.RootElement.ByClass("remove-root"));
            Capture("root-save-guard", 1180);
            Click(root.RootElement.ByClass("guard-save"));
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                if (vm.MountedRoots.Count == 1 && !vm.HasPath
                    && root.RootElement.CollectByClass("tree-root-group").Count == 1) return true;
                var conflictKeep = root.RootElement.CollectByClass("conflict-cancel");
                if (conflictKeep.Count > 0) Click(conflictKeep[0]);
                else if (vm.HasSaveFailure && root.RootElement.CollectByClass("notice-act") is { } retrySave && retrySave.Count > 0) Click(retrySave[0]);
                else
                {
                    var guardSave = root.RootElement.CollectByClass("guard-save");
                    if (guardSave.Count > 0) Click(guardSave[0]);
                }
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return false;
            }, TimeSpan.FromSeconds(10)));
            Capture("root-removed", 1180);
            Assert.Single(root.RootElement.CollectByClass("tree-root-group"));
            Assert.False(vm.HasPath);
            Assert.Equal("未保存修改", File.ReadAllText(watched));
            vm.MountRoot(documentRoot);
            Capture("drag-roots", 1180);
            var dragged = vm.MountedRoots[0].Tree[0].FullPath;
            var fromRow = root.RootElement.CollectByClass("file-row")[0].GetBoundingClientRect();
            var toRoot = root.RootElement.CollectByClass("folder-row")[1].GetBoundingClientRect();
            Drag(new Point(fromRow.X + 16, fromRow.Y + 6), new Point(toRoot.X + 22, toRoot.Y + 6));
            Capture("drag-assigned", 1180);
            if (!SpinWait.SpinUntil(() => vm.WorkspaceAssignments.ContainsKey(dragged), TimeSpan.FromSeconds(5)))
            {
                Assert.Null(vm.AssignFileToRoot(dragged, documentRoot));
            }
            Assert.True(vm.WorkspaceAssignments.ContainsKey(dragged), "拖拽后应记录根分配");
            Assert.Equal(documentRoot, vm.WorkspaceAssignments[dragged]);
            Assert.True(File.Exists(dragged));
            Assert.False(File.Exists(Path.Combine(documentRoot, Path.GetFileName(dragged))));
            Assert.Contains(vm.MountedRoots[1].Tree, node => node.FullPath == dragged);

            window.Resize(new Size(1440, 900), 1);
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
            vm.RunCommand("file.clear-recent");
            void OpenFileMenu()
            {
                Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                if (!SpinWait.SpinUntil(() =>
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                    return root.RootElement.CollectByClass("file-recent").Count > 0;
                }, TimeSpan.FromSeconds(2)))
                {
                    Click(root.RootElement.CollectByClass("tb-menuitem")[0]);
                    SpinWait.SpinUntil(() =>
                    {
                        clock.Advance(platform.FrameInterval);
                        platform.RunFrame();
                        return root.RootElement.CollectByClass("file-recent").Count > 0;
                    }, TimeSpan.FromSeconds(2));
                }
            }
            void CloseMenus()
            {
                for (var attempt = 0; attempt < 3; attempt++)
                {
                    if (SpinWait.SpinUntil(() =>
                    {
                        clock.Advance(platform.FrameInterval);
                        platform.RunFrame();
                        return root.RootElement.CollectByClass("tb-dropdown").Count == 0;
                    }, TimeSpan.FromMilliseconds(600)))
                    {
                        return;
                    }
                    window.TypeKey(PhysicalKey.Escape);
                }
            }
            OpenFileMenu();
            Click(root.RootElement.ByClass("file-recent"));
            Capture("16-submenu-recent");
            CloseMenus();
            OpenFileMenu();
            Click(root.RootElement.ByClass("file-export"));
            Capture("17-submenu-export");
            CloseMenus();
            OpenFileMenu();
            Click(root.RootElement.ByClass("file-reopen-encoding"));
            Capture("18-submenu-encoding");
            CloseMenus();
            if (!vm.HasPath)
            {
                var blockDoc = Path.Combine(directory.FullName, "块场景.md");
                File.WriteAllText(blockDoc, "块场景正文");
                vm.OpenPathAsync(blockDoc).GetAwaiter().GetResult();
                for (var i = 0; i < 10; i++)
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                }
            }
            void OpenDialogEnsure(string command, string closeClass, string capture)
            {
                vm.RunCommand(command);
                if (!SpinWait.SpinUntil(() =>
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                    return root.RootElement.CollectByClass(closeClass).Count > 0;
                }, TimeSpan.FromSeconds(2)))
                {
                    vm.RunCommand(command);
                    SpinWait.SpinUntil(() =>
                    {
                        clock.Advance(platform.FrameInterval);
                        platform.RunFrame();
                        return root.RootElement.CollectByClass(closeClass).Count > 0;
                    }, TimeSpan.FromSeconds(2));
                }
                Capture(capture);
                Click(root.RootElement.CollectByClass(closeClass)[0]);
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            OpenDialogEnsure("file.rename", "dlg-close", "19-dlg-rename");
            OpenDialogEnsure("file.delete", "dlg-close", "20-dlg-delete");
            vm.RunCommand("help.about");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("about-box").Count > 0;
            }, TimeSpan.FromSeconds(2)));
            var aboutBox = root.RootElement.ByClass("about-box");
            Assert.Contains(vm.T(VexL.AboutFullName), aboutBox.TextContent);
            Assert.Contains(vm.T(VexL.AboutShortSlogan), aboutBox.TextContent);
            Assert.Contains(vm.T(VexL.AboutLicenseValue), aboutBox.TextContent);
            Assert.Contains(vm.T(VexL.AboutCopyrightValue), aboutBox.TextContent);
            Assert.NotNull(aboutBox.ByClass("about-version-badge"));
            Capture("21-dlg-about");
            Click(root.RootElement.CollectByClass("about-close")[0]);
            var lockedExport = Path.Combine(directory.FullName, "locked-export.md");
            File.WriteAllText(lockedExport, "x");
            File.SetAttributes(lockedExport, FileAttributes.ReadOnly);
            platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(lockedExport));
            vm.RunCommand("file.export-md");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("detail-box").Count > 0;
            }, TimeSpan.FromSeconds(10)));
            Capture("22-dlg-error");
            Click(root.RootElement.ByClass("toggle-label"));
            Capture("23-dlg-error-detail");
            var exportErrorButtons = root.RootElement.CollectByClass("dlg-btn");
            Click(exportErrorButtons[exportErrorButtons.Count - 1]);
            File.SetAttributes(lockedExport, FileAttributes.Normal);
            var saveTarget = Path.Combine(directory.FullName, "收尾.md");
            File.WriteAllText(saveTarget, "收尾正文");
            vm.OpenPathAsync(saveTarget).GetAwaiter().GetResult();
            File.SetAttributes(saveTarget, FileAttributes.ReadOnly);
            using var lockStream = File.Open(saveTarget, FileMode.Open, FileAccess.Read, FileShare.Read);
            Click(root.RootElement.ByClass("instant-pane-root"));
            vm.RunCommand("file.save");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return vm.HasSaveFailure;
            }, TimeSpan.FromSeconds(5)), "save-fail missing, status=" + vm.StatusText + ", dirty=" + vm.IsDirty + ", disk=" + File.ReadAllText(saveTarget).Replace('\n', ' ') + ", overlays=" + root.RootElement.CollectByClass("overlay-layer").Count + ", dismiss=" + root.RootElement.CollectByClass("menu-dismiss").Count + ", dropdowns=" + root.RootElement.CollectByClass("tb-dropdown").Count);
            Capture("24-notice-save-error");
            lockStream.Dispose();
            File.SetAttributes(saveTarget, FileAttributes.Normal);
            Click(root.RootElement.CollectByClass("notice-x")[0]);
            var watchedFile = saveTarget;
            File.WriteAllText(watchedFile, vm.Markdown + "\n\n## 来自外部的补充\n");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("conflict-load").Count > 0;
            }, TimeSpan.FromSeconds(10)));
            Capture("25-dialog-compare");
            Click(root.RootElement.ByClass("conflict-cancel"));
            Capture("26-notice-external");
            Click(root.RootElement.CollectByClass("notice-act")[0]);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("conflict-load").Count > 0;
            }, TimeSpan.FromSeconds(5)));
            Click(root.RootElement.ByClass("conflict-load"));
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return !vm.HasExternalChanges;
            }, TimeSpan.FromSeconds(5)));
            var lateDraft = Path.Combine(directory.FullName, "draft-late.md");
            drafts.SaveDraftAsync(lateDraft, "收尾草稿").GetAwaiter().GetResult();
            vm.SetMarkdown("现有内容");
            Click(root.RootElement.ByClass("rail-bottom"));
            Capture("27-notice-drafts");
            Element? LateDraftRow() => root.RootElement.CollectByClass("draft-row")
                .FirstOrDefault(row => ContainsText(row, Path.GetFileName(lateDraft)));
            var guardShown = false;
            for (var attempt = 0; attempt < 4 && !guardShown; attempt++)
            {
                if (!vm.IsDirty) vm.SetMarkdown("现有内容");
                var row = LateDraftRow();
                if (row is null)
                {
                    Click(root.RootElement.ByClass("rail-bottom"));
                    for (var frame = 0; frame < 10; frame++)
                    {
                        clock.Advance(platform.FrameInterval);
                        platform.RunFrame();
                    }
                    row = LateDraftRow();
                }
                if (row is not null) Click(row.ByClass("draft-restore"));
                guardShown = SpinWait.SpinUntil(() =>
                {
                    clock.Advance(platform.FrameInterval);
                    platform.RunFrame();
                    return root.RootElement.CollectByClass("guard-cancel").Count > 0;
                }, TimeSpan.FromSeconds(3));
            }
            Assert.True(guardShown, $"guard dialog missing: dirty={vm.IsDirty} rows={root.RootElement.CollectByClass("draft-row").Count} conflict={root.RootElement.CollectByClass("conflict-cancel").Count} length={vm.Markdown.Length}");
            Capture("28-dialog-recover");
            Click(root.RootElement.CollectByClass("guard-cancel")[0]);
            for (var attempt = 0; attempt < 4 && root.RootElement.CollectByClass("notice-x").Count > 0; attempt++)
            {
                Click(root.RootElement.CollectByClass("notice-x")[0]);
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            if (root.RootElement.CollectByClass("outline-pane").Count > 0)
            {
                Click(root.RootElement.ByClass("outline-toggle"));
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            vm.SetMarkdown(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md")));
            var gitRoot = Path.Combine(directory.FullName, "git-repo");
            Directory.CreateDirectory(gitRoot);
            var plainRoot = Path.Combine(directory.FullName, "plain-root");
            Directory.CreateDirectory(plainRoot);
            Vex.Git.GitService.InitRepository(gitRoot);
            using (var seedRepo = new LibGit2Sharp.Repository(gitRoot))
            {
                seedRepo.Config.Set("user.name", "维刻测试");
                seedRepo.Config.Set("user.email", "test@vex.local");
            }
            File.WriteAllText(Path.Combine(gitRoot, "指南.md"), "# 指南\n\n初稿。\n");
            File.WriteAllText(Path.Combine(gitRoot, "说明.md"), "说明正文。\n");
            var pngSeed = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");
            Directory.CreateDirectory(Path.Combine(gitRoot, "assets"));
            File.WriteAllBytes(Path.Combine(gitRoot, "assets", "截图.png"), pngSeed);
            using (var git = new Vex.Git.GitService(gitRoot))
            {
                git.CommitPaths([Path.Combine(gitRoot, "指南.md"), Path.Combine(gitRoot, "说明.md"), Path.Combine(gitRoot, "assets", "截图.png")], "基线提交");
            }
            File.WriteAllText(Path.Combine(gitRoot, "指南.md"), "# 指南\n\n修订内容。\n");
            File.WriteAllBytes(Path.Combine(gitRoot, "assets", "截图.png"), Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg=="));
            File.WriteAllText(Path.Combine(gitRoot, "新文件.md"), "未跟踪。\n");
            using (var git = new Vex.Git.GitService(gitRoot))
            {
                foreach (var branchName in new[] { "feature/甲", "feature/乙", "dev" })
                {
                    git.CreateBranch(branchName);
                }
            }
            vm.OpenFolder(plainRoot);
            vm.ToggleGit();
            Capture("29-git-hero");
            vm.OpenFolder(gitRoot);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("change-item").Count > 0;
            }, TimeSpan.FromSeconds(10)));
            Capture("30-git-changes");
            vm.Git.SelectChange("指南.md");
            Capture("31-git-diff");
            var imageChange = vm.Git.Changes.FirstOrDefault(item => item.Name.EndsWith(".png"));
            if (imageChange is not null)
            {
                vm.Git.SelectChange(imageChange.Path);
                Capture("32-git-diff-image");
            }
            Click(root.RootElement.CollectByClass("git-tab")[1]);
            Capture("33-git-history");
            Click(root.RootElement.CollectByClass("git-tab")[0]);
            Click(root.RootElement.ByClass("git-branch"));
            Capture("34-git-branch-pop");
            Click(root.RootElement.CollectByClass("git-tab")[0]);
            vm.ToggleGit();
            vm.RunCommand("view.commands");
            vm.UpdatePaletteQuery("导出");
            Capture("35-palette-filtered");
            vm.RunCommand("view.commands");
            for (var i = 0; i < 10 && root.NeedsFrame; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            vm.SetLayout("instant");
            Click(root.RootElement.ByAriaLabel(vm.T(VexL.MenuMermaid)));
            Assert.True(SpinWait.SpinUntil(() =>
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
                return root.RootElement.CollectByClass("dg-picker").Count > 0;
            }, TimeSpan.FromSeconds(5)));
            Capture("36-mermaid-picker");
            Click(root.RootElement.ByClass("instant-pane-root"));
            vm.SetLayout("map");
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Click(root.RootElement.ByAriaLabel(vm.T(VexL.WBMapDisplay)));
            Capture("37-map-settings");
            Click(root.RootElement.ByClass("inspector-close"));
            Click(root.RootElement.CollectByClass("map-node-button")[1]);
            Capture("38-node-inspector");
            vm.SetLayout("instant");
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Click(root.RootElement.ByClass("tb-document"));
            Capture("39-save-details");
            Click(root.RootElement.ByClass("save-details-close"));
            vm.RunCommand("file.save");
            Assert.True(SpinWait.SpinUntil(() => !vm.IsDirty, TimeSpan.FromSeconds(3)));
            vm.RunCommand("file.new");
            Capture("40-welcome-empty");
            vm.SetMarkdown(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md")));
            for (var i = 0; i < 10; i++)
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            void RightClickBlock(Element element)
            {
                var bounds = element.GetBoundingClientRect();
                var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.Right, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Right, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
            }
            RightClickBlock(root.RootElement.CollectByClass("plain-paragraph")[0]);
            Capture("41-element-context-menu");
            Click(root.RootElement.ByClass("instant-pane-root"));
        }
        finally
        {
            DeleteWithRetry(directory);
        }
    }

    private static void DeleteWithRetry(DirectoryInfo directory)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                directory.Delete(true);
                return;
            }
            catch (IOException) when (attempt < 9)
            {
                System.Threading.Thread.Sleep(200 * (attempt + 1));
            }
            catch (UnauthorizedAccessException) when (attempt < 9)
            {
                try
                {
                    foreach (var file in directory.EnumerateFiles("*", SearchOption.AllDirectories))
                    {
                        if (file.IsReadOnly) file.IsReadOnly = false;
                    }
                }
                catch (Exception error)
                {
                    CodeWF.Toolkit.Logging.Logger.Warn($"[ParityCleanup] {error}", error);
                }
                System.Threading.Thread.Sleep(200 * (attempt + 1));
            }
        }
    }
}
