using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AwA.Arc;
using AwAUI;
using AwAUI.Headless;
using AwAUI.Platform;
using AwAUI.Render;
using AwAUI.Text;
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
public sealed class DialogParityGeometryTests : IDisposable
{
    static DialogParityGeometryTests() => Vex.Modules.Workspace.Views.Workbench.TitleBar.WindowsChromeOverride = true;

    private readonly DirectoryInfo _directory;
    private IDisposable? _session;

    public DialogParityGeometryTests()
    {
        _directory = Directory.CreateTempSubdirectory("vex-dialog-geom-");
        ArcTheme.Register();
    }

    public void Dispose()
    {
        _session?.Dispose();
        TestDirectory.Delete(_directory);
    }

    private sealed class Probe(WorkbenchViewModel vm, DocumentTemplates templates) : Application
    {
        public override void OnFrameworkInitializationCompleted()
        {
            ((SingleViewApplicationLifetime)Lifetime!).MainView = new WorkbenchView { Vm = vm, Templates = templates };
        }
    }

    private static WorkbenchViewModel CreateViewModel(string root, AutoSaveDraftService drafts)
    {
        var store = new DocumentStore();
        var files = new FileTreeService(store);
        return new WorkbenchViewModel(
            store,
            files,
            new I18nService(),
            new RecentFilesService(Path.Combine(root, "recent.json")),
            drafts,
            new ThemeService(),
            new WorkspaceRootsService(files),
            new TypographyService(Path.Combine(AppContext.BaseDirectory, "Styles", "typography-themes.json")),
            new AttachmentService());
    }

    private static string Style(Element element, string property)
    {
        var css = element.ComputedStyle;
        if (css is null) return string.Empty;
        var value = css.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)?.GetValue(css);
        return value?.ToString() ?? string.Empty;
    }

    private (UIRoot Root, WorkbenchViewModel Vm, HeadlessWindow Window, HeadlessPlatform Platform, ManualUIClock Clock) Mount(bool withDraft = false, bool welcome = false)
    {
        var drafts = new AutoSaveDraftService(Path.Combine(_directory.FullName, "drafts"));
        if (withDraft)
        {
            drafts.SaveDraftAsync(Path.Combine(_directory.FullName, "昨日写作手记.md"), "# 昨日写作手记\n\n草稿正文。").GetAwaiter().GetResult();
        }
        var platform = new HeadlessPlatform { DefaultScale = 1 };
        var window = (HeadlessWindow)platform.CreateWindow(new WindowOptions { Size = new Size(1440, 900) });
        using var renderer = new SoftwareRenderBackend();
        var clock = new ManualUIClock();
        var fonts = new FontCollection { SystemFonts = SystemFonts.Default };
        UIRoot? root = null;
        var vm = CreateViewModel(_directory.FullName, drafts);
        if (welcome) vm.ShowWelcome();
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
        var templates = new DocumentTemplates(Path.Combine(AppContext.BaseDirectory, "Templates"), Path.Combine(_directory.FullName, "templates"));
        _session = lifetime.Attach(new Probe(vm, templates), []);
        Pump(platform, clock, 10);
        return (root!, vm, window, platform, clock);
    }

    private static void Pump(HeadlessPlatform platform, ManualUIClock clock, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            clock.Advance(platform.FrameInterval);
            platform.RunFrame();
        }
    }

    private static void OpenSampleDocument(WorkbenchViewModel vm, HeadlessPlatform platform, ManualUIClock clock, UIRoot root)
    {
        var path = Path.Combine(vm.RecentPaths.Count > 0 ? Path.GetDirectoryName(vm.RecentPaths[0])! : Directory.CreateTempSubdirectory("vex-dialog-geom-src-").FullName, "排版与写作.md");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "正文");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();
        Pump(platform, clock, 6);
    }

    [Fact]
    public void GitChooserAndTablePreviewClosesMatchDialogChrome()
    {
        var repoRoot = Path.Combine(_directory.FullName, "选择器仓库");
        Directory.CreateDirectory(repoRoot);
        Vex.Git.GitService.InitRepository(repoRoot);
        using (var repo = new LibGit2Sharp.Repository(repoRoot))
        {
            repo.Config.Set("user.name", "维刻测试");
            repo.Config.Set("user.email", "test@vex.local");
        }
        File.WriteAllText(Path.Combine(repoRoot, "基线.md"), "# 基线\n");
        using (var git = new Vex.Git.GitService(repoRoot))
        {
            git.CommitPaths([Path.Combine(repoRoot, "基线.md")], "基线提交");
        }

        var (root, vm, window, platform, clock) = Mount();
        vm.OpenFolder(repoRoot);
        vm.ToggleGit();
        Pump(platform, clock, 10);
        Click(root, window, "git-branch");
        Pump(platform, clock, 10);
        Click(root, window, "git-new-branch");
        Pump(platform, clock, 10);
        var chooserClose = Assert.Single(root.RootElement.CollectByClass("git-chooser-close"));
        Assert.Equal(46, chooserClose.GetBoundingClientRect().Width);
        Assert.Equal(32, chooserClose.GetBoundingClientRect().Height);
        Assert.Equal("8px", Style(chooserClose, "BorderTopLeftRadius"));
        Assert.Equal("rgba(0, 0, 0, 0)", Style(chooserClose, "BackgroundColor"));
        var chooserIcon = Assert.Single(root.RootElement.CollectByClass("git-chooser-close-icon"));
        Assert.Equal(14, chooserIcon.GetBoundingClientRect().Width);

        var tablePath = Path.Combine(_directory.FullName, "表格文档.md");
        File.WriteAllText(tablePath, "| 时间 | 地点 |\n| --- | --- |\n| 09:00 | 人民公园 |\n");
        vm.ToggleGit();
        vm.OpenPathAsync(tablePath).GetAwaiter().GetResult();
        Pump(platform, clock, 6);
        vm.SetLayout("read");
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(platform, clock, 2);
            return root.RootElement.CollectByClass("show-table").Count > 0;
        }, TimeSpan.FromSeconds(7)), "missing show-table");
        Click(root, window, "show-table");
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(platform, clock, 2);
            return root.RootElement.CollectByClass("reader-table-dialog").Count > 0;
        }, TimeSpan.FromSeconds(7)), "missing reader-table-dialog");
        var dialog = Assert.Single(root.RootElement.CollectByClass("reader-table-dialog"));
        var titlebar = Assert.Single(dialog.CollectByClass("dlg-titlebar"));
        Assert.Equal(36, titlebar.GetBoundingClientRect().Height);
        var close = Assert.Single(dialog.CollectByClass("dlg-close"));
        Assert.Equal(46, close.GetBoundingClientRect().Width);
        Assert.Equal(32, close.GetBoundingClientRect().Height);
        Assert.Equal("8px", Style(close, "BorderTopLeftRadius"));
        Assert.Equal("rgba(0, 0, 0, 0)", Style(close, "BackgroundColor"));
        Assert.Equal(14, Assert.Single(dialog.CollectByClass("dlg-close-icon")).GetBoundingClientRect().Width);
    }

    private static void Click(UIRoot root, HeadlessWindow window, string className)
    {
        var element = root.RootElement.ByClass(className);
        var rect = element.GetBoundingClientRect();
        var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private sealed class ForbiddenHandler : System.Net.Http.HttpMessageHandler
    {
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Forbidden));
    }

    [Fact]
    public void UpdateOverlayCaptionButtonsMatchDialogChrome()
    {
        var (root, vm, _, platform, clock) = Mount();
        Vex.Modules.Help.Services.UpdateCheckService.SharedCheckTransport = new ForbiddenHandler();
        Vex.Modules.Help.Services.UpdateCheckService.ResetSharedCheckCache();
        try
        {
            vm.RunCommand("help.check-update");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                Pump(platform, clock, 2);
                return root.RootElement.CollectByClass("update-window").Count > 0;
            }, TimeSpan.FromSeconds(7)), "missing update overlay");
            var window = Assert.Single(root.RootElement.CollectByClass("update-window"));
            var titlebar = Assert.Single(window.CollectByClass("update-titlebar"));
            Assert.Equal(36, titlebar.GetBoundingClientRect().Height);
            var caption = Assert.Single(window.CollectByClass("update-caption-btn"));
            Assert.Contains("close", caption.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
            Assert.Equal(46, caption.GetBoundingClientRect().Width);
            Assert.Equal(32, caption.GetBoundingClientRect().Height);
            Assert.Equal("8px", Style(caption, "BorderTopLeftRadius"));
            Assert.Equal("rgba(0, 0, 0, 0)", Style(caption, "BackgroundColor"));
            Assert.Equal(14, caption.CollectByClass("update-caption-icon")[0].GetBoundingClientRect().Width);
        }
        finally
        {
            Vex.Modules.Help.Services.UpdateCheckService.SharedCheckTransport = null;
            Vex.Modules.Help.Services.UpdateCheckService.ResetSharedCheckCache();
        }
    }

    [Fact]
    public void OverlayCloseButtonsComputeTransparentChromeWithoutPill()
    {
        var (root, vm, window, platform, clock) = Mount();
        vm.ThemeService.SetPalette("indigo");
        vm.ThemeService.Set("light");
        Pump(platform, clock, 4);
        OpenHeadingDocument(vm, platform, clock, root);

        vm.RunCommand("help.about");
        Pump(platform, clock, 10);
        WaitFor(root, platform, clock, "about-box");
        var aboutClose = Assert.Single(root.RootElement.CollectByClass("about-close"));
        Assert.Equal(46, aboutClose.GetBoundingClientRect().Width);
        Assert.Equal(32, aboutClose.GetBoundingClientRect().Height);
        Assert.Equal("8px", Style(aboutClose, "BorderTopLeftRadius"));
        Assert.Equal("None", Style(aboutClose, "BorderTopStyle"));
        Assert.Equal("0px", Style(aboutClose, "PaddingLeft"));
        var frame = window.Framebuffer;
        Assert.NotNull(frame);
        var buttonRect = aboutClose.GetBoundingClientRect();
        var pixel = frame.GetPixel((int)buttonRect.X + 8, (int)(buttonRect.Y + buttonRect.Height / 2));
        Assert.True(Math.Abs(pixel.R * 255f - 242f) <= 2f && Math.Abs(pixel.G * 255f - 242f) <= 2f && Math.Abs(pixel.B * 255f - 242f) <= 2f,
            "about-close renders pill background " + pixel + ", expected transparent over panel 242,242,242");
        Assert.Equal(46, aboutClose.GetBoundingClientRect().Width);
        Assert.Equal(32, aboutClose.GetBoundingClientRect().Height);
        Click(root, window, "about-close");
        WaitForAbsent(root, platform, clock, "about-box");

        vm.RunCommand("file.templates");
        Pump(platform, clock, 10);
        WaitFor(root, platform, clock, "template-window");
        var templateClose = Assert.Single(root.RootElement.CollectByClass("template-close"));
        Assert.Equal("8px", Style(templateClose, "BorderTopLeftRadius"));
        Assert.Equal("None", Style(templateClose, "BorderTopStyle"));
        Assert.Equal(46, templateClose.GetBoundingClientRect().Width);
        Assert.Equal(32, templateClose.GetBoundingClientRect().Height);
        Click(root, window, "template-close");
        WaitForAbsent(root, platform, clock, "template-window");

        vm.OpenFind(false);
        Pump(platform, clock, 10);
        WaitFor(root, platform, clock, "find-bar");
        var findClose = Assert.Single(root.RootElement.CollectByClass("find-close"));
        Assert.Equal("3px", Style(findClose, "BorderTopLeftRadius"));
        Assert.Equal("None", Style(findClose, "BorderTopStyle"));
        Assert.Equal(32, findClose.GetBoundingClientRect().Width);
        Assert.Equal(31, findClose.GetBoundingClientRect().Height);
        var findMode = Assert.Single(root.RootElement.CollectByClass("find-mode"));
        Assert.Equal(118, findMode.GetBoundingClientRect().Width);
        var findOption = Assert.Single(root.RootElement.CollectByClass("find-case"));
        Assert.Equal(29, findOption.GetBoundingClientRect().Width);
        Assert.Equal(22, findOption.GetBoundingClientRect().Height);
        Assert.Equal("Solid", Style(findOption, "BorderTopStyle"));
        Click(root, window, "find-close");
        WaitForAbsent(root, platform, clock, "find-bar");

        vm.StartGuide();
        Pump(platform, clock, 10);
        WaitFor(root, platform, clock, "guide-card");
        var guideClose = Assert.Single(root.RootElement.CollectByClass("guide-close"));
        Assert.Equal("4px", Style(guideClose, "BorderTopLeftRadius"));
        Assert.Equal("None", Style(guideClose, "BorderTopStyle"));
        Assert.Equal("3px", Style(guideClose, "PaddingLeft"));
        vm.ExitGuide();
        WaitForAbsent(root, platform, clock, "guide-card");

        vm.NotifySaveFailure(Path.Combine(_directory.FullName, "通知文档.md"));
        Pump(platform, clock, 10);
        WaitFor(root, platform, clock, "notice-row");
        var noticeX = Assert.Single(root.RootElement.CollectByClass("notice-x"));
        Assert.Equal("6px", Style(noticeX, "BorderTopLeftRadius"));
        Assert.Equal("None", Style(noticeX, "BorderTopStyle"));
        Assert.Equal("0px", Style(noticeX, "PaddingLeft"));
        Assert.StartsWith("14", Style(noticeX, "FontSize"));
        Assert.Equal(26, noticeX.GetBoundingClientRect().Width);
        Assert.Equal(26, noticeX.GetBoundingClientRect().Height);
        vm.ClearSaveFailure();
        WaitForAbsent(root, platform, clock, "notice-row");

        vm.StartPresentation();
        Pump(platform, clock, 10);
        WaitFor(root, platform, clock, "deck-exit");
        var deckExit = Assert.Single(root.RootElement.CollectByClass("deck-exit"));
        Assert.Equal("4px", Style(deckExit, "BorderTopLeftRadius"));
        Assert.Equal("None", Style(deckExit, "BorderTopStyle"));
        Assert.Equal("8px", Style(deckExit, "PaddingLeft"));
        Assert.Equal(26, deckExit.GetBoundingClientRect().Height);
        Click(root, window, "deck-exit");
        WaitForAbsent(root, platform, clock, "deck-exit");
    }

    [Fact]
    public void CloseButtonRulesKeepRootAncestorSpecificity()
    {
        Assert.True(TryFindRepoRoot(out var repo), "repository root not found");
        static string ReadViewStyles(string viewsDir, string fileBase)
        {
            var css = File.ReadAllText(Path.Combine(viewsDir, fileBase + ".awaui"));
            var scoped = Path.Combine(viewsDir, fileBase + ".awaui.css");
            if (File.Exists(scoped)) css += "\n" + File.ReadAllText(scoped);
            var global = Path.Combine(viewsDir, fileBase + ".awaui.global.css");
            if (File.Exists(global)) css += "\n" + File.ReadAllText(global);
            return css;
        }
        var views = Path.Combine(repo, "src", "Vex", "Modules", "Workspace", "Views", "Workbench");
        var about = ReadViewStyles(views, "AboutPane");
        Assert.Contains(".about-root .about-titlebar .about-close {", about);
        Assert.Contains(".about-root .about-titlebar .about-close:hover", about);
        var templates = ReadViewStyles(views, "TemplateCenter");
        Assert.Contains(".template-window .template-header .template-close {", templates);
        Assert.Contains(".template-window .template-header .template-close:hover", templates);
        var guide = ReadViewStyles(views, "GuideBar");
        Assert.Contains(".guide-card .guide-meta .guide-close {", guide);
        Assert.Contains(".guide-card .guide-meta .guide-close:hover", guide);
        var find = ReadViewStyles(views, "FindBar");
        Assert.Contains(".main-column .find-bar .aw-button {", find);
        Assert.Contains(".main-column .find-bar .aw-button:hover", find);
        Assert.Contains(".main-column .find-bar .find-option {", find);
        var deck = ReadViewStyles(views, "PresentationBar");
        Assert.Contains(".ws-frame .deck .deck-exit", deck);
        Assert.Contains(".ws-frame .deck .deck-mode:hover", deck);
        var workbench = ReadViewStyles(views, "WorkbenchView");
        Assert.Contains(".ws-root .notice-row .notice-x {", workbench);
        Assert.DoesNotContain(".notice-x {", workbench.Replace(".ws-root .notice-row .notice-x {", string.Empty, StringComparison.Ordinal));
    }

    private static Element WaitFor(UIRoot root, HeadlessPlatform platform, ManualUIClock clock, string className)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(platform, clock, 2);
            return root.RootElement.CollectByClass(className).Count > 0;
        }, TimeSpan.FromSeconds(7)), "missing " + className);
        return root.RootElement.ByClass(className);
    }

    private static void WaitForAbsent(UIRoot root, HeadlessPlatform platform, ManualUIClock clock, string className)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Pump(platform, clock, 2);
            return root.RootElement.CollectByClass(className).Count == 0;
        }, TimeSpan.FromSeconds(7)), "lingering " + className);
    }

    private static void OpenHeadingDocument(WorkbenchViewModel vm, HeadlessPlatform platform, ManualUIClock clock, UIRoot root)
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("vex-dialog-geom-doc-").FullName, "演示文档.md");
        File.WriteAllText(path, "# 第一主题\n\n正文段落。\n\n# 第二主题\n\n更多正文。\n");
        vm.OpenPathAsync(path).GetAwaiter().GetResult();
        Pump(platform, clock, 6);
    }

    private static bool TryFindRepoRoot(out string repo)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent;
        }
        repo = directory?.FullName ?? string.Empty;
        return directory is not null;
    }

    [Fact]
    public void RenameDialogMatchesPrototypeChrome()
    {
        var (root, vm, _, platform, clock) = Mount();
        OpenSampleDocument(vm, platform, clock, root);

        vm.RunCommand("file.rename");
        Pump(platform, clock, 6);

        var overlay = Assert.Single(root.RootElement.CollectByClass("overlay-layer"));
        Assert.Equal(34, overlay.GetBoundingClientRect().Y);
        var dialog = Assert.Single(root.RootElement.CollectByClass("app-dialog"));
        Assert.Equal(480, dialog.GetBoundingClientRect().Width);
        var titlebar = Assert.Single(root.RootElement.CollectByClass("dlg-titlebar"));
        Assert.Equal(36, titlebar.GetBoundingClientRect().Height);
        var close = Assert.Single(root.RootElement.CollectByClass("dlg-close"));
        Assert.Equal(46, close.GetBoundingClientRect().Width);
        Assert.Equal(32, close.GetBoundingClientRect().Height);
        Assert.Equal("8px", Style(close, "BorderTopLeftRadius"));
        var input = Assert.Single(root.RootElement.CollectByClass("dlg-input"));
        Assert.Equal("999px", Style(input, "BorderTopLeftRadius"));
        Assert.Contains("Cascadia", Style(input, "FontFamily"), StringComparison.Ordinal);

        var buttons = root.RootElement.CollectByClass("dlg-btn").ToList();
        Assert.Equal(2, buttons.Count);
        Assert.Equal("400", Style(buttons[0], "FontWeight"));
        Assert.Equal("600", Style(buttons[1], "FontWeight"));
        Assert.True(buttons[0].GetBoundingClientRect().Width < buttons[1].GetBoundingClientRect().Width, "primary button should be wider for 重命名");

        var actionsRect = buttons[0].GetBoundingClientRect();
        var dialogRect = dialog.GetBoundingClientRect();
        Assert.True(Math.Abs(dialogRect.Bottom - actionsRect.Bottom - 22) <= 1, $"actions bottom padding {dialogRect.Bottom - actionsRect.Bottom}");
    }

    [Fact]
    public void DeleteDialogUsesMiniWindowChromeWithoutIcon()
    {
        var (root, vm, _, platform, clock) = Mount();
        OpenSampleDocument(vm, platform, clock, root);

        vm.RunCommand("file.delete");
        Pump(platform, clock, 6);

        var dialog = Assert.Single(root.RootElement.CollectByClass("app-dialog"));
        Assert.Contains("dlg-window", dialog.GetAttribute("class") ?? string.Empty, StringComparison.Ordinal);
        var warn = Assert.Single(root.RootElement.CollectByClass("dlg-title-warn"));
        Assert.Empty(warn.ElementChildren);
        Assert.DoesNotContain("删除确认", warn.TextContent, StringComparison.Ordinal);
        Assert.Contains(vm.T(Lang.WorkbenchView.DeleteTargetFormat).Split('「')[0], warn.TextContent, StringComparison.Ordinal);
        var buttons = root.RootElement.CollectByClass("dlg-btn").ToList();
        Assert.Equal(2, buttons.Count);
        Assert.Equal("400", Style(buttons[0], "FontWeight"));
        Assert.Equal("400", Style(buttons[1], "FontWeight"));
        Assert.Equal("999px", Style(buttons[1], "BorderTopLeftRadius"));
    }

    [Fact]
    public void DraftsNoticeUsesFlexStartRowWithPrimaryAction()
    {
        var (root, vm, _, platform, clock) = Mount(withDraft: true);

        var notice = root.RootElement.CollectByClass("notice-row").FirstOrDefault();
        Assert.NotNull(notice);
        Assert.Contains("flexstart", Style(notice!, "AlignItems").Replace(" ", string.Empty, StringComparison.Ordinal).ToLowerInvariant(), StringComparison.Ordinal);
        Assert.Equal(63, notice!.GetBoundingClientRect().Height);
        var primary = Assert.Single(root.RootElement.CollectByClass("notice-act"), node => (node.GetAttribute("class") ?? string.Empty).Contains("primary", StringComparison.Ordinal));
        Assert.Equal("600", Style(primary, "FontWeight"));
        var hint = Assert.Single(root.RootElement.CollectByClass("notice-hint"));
        Assert.StartsWith("12", Style(hint, "FontSize"));
        Assert.StartsWith("20.8", Style(hint, "LineHeight"));
    }

    [Fact]
    public void WelcomeEmptyStateMatchesPrototypeActions()
    {
        var (root, vm, _, platform, clock) = Mount(welcome: true);
        Assert.True(vm.IsWelcome);

        var welcome = Assert.Single(root.RootElement.CollectByClass("workspace-welcome"));
        var actions = Assert.Single(root.RootElement.CollectByClass("welcome-actions"));
        var actionsRect = actions.GetBoundingClientRect();
        var buttons = root.RootElement.CollectByClass("dlg-btn")
            .Where(node => node.GetBoundingClientRect().Left >= actionsRect.Left - 1 && node.GetBoundingClientRect().Right <= actionsRect.Right + 1)
            .ToList();
        Assert.Equal(3, buttons.Count);
        Assert.All(buttons, button => Assert.Equal(34, button.GetBoundingClientRect().Height));
        Assert.Equal(34, buttons.Single(button => (button.GetAttribute("class") ?? string.Empty).Contains("primary", StringComparison.Ordinal)).GetBoundingClientRect().Height);
        Assert.Single(root.RootElement.CollectByClass("welcome-small"));
        var heading = Assert.Single(root.RootElement.CollectByClass("welcome-heading"));
        Assert.Equal("1.6", Style(heading, "LineHeight"));
        var notes = root.RootElement.CollectByClass("welcome-note").ToList();
        Assert.Equal(2, notes.Count);
        Assert.All(notes, note =>
        {
            Assert.StartsWith("1.75", Style(note, "LineHeight"));
            Assert.StartsWith("422", Style(note, "MaxWidth").Split('.')[0]);
        });
    }

    [Fact]
    public void ExportErrorDialogUsesFormatWordTitleAndDetailBox()
    {
        var (root, vm, _, platform, clock) = Mount();
        OpenSampleDocument(vm, platform, clock, root);
        var target = Path.Combine(_directory.FullName, "Vex-指南.pdf");
        File.WriteAllText(target, "locked");
        File.SetAttributes(target, FileAttributes.ReadOnly);
        platform.HeadlessStorageProvider.EnqueueSaveFile(HeadlessStorageFile.FromTempPath(target));
        vm.RunCommand("file.export-pdf");
        var deadline = Environment.TickCount64 + 15000;
        while (root.RootElement.CollectByClass("detail-box").Count == 0 && Environment.TickCount64 < deadline) Pump(platform, clock, 4);
        Assert.NotEmpty(root.RootElement.CollectByClass("detail-box"));

        var dialog = Assert.Single(root.RootElement.CollectByClass("app-dialog"));
        var title = root.RootElement.CollectByClass("dlg-title").First();
        Assert.Contains(string.Format(vm.T(Lang.WorkbenchView.ExportFailedTitleFormat), "PDF"), title.TextContent, StringComparison.Ordinal);
        var message = Assert.Single(root.RootElement.CollectByClass("dlg-msg"));
        Assert.Contains(string.Format(vm.T(Lang.WorkbenchView.ExportFailedMessageFormat), "Vex-指南.pdf"), message.TextContent, StringComparison.Ordinal);
        Assert.Equal(480, dialog.GetBoundingClientRect().Width);
        var toggle = Assert.Single(root.RootElement.CollectByClass("toggle-label"));
        Assert.StartsWith("11", Style(toggle, "FontSize"));
        Assert.Equal("600", Style(toggle, "FontWeight"));
        File.SetAttributes(target, FileAttributes.Normal);
    }

    [Fact]
    public void SettingsDialogMatchesPrototypeChrome()
    {
        var (root, vm, window, platform, clock) = Mount();
        OpenSampleDocument(vm, platform, clock, root);

        vm.RunCommand("tools.settings");
        Pump(platform, clock, 6);

        var head = Assert.Single(root.RootElement.CollectByClass("settings-head"));
        Assert.Equal(36, head.GetBoundingClientRect().Height);
        var close = Assert.Single(root.RootElement.CollectByClass("settings-close"));
        Assert.Equal(46, close.GetBoundingClientRect().Width);
        Assert.Equal(32, close.GetBoundingClientRect().Height);
        Assert.Equal("0px", Style(close, "BorderTopLeftRadius"));
        Assert.Equal("400", Style(close, "FontWeight"));
        var icon = Assert.Single(root.RootElement.CollectByClass("settings-close-icon"));
        Assert.Equal(14, icon.GetBoundingClientRect().Width);
        Assert.Equal(14, icon.GetBoundingClientRect().Height);
        var tabs = Assert.Single(root.RootElement.CollectByClass("settings-tabs"));
        Assert.Equal(148, tabs.GetBoundingClientRect().Width);
        var tab = root.RootElement.CollectByClass("pref-tab").First();
        Assert.Equal(40, tab.GetBoundingClientRect().Height);
        var childRow = root.RootElement.CollectByClass("pref-row").First(node => (node.GetAttribute("class") ?? string.Empty).Contains("pref-child", StringComparison.Ordinal));
        Assert.Equal("4px", Style(childRow, "PaddingLeft"));
        var group = root.RootElement.CollectByClass("pref-group").First(node => (node.GetAttribute("class") ?? string.Empty).Contains("wide", StringComparison.Ordinal));
        Assert.Equal(34, group.GetBoundingClientRect().Height);
        var toggle = root.RootElement.CollectByClass("pref-switch").First();
        Assert.Equal(34, toggle.GetBoundingClientRect().Width);
        Assert.Equal(20, toggle.GetBoundingClientRect().Height);
        var knob = root.RootElement.CollectByClass("switch-knob").First();
        Assert.Equal(14, knob.GetBoundingClientRect().Width);
        Assert.Equal(14, knob.GetBoundingClientRect().Height);
    }

    [Fact]
    public void CaptureSettingsSectionShots()
    {
        var directory = Environment.GetEnvironmentVariable("VEX_SETTINGS_SHOT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        var (root, vm, window, platform, clock) = Mount();
        OpenSampleDocument(vm, platform, clock, root);

        vm.ThemeService.Set(Environment.GetEnvironmentVariable("VEX_SETTINGS_THEME") ?? "light");
        Pump(platform, clock, 4);
        vm.RunCommand("tools.settings");
        Pump(platform, clock, 8);
        var tabs = root.RootElement.CollectByClass("pref-tab").ToList();
        for (var section = 0; section < tabs.Count; section++)
        {
            if (section > 0)
            {
                ClickCenter(window, tabs[section]);
                Pump(platform, clock, 8);
            }
            SaveShot(window, directory, "s" + section);
            if (section == 6) CaptureMcpSubTabs(vm, root, window, directory, platform, clock);
        }
    }

    private static void CaptureMcpSubTabs(WorkbenchViewModel vm, UIRoot root, HeadlessWindow window, string directory, HeadlessPlatform platform, ManualUIClock clock)
    {
        void Pick(string label, string suffix)
        {
            var expected = vm.T(label);
            var target = root.RootElement.CollectByClass("pref-choice").FirstOrDefault(node => node.TextContent == expected)
                ?? root.RootElement.CollectByClass("pref-tab").First(node => node.TextContent == expected);
            ClickCenter(window, target);
            Pump(platform, clock, 8);
            SaveShot(window, directory, suffix);
        }
        Pick(Lang.SettingsPane.PrefMcpClients, "s6-clients-http");
        Pick(Lang.SettingsPane.McpStdioBridge, "s6-clients-stdio");
        Pick(Lang.SettingsPane.McpTabAudit, "s6-audit");
        Pick(Lang.SettingsPane.PrefMcpServer, "s6-server-again");
    }

    private static void ClickCenter(HeadlessWindow window, Element element)
    {
        var rect = element.GetBoundingClientRect();
        var point = new AwAUI.Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Down, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.Left, KeyModifiers.None, TimeSpan.Zero));
        window.SendPointer(new RawPointerEvent(RawPointerEventType.Up, PointerType.Mouse, 1, point, PointerButtons.Left, PointerButtons.None, KeyModifiers.None, TimeSpan.Zero));
    }

    private static void SaveShot(HeadlessWindow window, string directory, string name)
    {
        if (window.Framebuffer is { } frame)
        {
            AwAUI.Imaging.PngCodec.Save(frame, Path.Combine(directory, name + ".png"));
        }
    }
}
