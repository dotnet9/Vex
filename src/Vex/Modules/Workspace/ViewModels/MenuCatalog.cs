using System;
using System.Linq;
using System.Threading.Tasks;
using AwAUI.Platform;

namespace Vex.Modules.Workspace.ViewModels;

public static class MenuCatalog
{
    public static NativeMenu Build(WorkbenchViewModel vm, Action<string> openRecent)
    {
        var menu = new NativeMenu();
        menu.Items.Add(Menu("Vex",
        [
            // 应用菜单的系统标准项（关于/服务/隐藏/退出）由框架按角色注入并挂原生动作，
            // 模型内的同角色项只用于定制标题与快捷键（跟随应用语言）；设置项保留自定义点击（打开应用设置）。
            new NativeMenuItem(vm.T(Lang.MenuBar.About)) { Role = NativeMenuItemRole.About },
            new NativeMenuItem(vm.T(Lang.MenuBar.Settings), () => vm.RunCommand("tools.settings"))
            {
                Role = NativeMenuItemRole.Preferences,
                Gesture = "Meta+,",
            },
            new NativeMenuItem(vm.T(Lang.MenuBar.Services)) { Role = NativeMenuItemRole.Services },
            new NativeMenuItem(vm.T(Lang.MenuBar.Hide)) { Role = NativeMenuItemRole.Hide },
            new NativeMenuItem(vm.T(Lang.MenuBar.HideOthers)) { Role = NativeMenuItemRole.HideOthers },
            new NativeMenuItem(vm.T(Lang.MenuBar.ShowAll)) { Role = NativeMenuItemRole.ShowAll },
            new NativeMenuItem(vm.T(Lang.MenuBar.Quit)) { Role = NativeMenuItemRole.Quit, Gesture = "Meta+Q" },
        ]));
        menu.Items.Add(Menu(vm.T(Lang.WorkbenchViewModel.MenuFile),
        [
            Cmd(vm, vm.T(Lang.FileTreeView.WorkbenchNew), "file.new", "Meta+N"),
            Cmd(vm, vm.T(Lang.TitleBar.TemplateFromNewMenu), "file.templates"),
            Cmd(vm, vm.T(Lang.TitleBar.MenuNewWindow), "file.new-window", "Meta+Shift+N"),
            Sep(),
            Cmd(vm, vm.T(Lang.FileTreeView.OpenFile), "file.open", "Meta+O"),
            Cmd(vm, vm.T(Lang.FileTreeView.OpenFolder), "file.open-folder"),
            Cmd(vm, vm.T(Lang.TitleBar.AddFolderToWorkspace), "file.add-folder"),
            Cmd(vm, vm.T(Lang.TitleBar.MenuDemoDocument), "file.open-samples"),
            Cmd(vm, vm.T(Lang.CommandPalette.QuickOpen), "file.quick-open", "Meta+P"),
            Sep(),
            Cmd(vm, vm.T(Lang.TitleBar.WorkbenchSave), "file.save", "Meta+S"),
            Cmd(vm, vm.T(Lang.WorkbenchView.WorkbenchSaveAs), "file.save-as", "Meta+Shift+S"),
            Cmd(vm, vm.T(Lang.FileTreeView.TemplateSaveAsMenu), "file.save-template"),
            Sub(vm.T(Lang.MenuBar.Export),
            [
                Cmd(vm, vm.T(Lang.SettingsPane.WorkbenchExportMd), "file.export-md"),
                Cmd(vm, vm.T(Lang.SettingsPane.WorkbenchExportHtml), "file.export-html"),
                Cmd(vm, vm.T(Lang.TitleBar.ExportPdf), "file.export-pdf"),
                Cmd(vm, vm.T(Lang.TitleBar.MenuExportPng), "file.export-png"),
                Cmd(vm, vm.T(Lang.TitleBar.MenuExportWord), "file.export-docx"),
            ]),
            Sub(vm.T(Lang.MenuBar.CopyTo),
            [
                Cmd(vm, vm.T(Lang.TitleBar.CopyToWechat), "file.copy-wechat"),
                Cmd(vm, vm.T(Lang.TitleBar.CopyToZhihu), "file.copy-zhihu"),
                Cmd(vm, vm.T(Lang.TitleBar.CopyToJuejin), "file.copy-juejin"),
            ]),
            Sub(vm.T(Lang.TitleBar.MenuImport),
            [
                Cmd(vm, vm.T(Lang.WorkbenchView.MenuImportHtml), "file.import-html"),
                Cmd(vm, vm.T(Lang.WorkbenchView.MenuImportWord), "file.import-word"),
                Cmd(vm, vm.T(Lang.WorkbenchView.MenuImportPdf), "file.import-pdf"),
            ]),
            Sep(),
            Cmd(vm, vm.T(Lang.WorkbenchViewModel.Print), "file.print", "Meta+Shift+P"),
            Sub(vm.T(Lang.TitleBar.OpenRecent), RecentItems(vm, openRecent)),
            Cmd(vm, vm.T(Lang.TitleBar.ClearRecent), "file.clear-recent"),
            Sep(),
            Cmd(vm, vm.T(Lang.TitleBar.MenuOpenFileLocation), "file.open-location"),
            Cmd(vm, vm.T(Lang.FileTreeView.Rename), "file.rename"),
            Sep(),
            Cmd(vm, vm.T(Lang.FileTreeView.MenuDeleteDocument), "file.delete"),
            Cmd(vm, vm.T(Lang.TitleBar.MenuRemoveFromWorkspace), "file.remove-root"),
            Sep(),
            Cmd(vm, vm.T(Lang.TitleBar.MenuCloseDocument), "file.close", "Meta+W"),
        ]));
        menu.Items.Add(Menu(vm.T(Lang.MenuBar.MenuEdit),
        [
            Cmd(vm, vm.T(Lang.MenuBar.Undo), "edit.undo", "Meta+Z"),
            Cmd(vm, vm.T(Lang.MenuBar.Redo), "edit.redo", "Meta+Shift+Z"),
            Sep(),
            Gesture(vm.T(Lang.MenuBar.Cut), "Meta+X"),
            Gesture(vm.T(Lang.MenuBar.Copy), "Meta+C"),
            Gesture(vm.T(Lang.MenuBar.Paste), "Meta+V"),
            Gesture(vm.T(Lang.MenuBar.SelectAll), "Meta+A"),
        ]));
        menu.Items.Add(Menu(vm.T(Lang.WorkbenchViewModel.MenuView),
        [
            Check(vm, vm.T(Lang.TitleBar.ShowLineNumbers), "view.lines", vm.Writing.LineNumbers),
            Check(vm, vm.T(Lang.TitleBar.MenuShowWordCount), "view.word-count", vm.Writing.ShowCount),
            Check(vm, vm.T(Lang.TitleBar.MenuWatermark), "view.watermark", vm.Writing.ShowWatermark),
            Cmd(vm, vm.T(Lang.TitleBar.MenuInterfaceMotion), "view.motion"),
            Cmd(vm, vm.T(Lang.TitleBar.MenuAutoPair), "view.autopair"),
            Sep(),
            Cmd(vm, vm.T(Lang.TitleBar.WorkbenchFind), "view.find", "Meta+F"),
            Cmd(vm, vm.T(Lang.FindBar.FindBarReplace), "view.replace", "Meta+H"),
            Cmd(vm, vm.T(Lang.WorkbenchView.GotoLine), "view.goto-line", "Meta+G"),
            Cmd(vm, vm.T(Lang.TitleBar.RefreshPreview), "view.refresh-preview"),
            Cmd(vm, vm.T(Lang.TitleBar.PreviewPaneTitle), "view.preview-toggle"),
            Cmd(vm, vm.T(Lang.WorkbenchView.WSLayout), "view.layout-cycle"),
            Sep(),
            Cmd(vm, vm.T(Lang.WorkbenchView.PresentationStart), "view.present", "F6"),
            Cmd(vm, vm.T(Lang.TitleBar.WBFocusMode), "view.focus", "F8"),
            Cmd(vm, vm.T(Lang.TitleBar.WBTypewriterMode), "view.typewriter"),
            Cmd(vm, vm.T(Lang.TitleBar.MenuFullScreen), "view.fullscreen", "F11"),
            Cmd(vm, vm.T(Lang.TitleBar.AlwaysOnTop), "view.always-on-top"),
            Sep(),
            Cmd(vm, vm.T(Lang.TitleBar.MenuTheme), "view.theme"),
        ]));
        menu.Items.Add(Menu(vm.T(Lang.MenuBar.MenuGit),
        [
            Cmd(vm, vm.T(Lang.GitPane.GitNavRepository), "view.git"),
            Sep(),
            Act(vm, vm.T(Lang.TitleBar.GitPush), () => RunGit(vm.Git.PushAsync())),
            Act(vm, vm.T(Lang.TitleBar.GitPull), () => RunGit(vm.Git.PullAsync())),
        ]));
        menu.Items.Add(Menu(vm.T(Lang.WorkbenchViewModel.MenuHelp),
        [
            Cmd(vm, vm.T(Lang.TitleBar.OnboardingGuide), "help.guide"),
            Cmd(vm, vm.T(Lang.TitleBar.HelpQuickStart), "help.quickstart"),
            Sep(),
            Cmd(vm, vm.T(Lang.TitleBar.AboutCheckUpdateLabel), "help.check-update"),
            Cmd(vm, vm.T(Lang.TitleBar.HelpChangelog), "help.changelog"),
            Cmd(vm, vm.T(Lang.TitleBar.HelpCredits), "help.credits"),
            Cmd(vm, vm.T(Lang.AboutPane.Website), "help.website"),
            Cmd(vm, vm.T(Lang.TitleBar.Feedback), "help.feedback"),
        ]));
        return menu;
    }

    private static NativeMenuItem[] RecentItems(WorkbenchViewModel vm, Action<string> openRecent)
    {
        if (vm.RecentPaths is not { Count: > 0 } paths)
        {
            return [new NativeMenuItem(vm.T(Lang.TitleBar.RecentNoFiles)) { IsEnabled = false }];
        }
        var items = paths.Select(path =>
        {
            var item = new NativeMenuItem(WorkbenchViewModel.RecentLabel(path, paths));
            item.Click += () => openRecent(path);
            return item;
        }).ToList();
        items.Add(NativeMenuItem.Separator());
        var clear = new NativeMenuItem(vm.T(Lang.TitleBar.ClearRecent));
        clear.Click += () => vm.RunCommand("file.clear-recent");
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

    private static NativeMenuItem Cmd(WorkbenchViewModel vm, string text, string command, string? gesture = null) => new(text, () => vm.RunCommand(command))
    {
        Gesture = gesture,
    };

    private static NativeMenuItem Check(WorkbenchViewModel vm, string text, string command, bool state) => new(text, () => vm.RunCommand(command))
    {
        IsChecked = state,
    };

    private static NativeMenuItem Gesture(string text, string gesture) => new(text)
    {
        Gesture = gesture,
    };

    private static NativeMenuItem Act(string text, string gesture, Action action) => new(text, action)
    {
        Gesture = gesture,
    };

    private static NativeMenuItem Act(WorkbenchViewModel vm, string text, Func<Task> task) => new(text, () => _ = RunGit(task()));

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
