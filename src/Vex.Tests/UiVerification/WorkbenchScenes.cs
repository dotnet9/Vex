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

public sealed partial class WorkbenchParityTests
{
    private const int SettleFrames = 90;

    public static TheoryData<string> VisualScenes()
    {
        string[] scenes =
        [
            "01-instant", "02-source", "03-read",
            "04-map", "05-source-render", "06-three",
            "07-appearance-menu", "08-preferences", "09-typography-gallery",
            "10-presentation", "11-templates", "12-find",
            "13-replace", "14-file-menu", "15-view-menu",
            "16-submenu-recent", "17-submenu-export", "18-submenu-encoding",
            "19-dlg-rename", "20-dlg-delete", "21-dlg-about",
            "22-dlg-error", "23-dlg-error-detail", "24-notice-save-error",
            "25-dialog-compare", "26-notice-external", "27-notice-drafts",
            "28-dialog-recover", "29-git-hero", "30-git-changes",
            "31-git-diff", "32-git-diff-image", "33-git-history",
            "34-git-branch-pop", "35-palette-filtered", "36-mermaid-picker",
            "37-map-settings", "38-node-inspector", "39-save-details",
            "40-welcome-empty", "41-element-context-menu",
        ];
        var filter = Environment.GetEnvironmentVariable("VEX_PARITY_SCENES")?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var result = new TheoryData<string>();
        foreach (var scene in scenes)
            if (filter is not { Length: > 0 } || filter.Contains(scene[..2])) result.Add(scene);
        return result;
    }

    [Theory]
    [MemberData(nameof(VisualScenes))]
    public void CaptureIsolatedScene(string scene)
    {
        var output = Environment.GetEnvironmentVariable("VEX_PARITY_OUTPUT");
        var profile = VisualProfile.FromEnvironment();
        var sceneRoot = Environment.GetEnvironmentVariable("VEX_SCENE_ROOT");
        var directory = string.IsNullOrWhiteSpace(sceneRoot)
            ? Directory.CreateTempSubdirectory("vex-scene-")
            : new DirectoryInfo(Path.Combine(Directory.CreateDirectory(sceneRoot).FullName,
                "vex-scene-" + Guid.NewGuid().ToString("N")[..8]));
        var number = int.Parse(scene[..2], System.Globalization.CultureInfo.InvariantCulture);
        try
        {
            AwA.Arc.ArcTheme.Register();
            TitleBar.WindowsChromeOverride = true;
            var store = new DocumentStore();
            var files = new FileTreeService(store);
            var theme = new ThemeService();
            var drafts = new AutoSaveDraftService(Path.Combine(directory.FullName, "drafts"));
            theme.SetPalette(profile.Palette);
            theme.Set(profile.Theme);
            var language = new I18nService();
            language.SetCulture(profile.Language);
            var recent = new RecentFilesService(Path.Combine(directory.FullName, "recent.json"));
            var vm = new WorkbenchViewModel(store, files, language,
                recent,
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

            if (number == 40) vm.ShowWelcome();
            else
            {
                AddRoot("samples", [".NET 历史与版本关系", "Avalonia 跨平台之道", "C# 语言之美", "Mermaid 图表图鉴", "主题设计笔记", "图文与链接", "排版与写作", "数学与化学"]);
                AddRoot("写作项目", ["写作路线图", "发布与元数据", "素材清单", "访谈纪要"]);
            }
            var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity-sample.md"));
            var filePath = Path.Combine(directory.FullName, "samples", "排版与写作.md");
            if (number != 40)
            {
                store.SaveAsync(filePath, sample).GetAwaiter().GetResult();
                if (number != 20)
                    store.RestoreSession(store.CaptureSession() with { Baseline = string.Empty, SavedAt = DateTime.MinValue });
            }
            if (number == 16)
            {
                recent.Record(Path.Combine(directory.FullName, "samples", "数学与化学.md"));
                recent.Record(Path.Combine(directory.FullName, "samples", "图文与链接.md"));
                recent.Record(filePath);
            }
            if (number is 27 or 28)
                drafts.SaveDraftAsync(Path.Combine(directory.FullName, "昨日写作手记.md"), "# 昨日写作手记\n\n草稿正文。").GetAwaiter().GetResult();
            vm.SetRecoveryDrafts(number is 27 or 28);
            vm.SetStatus(vm.T(Lang.WorkbenchViewModel.WorkbenchReady));
            vm.SetLayout(number switch
            {
                2 => "source", 3 => "read", 4 or 37 or 38 => "map",
                5 => "source-render", 6 => "three", _ => "instant"
            });
            vm.SetTypography(profile.Typography);
            Assert.Equal(profile.Typography, vm.TypographyKey);
            Assert.Equal(profile.Palette, theme.Palette);
            Assert.Equal(profile.Language, language.Culture);
            var platform = new HeadlessPlatform { DefaultScale = profile.Scale };
            var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(profile.Width, profile.Height) });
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
            Assert.NotNull(root);
            void Pump()
            {
                clock.Advance(platform.FrameInterval);
                platform.RunFrame();
            }
            Element WaitFor(string name)
            {
                Assert.True(SpinWait.SpinUntil(() =>
                {
                    Pump();
                    return root.RootElement.CollectByClass(name).Count > 0;
                }, TimeSpan.FromSeconds(7)), scene + " missing " + name);
                return root.RootElement.ByClass(name);
            }
            void Click(Element element, PointerButtons button = PointerButtons.Left, float offsetX = 0, float offsetY = 0)
            {
                var rect = element.GetBoundingClientRect();
                var point = new Point(rect.X + rect.Width / 2 + offsetX, rect.Y + rect.Height / 2 + offsetY);
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, button, button, KeyModifiers.None, TimeSpan.Zero));
                window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, button, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
                Pump();
            }
            for (var i = 0; i < 10; i++) Pump();
            switch (number)
            {
                case 7: Click(WaitFor("appearance-trigger")); break;
                case 8:
                    vm.RunCommand("tools.settings");
                    WaitFor("pref-tab");
                    Click(root.RootElement.CollectByClass("pref-tab")[3]);
                    break;
                case 9: Click(WaitFor("type-trigger")); break;
                case 10: window.TypeKey(PhysicalKey.F6); break;
                case 11: vm.RunCommand("file.templates"); break;
                case 12: vm.OpenFind(false); break;
                case 13: vm.OpenFind(true); break;
                case >= 14 and <= 18:
                    Click(root.RootElement.CollectByClass("tb-menuitem")[number == 15 ? 1 : 0]);
                    if (number >= 16) Click(WaitFor(number switch
                    {
                        16 => "file-recent", 17 => "file-export", _ => "file-reopen-encoding"
                    }));
                    break;
                case 19: vm.RunCommand("file.rename"); break;
                case 20:
                    vm.SetMarkdown(sample + "\n");
                    vm.RunCommand("file.delete");
                    break;
                case 21: vm.RunCommand("help.about"); break;
                case 22 or 23:
                    var locked = Path.Combine(directory.FullName, "Vex-指南.pdf");
                    File.WriteAllText(locked, "locked");
                    using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        File.SetAttributes(locked, FileAttributes.ReadOnly);
                        platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(locked));
                        vm.RunCommand("file.export-pdf");
                        WaitFor("detail-box");
                    }
                    File.SetAttributes(locked, FileAttributes.Normal);
                    if (number == 23) Click(WaitFor("toggle-label"));
                    break;
                case 24: vm.NotifySaveFailure(filePath); break;
                case 25 or 26:
                    vm.SetMarkdown(sample + "\n");
                    File.WriteAllText(filePath, sample + "\n\n## 来自外部的补充\n");
                    var cancel = WaitFor("conflict-cancel");
                    if (number == 26) Click(cancel);
                    break;
                case 28: Click(WaitFor("notice-act")); break;
                case >= 29 and <= 34:
                    vm.OpenFolder(PrepareRepository(directory, number));
                    vm.ToggleGit();
                    if (number > 29) WaitFor("change-item");
                    if (number > 29)
                    {
                        Assert.Equal(8, vm.Git.Changes.Count);
                        Assert.Equal(7, vm.Git.CheckedCount);
                        Assert.False(vm.Git.Changes.Single(change => change.Name == "待整理.md").Checked);
                    }
                    if (number == 31) vm.Git.SelectChange(vm.Git.Changes.Single(item => item.Name == "架构设计.md").Path);
                    if (number == 32) vm.Git.SelectChange(vm.Git.Changes.Single(item => item.Name.EndsWith(".png")).Path);
                    if (number == 33) Click(root.RootElement.CollectByClass("git-tab")[1]);
                    if (number == 34) Click(WaitFor("git-branch"));
                    break;
                case 35:
                    vm.RunCommand("view.commands");
                    Click(WaitFor("palette-input"));
                    window.SendText(vm.T(Lang.WorkbenchView.Export));
                    Pump();
                    Assert.Equal(vm.T(Lang.WorkbenchView.Export), vm.PaletteQuery);
                    break;
                case 36:
                    Click(root.RootElement.ByAriaLabel(vm.T(Lang.FormatToolbar.MenuMermaid)));
                    var cards = root.RootElement.CollectByClass("dg-card").Count;
                    Assert.True(cards > 0);
                    SvgElement[] WaitForDiagrams(SvgElement[] previous)
                    {
                        SvgElement[] diagrams = [];
                        Assert.True(SpinWait.SpinUntil(() =>
                        {
                            Pump();
                            diagrams = root.RootElement.CollectByClass("dg-thumb-svg").Cast<SvgElement>().ToArray();
                            return diagrams.Length == cards && diagrams.All(svg => svg.Document is not null
                                && previous.All(old => !ReferenceEquals(svg.Document, old.Document)));
                        }, TimeSpan.FromSeconds(10)), $"Mermaid thumbnails {diagrams.Length}/{cards} for {theme.Theme}");
                        Pump();
                        var thumb = root.RootElement.ByClass("dg-thumb").GetBoundingClientRect();
                        var row = window.Framebuffer!.GetRow((int)((thumb.Y + 7) * profile.Scale));
                        var channel = row[(int)((thumb.X + 7) * profile.Scale) * 4 + 1];
                        Assert.Equal(theme.IsDark, channel < 128);
                        return diagrams;
                    }
                    var thumbnails = WaitForDiagrams([]);
                    if (string.IsNullOrEmpty(output))
                    {
                        theme.Toggle();
                        thumbnails = WaitForDiagrams(thumbnails);
                        theme.Toggle();
                        theme.Toggle();
                        theme.Toggle();
                        WaitForDiagrams(thumbnails);
                        Assert.Equal(profile.Theme, theme.Theme);
                    }
                    break;
                case 37: Click(root.RootElement.ByAriaLabel(vm.T(Lang.MapPane.WBMapDisplay))); break;
                case 38:
                    var heading = root.RootElement.CollectByClass("map-node")
                        .First(node => !node.Classes.Contains("root") && !node.Classes.Contains("content"));
                    Click(heading.ByClass("map-node-button"));
                    break;
                case 39: Click(WaitFor("tb-document")); break;
                case 41: Click(WaitFor("paragraph-text"), PointerButtons.Right, -1); break;
            }
            var control = WaitFor(number switch
            {
                1 => "instant-pane-root", 2 => "editor-pane", 3 => "preview-pane", 4 => "map-viewport",
                5 => "preview-pane", 6 => "map-pane", 7 => "appearance-popup", 8 => "settings-box",
                9 => "type-card", 10 => "deck-item", 11 => "template-window", 12 or 13 => "find-bar",
                14 => "file-flyout", 15 => "view-flyout", 16 => "recent-list", 17 => "export-list", 18 => "encoding-list",
                19 => "dlg-input", 20 => "dlg-msg", 21 => "about-box", 22 => "detail-box", 23 => "err-detail",
                24 or 26 or 27 => "notice-row", 25 => "conflict-load", 28 => "draft-toggle",
                29 => "git-empty-hero", 30 => "change-item", 31 => "git-diff", 32 => "git-image-toolbar",
                33 => "commit-main", 34 => "git-branch-options", 35 => "palette-list", 36 => "dg-thumb-svg",
                37 => "map-settings-pop", 38 => "node-inspector", 39 => "save-details", 40 => "workspace-welcome",
                41 => "block-context-menu", _ => throw new ArgumentOutOfRangeException(nameof(scene))
            });
            for (var frame = 0; frame < 10; frame++) Pump();
            root.FocusManager.ClearFocus();
            for (var frame = 0; frame < 3; frame++) Pump();
            for (var frame = 0; frame < SettleFrames; frame++) Pump();
            Assert.True(control.GetBoundingClientRect().Width > 0, scene);
            Assert.Empty(root.RootElement.CollectByClass("guard-cancel"));
            Assert.Equal(number == 40 ? "" : number == 20 || number == 25 || number == 26 ? sample + "\n" : sample, vm.Markdown);
            Assert.Empty(errors);
            if (number == 16)
            {
                var items = root.RootElement.CollectByClass("recent-path");
                Assert.Equal(3, items.Count);
                Assert.Contains("排版与写作.md", items[0].TextContent);
                Assert.DoesNotContain(directory.Name, items[0].TextContent);
            }
            if (number == 38)
            {
                Assert.True(vm.SelectedChapterStart >= 0);
                Assert.StartsWith("## 出发清单", vm.Markdown[vm.SelectedChapterStart..]);
                Assert.Single(root.RootElement.CollectByClass("chapter-body-input"));
            }
            if (number == 35)
            {
                var titles = root.RootElement.CollectByClass("palette-title");
                Assert.NotEmpty(titles);
                Assert.All(titles, title => Assert.Contains(vm.PaletteQuery, title.TextContent, StringComparison.OrdinalIgnoreCase));
            }
            if (number == 32) Assert.Equal(2, root.RootElement.CollectByClass("git-art").Count);
            profile.AssertLayout(root.RootElement, number);
            if (number == 28) Assert.Contains("昨日写作手记", control.TextContent);
            Assert.Equal(profile.Theme, theme.Theme);
            Assert.Equal((int)(profile.Width * profile.Scale), window.Framebuffer!.Width);
            Assert.Equal((int)(profile.Height * profile.Scale), window.Framebuffer.Height);
            if (!string.IsNullOrWhiteSpace(output))
            {
                Directory.CreateDirectory(output);
                profile.WriteGeometry(root.RootElement, Path.Combine(output, scene + ".png.json"));
                PngCodec.Save(window.Framebuffer!, Path.Combine(output, scene + ".png"));
            }
            if (number is 3 or 5 && profile.Typography == "Simple")
            {
                static int CountBars(Element element) =>
                    (element.GetStyleOverride("border-left-width") == "3px" ? 1 : 0)
                    + element.ElementChildren.Sum(CountBars);
                Assert.Equal(2, CountBars(control));
                if (number == 3 && string.IsNullOrEmpty(output))
                {
                    vm.SetMarkdown(sample.Replace("## 出发清单", "出发清单", StringComparison.Ordinal));
                    Assert.True(SpinWait.SpinUntil(() =>
                    {
                        Pump();
                        return CountBars(control) == 1;
                    }, TimeSpan.FromSeconds(4)));
                    vm.SetTypography("Basic");
                    for (var i = 0; i < 10; i++) Pump();
                    Assert.Equal(0, CountBars(control));
                }
            }
            if (number == 1 && string.IsNullOrEmpty(output))
            {
                var original = control.GetBoundingClientRect();
                foreach (var scale in new[] { 1d, 1.5, 2, 1.25, 1 })
                {
                    window.Resize(window.ClientSize, scale);
                    for (var i = 0; i < 6; i++) Pump();
                    Assert.Equal((int)(profile.Width * scale), window.Framebuffer!.Width);
                    Assert.InRange(Math.Abs(control.GetBoundingClientRect().Width - original.Width), 0, 1);
                    Assert.Equal(sample, vm.Markdown);
                }
                Click(WaitFor("appearance-trigger"));
                foreach (var mode in new[] { "light", "dark", "system", "light" })
                {
                    theme.Set(mode);
                    if (mode == "system") theme.SetSystemDark(true);
                    for (var i = 0; i < 5; i++) Pump();
                    Assert.Equal(mode == "light" ? "light" : "dark", theme.Theme);
                    Assert.NotEmpty(root.RootElement.CollectByClass("appearance-popup"));
                }
                Assert.Empty(errors);
            }
            if (number == 1 && Environment.GetEnvironmentVariable("VEX_GUIDE_ASSETS") is { Length: > 0 } assets)
            {
                Directory.CreateDirectory(assets);
                Click(WaitFor("outline-toggle"));
                WaitFor("outline-row");
                void SaveGuideFrame(string name)
                {
                    for (var frame = 0; frame < 15; frame++) Pump();
                    PngCodec.Save(window.Framebuffer!, Path.Combine(assets, name + ".png"));
                }
                SaveGuideFrame("workspace");
                vm.SetLayout("read");
                vm.SetMarkdown(sample + string.Concat(Enumerable.Repeat("\n\n" + sample, 2)));
                SaveGuideFrame("chapter0");
                foreach (var index in new[] { 4, 8, 0 })
                {
                    Click(root.RootElement.CollectByClass("outline-row")[index]);
                    SaveGuideFrame("chapter" + (index + 1));
                    Assert.Equal(vm.OutlineItems[index].SourceOffset, vm.SelectedChapterStart);
                }
            }
            if (number == 28)
            {
                Click(control);
                Assert.Contains("草稿正文", WaitFor("dlg-preview").TextContent);
                window.TypeKey(PhysicalKey.Escape);
                Pump();
                Assert.Single(drafts.ListDrafts());
                Assert.Equal(sample, vm.Markdown);
            }
            if (number == 25)
            {
                Click(WaitFor("review-toggle"));
                Assert.Equal(2, root.RootElement.CollectByClass("review-versions").Count);
            }
            if (number == 32)
            {
                var split = WaitFor("git-image-cols").GetBoundingClientRect();
                foreach (var mode in new[] { 1, 2, 3 })
                {
                    Click(root.RootElement.CollectByClass("git-image-mode")[mode]);
                    var stage = WaitFor("git-image-stage").GetBoundingClientRect();
                    Assert.InRange(Math.Abs(stage.X - split.X), 0, 1);
                    Assert.InRange(Math.Abs(stage.Y - split.Y), 0, 1);
                    Assert.InRange(Math.Abs(stage.Width - split.Width), 0, 1);
                    Assert.InRange(Math.Abs(stage.Height - split.Height), 0, 1);
                    var layers = root.RootElement.CollectByClass("git-art");
                    Assert.Equal(mode == 3 ? 1 : 2, layers.Count);
                    var first = layers[0].GetBoundingClientRect();
                    Assert.True(first.Width > 0 && first.Height > 0 && first.Left > stage.Left && first.Bottom < stage.Bottom);
                    if (mode != 3)
                    {
                        var second = layers[1].GetBoundingClientRect();
                        Assert.InRange(Math.Abs(first.X - second.X) + Math.Abs(first.Y - second.Y), 0, 2);
                        Assert.InRange(Math.Abs(first.Width - second.Width) + Math.Abs(first.Height - second.Height), 0, 2);
                        Assert.True(WaitFor("git-image-slider").GetBoundingClientRect().Bottom <= profile.Height + 1);
                    }
                }
                Click(root.RootElement.CollectByClass("git-image-mode")[0]);
                Assert.Equal(split, WaitFor("git-image-cols").GetBoundingClientRect());
            }
            if (number == 4)
            {
                var paragraph = root.RootElement.CollectByClass("map-node")
                    .First(node => node.Classes.Contains("content"));
                Click(paragraph.ByClass("map-node-button"));
                var selected = Assert.IsType<WorkbenchViewModel.MapContentSelection>(vm.SelectedMapContent);
                Assert.Equal(selected.Text, WaitFor("map-content-full").TextContent);
                Assert.Empty(root.RootElement.CollectByClass("chapter-actions"));
                Click(WaitFor("inspector-close"));
                Assert.Null(vm.SelectedMapContent);
                var button = root.RootElement.CollectByClass("map-node")
                    .First(node => node.Classes.Contains("content")).ByClass("map-node-button");
                Assert.Contains(button, root.FocusManager.GetTabOrder(root.RootElement));
                button.Focus();
                Pump();
                Assert.Same(button, root.FocusManager.FocusedElement);
                window.TypeKey(PhysicalKey.Enter);
                Pump();
                Assert.Equal(selected, vm.SelectedMapContent);
                Click(WaitFor("inspector-locate"));
                WaitFor("source-editor");
                for (var frame = 0; frame < 8; frame++) Pump();
                Assert.Equal(selected.Start, vm.EditorSelection().StartOffset);
                Assert.Equal(selected.Length, vm.EditorSelection().Length);
                Assert.Equal(sample.Substring(selected.Start, selected.Length), vm.EditorSelection().Text);
                Assert.Equal(sample, vm.Markdown);
                Click(WaitFor("inspector-close"));
                var mapView = WaitFor("map-viewport");
                var last = root.RootElement.CollectByClass("map-node-button").Last();
                mapView.Focus();
                Pump();
                var originalWidth = WaitFor("map-scene").GetBoundingClientRect().Width;
                window.TypeKey(PhysicalKey.Equal, KeyModifiers.Shift);
                Pump();
                Assert.True(WaitFor("map-scene").GetBoundingClientRect().Width > originalWidth);
                window.TypeKey(PhysicalKey.Minus, KeyModifiers.Shift);
                Pump();
                Assert.InRange(Math.Abs(WaitFor("map-scene").GetBoundingClientRect().Width - originalWidth), 0, 1);
                for (var index = 0; index < 12; index++) window.TypeKey(PhysicalKey.ArrowLeft);
                for (var frame = 0; frame < 5; frame++) Pump();
                var bounds = mapView.GetBoundingClientRect();
                Assert.True(last.GetBoundingClientRect().Right > bounds.Right);
                last.Focus();
                for (var frame = 0; frame < 5; frame++) Pump();
                var revealed = last.GetBoundingClientRect();
                Assert.True(revealed.Left >= bounds.Left - 1 && revealed.Right <= bounds.Right + 1
                    && revealed.Top >= bounds.Top - 1 && revealed.Bottom <= bounds.Bottom + 1,
                    $"focused node {revealed}, viewport {bounds}");
                Assert.Equal(sample, vm.Markdown);
                vm.SetMarkdown(string.Empty);
                var prompt = WaitFor("map-empty-return");
                Assert.Empty(root.RootElement.CollectByClass("map-node"));
                Click(prompt);
                WaitFor("instant-pane-root");
                Assert.Equal("instant", vm.Layout);
                Assert.Equal(string.Empty, vm.Markdown);
            }
            if (number == 37)
            {
                var initial = WaitFor("map-scene").GetBoundingClientRect();
                var canvas = WaitFor("map-viewport").GetBoundingClientRect();
                Assert.True(initial.Width >= WaitFor("map-scene").BoundingRect.Width * 0.75f - 1);
                window.TypeKey(PhysicalKey.Escape);
                Pump();
                Click(root.RootElement.CollectByClass("map-reset")[0]);
                var fitted = WaitFor("map-scene").GetBoundingClientRect();
                Assert.True(fitted.Width <= canvas.Width + 1 && fitted.Height <= canvas.Height + 1);
                vm.SetMapDisplay(47, false, false, false);
                Pump();
                var trigger = root.RootElement.ByAriaLabel(vm.T(Lang.MapPane.WBMapDisplay));
                Assert.Contains(vm.T(Lang.MapPane.MapHeadingsOnly), trigger.TextContent);
                Assert.Empty(root.RootElement.CollectByClass("content-legend"));
                Assert.Empty(root.RootElement.CollectByClass("alert-key"));
                Click(trigger);
                var length = HeadlessMapTests.FindNestedInput(WaitFor("map-summary-length"));
                Assert.NotNull(length);
                Assert.Equal("47", length.Value);
                length.Focus();
                Pump();
                window.TypeText("9");
                Pump();
                Assert.Equal(47, vm.MapSummaryLength);
                Assert.NotEqual("47", length.Value);
                WaitFor("map-settings-reset").Focus();
                Pump();
                Assert.Equal("47", length.Value);
                Click(WaitFor("map-settings-reset"));
                Pump();
                Assert.Equal("30", length.Value);
                Assert.Equal((30, true, true, false), (vm.MapSummaryLength, vm.MapShowParagraphs, vm.MapShowLists, vm.MapShowBlocks));
                Assert.False(vm.MapHeadingsOnly);
                Click(root.RootElement.CollectByClass("map-content-toggle")[0]);
                Assert.False(vm.MapShowParagraphs);
                Click(root.RootElement.CollectByClass("map-content-toggle")[1]);
                Assert.True(vm.MapHeadingsOnly);
                Click(root.RootElement.CollectByClass("map-content-toggle")[2]);
                Assert.True(vm.MapShowBlocks);
                Assert.False(vm.MapHeadingsOnly);
                Assert.Single(root.RootElement.CollectByClass("content-legend"));
                Assert.Empty(root.RootElement.CollectByClass("alert-key"));
            }
            if (number == 38)
            {
                var expected = vm.SelectedChapterStart;
                var body = vm.ChapterBody(expected);
                Assert.Contains("带上相机", body);
                var scroller = WaitFor("inspector-content");
                var note = WaitFor("chapter-body-note");
                var footer = WaitFor("inspector-foot");
                if (note.GetBoundingClientRect().Bottom > footer.GetBoundingClientRect().Y + 1)
                {
                    Assert.NotNull(scroller.ScrollController);
                    scroller.ScrollController.ScrollIntoView(note, ScrollAlignment.Nearest);
                    Assert.True(SpinWait.SpinUntil(() =>
                    {
                        Pump();
                        return note.GetBoundingClientRect().Bottom <= footer.GetBoundingClientRect().Y + 1;
                    }, TimeSpan.FromSeconds(1)), $"note={note.GetBoundingClientRect()}, footer={footer.GetBoundingClientRect()}, scroll={scroller.GetBoundingClientRect()}, offset={scroller.ScrollController.OffsetY}");
                }
                Click(WaitFor("inspector-locate"));
                WaitFor("source-editor");
                for (var frame = 0; frame < 8; frame++) Pump();
                Assert.Equal(expected, vm.EditorSelection().StartOffset);
                Assert.Equal(expected, vm.SelectedChapterStart);
                Assert.Equal("出发清单", HeadlessMapTests.FindNestedInput(WaitFor("chapter-title-input"))?.Value);
                var bodyInput = HeadlessMapTests.FindNestedInput(WaitFor("chapter-body-input"));
                Assert.NotNull(bodyInput);
                Assert.Equal(body.ReplaceLineEndings("\n"), bodyInput.Value);
                bodyInput.Focus();
                Pump();
                Click(WaitFor("inspector-locate"));
                Pump();
                Assert.Equal(sample, vm.Markdown);
            }
            if (number == 40)
            {
                Assert.Contains("写下第一个想法", control.TextContent);
                Assert.Single(root.RootElement.CollectByClass("welcome-folder"));
                Assert.Single(root.RootElement.CollectByClass("welcome-open"));
                Click(WaitFor("welcome-new"));
                WaitFor("empty-block");
                Assert.False(vm.IsWelcome);
                Assert.False(vm.IsDirty);
                Assert.Empty(root.RootElement.CollectByClass("workspace-welcome"));
            }
        }
        finally
        {
            TestDirectory.Delete(directory);
        }
    }

    internal static string PrepareRepository(DirectoryInfo directory, int number)
    {
        if (number == 29) return directory.CreateSubdirectory("plain-root").FullName;
        var gitRoot = directory.CreateSubdirectory("vex-notes").FullName;
        Vex.Git.GitService.InitRepository(gitRoot);
        const string authorName = "Dotnet9(dotnet9.com)";
        const string authorEmail = "dotnet9@vex.local";
        using (var seed = new LibGit2Sharp.Repository(gitRoot))
        {
            seed.Config.Set("user.name", authorName);
            seed.Config.Set("user.email", authorEmail);
        }
        foreach (var folder in new[] { "笔记", "assets", "文档", "演示", "数据", "评审", "草稿" })
            Directory.CreateDirectory(Path.Combine(gitRoot, folder));
        var architecture = Path.Combine(gitRoot, "笔记/架构设计.md");
        var reading = Path.Combine(gitRoot, "笔记/阅读视图.md");
        var templates = Path.Combine(gitRoot, "笔记/模板中心调研.md");
        var picture = Path.Combine(gitRoot, "assets/截图.png");
        var fixtures = Path.Combine(AppContext.BaseDirectory, "UiVerification", "Fixtures");
        using var git = new Vex.Git.GitService(gitRoot);
        File.WriteAllText(architecture, "## 架构总览\n\n编辑器采用单文档模型，视图共享状态。\n切换布局时保留当前章节位置与撤销栈。");
        File.WriteAllText(templates, "### 模板格式\n模板携带 YAML 元数据（title/kind/standard）。\n\n另存为模板不展示预览，内容取自当前文档。");
        File.WriteAllText(reading, "## 阅读跟随\n\n阅读跟随抢占正文焦点。");
        File.Copy(Path.Combine(fixtures, "git-old.png"), picture);
        GitSampleFiles.WriteDocuments(gitRoot, false);
        var yesterday = DateTimeOffset.Now.Date.AddDays(-1);
        using (var seed = new LibGit2Sharp.Repository(gitRoot))
        {
            LibGit2Sharp.Commands.Stage(seed, "*");
            var initWhen = yesterday.AddHours(20).AddMinutes(37);
            var initSignature = new LibGit2Sharp.Signature(authorName, authorEmail, initWhen);
            var initCommit = seed.Commit("init: 初始化本地仓库", initSignature, initSignature, new LibGit2Sharp.CommitOptions());
            seed.Tags.Add("v1.0", initCommit);
            File.WriteAllText(reading, "## 阅读跟随\n\n阅读跟随只更新状态，不抢占正文焦点。");
            LibGit2Sharp.Commands.Stage(seed, "笔记/阅读视图.md");
            var docsWhen = yesterday.AddHours(21).AddMinutes(4);
            var docsSignature = new LibGit2Sharp.Signature(authorName, authorEmail, docsWhen);
            seed.Commit("docs: 整理阅读视图的使用说明", docsSignature, docsSignature, new LibGit2Sharp.CommitOptions());
            var archiveWhen = DateTimeOffset.Now.AddDays(-3).DateTime;
            var archiveSignature = new LibGit2Sharp.Signature(authorName, authorEmail, archiveWhen);
            var archiveBlob = seed.ObjectDatabase.CreateBlob(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("归档旧稿")));
            var archiveTree = seed.ObjectDatabase.CreateTree(new LibGit2Sharp.TreeDefinition().Add("归档/旧稿.md", archiveBlob, LibGit2Sharp.Mode.NonExecutableFile));
            var archiveCommit = seed.ObjectDatabase.CreateCommit(archiveSignature, archiveSignature, "archive: 归档旧稿", archiveTree, [], false);
            seed.Branches.Add("archive/旧稿", archiveCommit);
            var releaseWhen = DateTimeOffset.Now.AddDays(-8).DateTime;
            var releaseSignature = new LibGit2Sharp.Signature(authorName, authorEmail, releaseWhen);
            var releaseBlob = seed.ObjectDatabase.CreateBlob(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("release/2.1")));
            var releaseTree = seed.ObjectDatabase.CreateTree(new LibGit2Sharp.TreeDefinition().Add("发布/2.1.md", releaseBlob, LibGit2Sharp.Mode.NonExecutableFile));
            var releaseCommit = seed.ObjectDatabase.CreateCommit(releaseSignature, releaseSignature, "release: 准备 2.1", releaseTree, [], false);
            seed.Branches.Add("release/2.1", releaseCommit);
            seed.Branches.Add("draft/流式渲染", seed.Head.Tip);
        }
        var initial = git.BranchState().Branch;
        if (initial != "main") git.RenameBranch(initial, "main");
        File.Copy(Path.Combine(fixtures, "git-new.png"), picture, overwrite: true);
        File.WriteAllText(architecture, "## 架构总览\n\n编辑器采用单文档模型，四视图共享同一份文档状态。\n视图间通过 IWorkspaceDocumentState 同步光标与选区。\n切换布局时保留当前章节位置与撤销栈。");
        File.WriteAllText(templates, "### 模板格式\n模板 = 纯 Markdown 文件，分组对应子文件夹，无元数据。\n唯一标识 = 分组名 + 模板名，同名覆盖仅限我的模板。\n\n另存为模板不展示预览，内容取自当前文档。");
        GitSampleFiles.WriteDocuments(gitRoot, true);
        File.WriteAllText(Path.Combine(gitRoot, "草稿/待整理.md"), "# 待整理\n- 阅读视图的断行规则\n- 导图摘要长度默认值\n- 模板分组的文件夹语义");
        return gitRoot;
    }
}
