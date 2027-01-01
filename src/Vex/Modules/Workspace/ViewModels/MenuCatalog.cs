using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AwAUI.Platform;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.ViewModels;

public sealed record NativeMenuSource(
    Func<string, string> T,
    WritingPreferences Writing,
    IReadOnlyList<string> RecentPaths,
    Action<string> OpenRecent,
    Action<string> RunCommand,
    Func<Task> GitPush,
    Func<Task> GitPull)
{
    internal static NativeMenuSource From(WorkbenchViewModel vm, Action<string> openRecent) => new(
        vm.T,
        vm.Writing,
        vm.RecentPaths,
        openRecent,
        vm.RunCommand,
        () => vm.Git.PushAsync(),
        () => vm.Git.PullAsync());
}

internal sealed record NativeMenuCatalog(
    NativeMenu Menu,
    NativeMenuItem LineNumbers,
    NativeMenuItem WordCount,
    NativeMenuItem Watermark,
    NativeMenuItem Recent);

public static class MenuCatalog
{
    public static NativeMenu Build(WorkbenchViewModel vm, Action<string> openRecent) =>
        new NativeMenuRefresher(vm, openRecent).Attach();

    internal static NativeMenuCatalog BuildMenu(NativeMenuSource source)
    {
        var menu = new NativeMenu();
        menu.Items.Add(Menu(source.T(Lang.MenuBar.About),
        [
            new NativeMenuItem(source.T(Lang.MenuBar.About)) { Role = NativeMenuItemRole.About },
            new NativeMenuItem(source.T(Lang.MenuBar.Settings), () => source.RunCommand("tools.settings"))
            {
                Role = NativeMenuItemRole.Preferences,
                Gesture = "Meta+,",
            },
            new NativeMenuItem(source.T(Lang.MenuBar.Services)) { Role = NativeMenuItemRole.Services },
            new NativeMenuItem(source.T(Lang.MenuBar.Hide)) { Role = NativeMenuItemRole.Hide },
            new NativeMenuItem(source.T(Lang.MenuBar.HideOthers)) { Role = NativeMenuItemRole.HideOthers },
            new NativeMenuItem(source.T(Lang.MenuBar.ShowAll)) { Role = NativeMenuItemRole.ShowAll },
            new NativeMenuItem(source.T(Lang.MenuBar.Quit)) { Role = NativeMenuItemRole.Quit, Gesture = "Meta+Q" },
        ]));
        var recent = Menu(source.T(Lang.TitleBar.OpenRecent), RecentItems(source));
        menu.Items.Add(Menu(source.T(Lang.WorkbenchViewModel.MenuFile),
        [
            Cmd(source, source.T(Lang.FileTreeView.WorkbenchNew), "file.new", "Meta+N"),
            Cmd(source, source.T(Lang.TitleBar.TemplateFromNewMenu), "file.templates"),
            Cmd(source, source.T(Lang.TitleBar.MenuNewWindow), "file.new-window", "Meta+Shift+N"),
            Sep(),
            Cmd(source, source.T(Lang.FileTreeView.OpenFile), "file.open", "Meta+O"),
            Cmd(source, source.T(Lang.FileTreeView.OpenFolder), "file.open-folder"),
            Cmd(source, source.T(Lang.TitleBar.AddFolderToWorkspace), "file.add-folder"),
            Cmd(source, source.T(Lang.TitleBar.MenuDemoDocument), "file.open-samples"),
            Cmd(source, source.T(Lang.CommandPalette.QuickOpen), "file.quick-open", "Meta+P"),
            Sep(),
            Cmd(source, source.T(Lang.TitleBar.WorkbenchSave), "file.save", "Meta+S"),
            Cmd(source, source.T(Lang.WorkbenchView.WorkbenchSaveAs), "file.save-as", "Meta+Shift+S"),
            Cmd(source, source.T(Lang.FileTreeView.TemplateSaveAsMenu), "file.save-template"),
            Cmd(source, source.T(Lang.WorkbenchView.MenuDocumentHistory), "file.history"),
            Sub(source.T(Lang.MenuBar.Export),
            [
                Cmd(source, source.T(Lang.SettingsPane.WorkbenchExportMd), "file.export-md"),
                Cmd(source, source.T(Lang.SettingsPane.WorkbenchExportHtml), "file.export-html"),
                Cmd(source, source.T(Lang.TitleBar.ExportPdf), "file.export-pdf"),
                Cmd(source, source.T(Lang.TitleBar.MenuExportPng), "file.export-png"),
                Cmd(source, source.T(Lang.TitleBar.MenuExportWord), "file.export-docx"),
                Cmd(source, source.T(Lang.TitleBar.MenuExportPptx), "file.export-pptx"),
            ]),
            Sub(source.T(Lang.MenuBar.CopyTo),
            [
                Cmd(source, source.T(Lang.TitleBar.CopyToWechat), "file.copy-wechat"),
                Cmd(source, source.T(Lang.TitleBar.CopyToZhihu), "file.copy-zhihu"),
                Cmd(source, source.T(Lang.TitleBar.CopyToJuejin), "file.copy-juejin"),
            ]),
            Sub(source.T(Lang.TitleBar.MenuImport),
            [
                Cmd(source, source.T(Lang.WorkbenchView.MenuImportHtml), "file.import-html"),
                Cmd(source, source.T(Lang.WorkbenchView.MenuImportWord), "file.import-word"),
                Cmd(source, source.T(Lang.WorkbenchView.MenuImportPdf), "file.import-pdf"),
            ]),
            Sep(),
            Cmd(source, source.T(Lang.WorkbenchViewModel.Print), "file.print", "Meta+Shift+P"),
            recent,
            Cmd(source, source.T(Lang.TitleBar.ClearRecent), "file.clear-recent"),
            Sep(),
            Cmd(source, source.T(Lang.TitleBar.MenuOpenFileLocation), "file.open-location"),
            Cmd(source, source.T(Lang.FileTreeView.Rename), "file.rename"),
            Sep(),
            Cmd(source, source.T(Lang.FileTreeView.MenuDeleteDocument), "file.delete"),
            Cmd(source, source.T(Lang.TitleBar.MenuRemoveFromWorkspace), "file.remove-root"),
            Sep(),
            Cmd(source, source.T(Lang.TitleBar.MenuCloseDocument), "file.close", "Meta+W"),
        ]));
        menu.Items.Add(Menu(source.T(Lang.MenuBar.MenuEdit),
        [
            Cmd(source, source.T(Lang.MenuBar.Undo), "edit.undo", "Meta+Z"),
            Cmd(source, source.T(Lang.MenuBar.Redo), "edit.redo", "Meta+Shift+Z"),
            Sep(),
            Cmd(source, source.T(Lang.MenuBar.Cut), "edit.cut", "Meta+X"),
            Cmd(source, source.T(Lang.MenuBar.Copy), "edit.copy", "Meta+C"),
            Cmd(source, source.T(Lang.MenuBar.Paste), "edit.paste", "Meta+V"),
            Cmd(source, source.T(Lang.MenuBar.SelectAll), "edit.selectall", "Meta+A"),
        ]));
        var lineNumbers = Check(source, source.T(Lang.TitleBar.ShowLineNumbers), "view.lines", source.Writing.LineNumbers);
        var wordCount = Check(source, source.T(Lang.TitleBar.MenuShowWordCount), "view.word-count", source.Writing.ShowCount);
        var watermark = Check(source, source.T(Lang.TitleBar.MenuWatermark), "view.watermark", source.Writing.ShowWatermark);
        menu.Items.Add(Menu(source.T(Lang.WorkbenchViewModel.MenuView),
        [
            lineNumbers,
            wordCount,
            watermark,
            Cmd(source, source.T(Lang.TitleBar.MenuInterfaceMotion), "view.motion"),
            Cmd(source, source.T(Lang.TitleBar.MenuAutoPair), "view.autopair"),
            Sep(),
            Cmd(source, source.T(Lang.TitleBar.WorkbenchFind), "view.find", "Meta+F"),
            Cmd(source, source.T(Lang.FindBar.FindBarReplace), "view.replace", "Meta+H"),
            Cmd(source, source.T(Lang.WorkbenchView.GotoLine), "view.goto-line", "Meta+G"),
            Cmd(source, source.T(Lang.TitleBar.RefreshPreview), "view.refresh-preview"),
            Cmd(source, source.T(Lang.TitleBar.PreviewPaneTitle), "view.preview-toggle"),
            Cmd(source, source.T(Lang.WorkbenchView.WSLayout), "view.layout-cycle"),
            Sep(),
            Cmd(source, source.T(Lang.WorkbenchView.PresentationStart), "view.present", "F6"),
            Cmd(source, source.T(Lang.TitleBar.WBFocusMode), "view.focus", "F8"),
            Cmd(source, source.T(Lang.TitleBar.WBTypewriterMode), "view.typewriter"),
            Cmd(source, source.T(Lang.TitleBar.MenuFullScreen), "view.fullscreen", "F11"),
            Cmd(source, source.T(Lang.TitleBar.AlwaysOnTop), "view.always-on-top"),
            Sep(),
            Cmd(source, source.T(Lang.TitleBar.MenuTheme), "view.theme"),
        ]));
        menu.Items.Add(Menu(source.T(Lang.MenuBar.MenuGit),
        [
            Cmd(source, source.T(Lang.GitPane.GitNavRepository), "view.git"),
            Sep(),
            Act(source.T(Lang.TitleBar.GitPush), source.GitPush),
            Act(source.T(Lang.TitleBar.GitPull), source.GitPull),
        ]));
        menu.Items.Add(Menu(source.T(Lang.WorkbenchViewModel.MenuHelp),
        [
            Cmd(source, source.T(Lang.TitleBar.OnboardingGuide), "help.guide"),
            Cmd(source, source.T(Lang.TitleBar.HelpQuickStart), "help.quickstart"),
            Sep(),
            Cmd(source, source.T(Lang.TitleBar.AboutCheckUpdateLabel), "help.check-update"),
            Cmd(source, source.T(Lang.TitleBar.HelpChangelog), "help.changelog"),
            Cmd(source, source.T(Lang.TitleBar.HelpCredits), "help.credits"),
            Cmd(source, source.T(Lang.AboutPane.Website), "help.website"),
            Cmd(source, source.T(Lang.TitleBar.Feedback), "help.feedback"),
        ]));
        return new NativeMenuCatalog(menu, lineNumbers, wordCount, watermark, recent);
    }

    internal static NativeMenuItem[] RecentItems(NativeMenuSource source)
    {
        if (source.RecentPaths is not { Count: > 0 } paths)
        {
            return [new NativeMenuItem(source.T(Lang.TitleBar.RecentNoFiles)) { IsEnabled = false }];
        }
        var items = paths.Select(path =>
        {
            var item = new NativeMenuItem(WorkbenchViewModel.RecentLabel(path, paths));
            item.Click += () => source.OpenRecent(path);
            return item;
        }).ToList();
        items.Add(NativeMenuItem.Separator());
        var clear = new NativeMenuItem(source.T(Lang.TitleBar.ClearRecent));
        clear.Click += () => source.RunCommand("file.clear-recent");
        items.Add(clear);
        return [.. items];
    }

    private static NativeMenuItem Menu(string title, NativeMenuItem[] items)
    {
        var item = new NativeMenuItem { Text = title, Submenu = new NativeMenu() };
        foreach (var child in items)
        {
            item.Submenu!.Items.Add(child);
        }
        return item;
    }

    private static NativeMenuItem Sub(string title, NativeMenuItem[] items) => Menu(title, items);

    private static NativeMenuItem Cmd(NativeMenuSource source, string text, string command, string? gesture = null) =>
        new(text, () => source.RunCommand(command))
        {
            Gesture = gesture,
        };

    private static NativeMenuItem Check(NativeMenuSource source, string text, string command, bool state) => new(text, () => source.RunCommand(command))
    {
        IsChecked = state,
    };

    private static NativeMenuItem Act(string text, Func<Task> task) => new(text, () => _ = RunGit(task()));

    private static async Task RunGit(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MenuCatalog] {error.Message}", error);
        }
    }

    private static NativeMenuItem Sep() => NativeMenuItem.Separator();
}
