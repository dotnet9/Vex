using System;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class TitleBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private State<string>? _document;
    private State<bool>? _fileMenuOpen;
    private State<bool>? _viewMenuOpen;
    private State<bool>? _helpMenuOpen;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    private string T(string key) => Vm.T(key);

    protected override void OnMount()
    {
        _document = new State<string>((Vm.FileName ?? T(VexL.WorkbenchUntitledTitle)) + (Vm.IsDirty ? " *" : string.Empty));
        _fileMenuOpen = new State<bool>(false);
        _viewMenuOpen = new State<bool>(false);
        _helpMenuOpen = new State<bool>(false);
        Invalidate();
        Vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WorkbenchViewModel.FileName) ||
                e.PropertyName == nameof(WorkbenchViewModel.IsDirty))
            {
                _document!.Value = (Vm.FileName ?? T(VexL.WorkbenchUntitledTitle)) + (Vm.IsDirty ? " *" : string.Empty);
            }
        };
    }

    protected override void OnUnmount()
    {
        _document = null;
        _fileMenuOpen = null;
        _viewMenuOpen = null;
        _helpMenuOpen = null;
    }

    private void CloseAllMenus()
    {
        _fileMenuOpen!.Value = false;
        _viewMenuOpen!.Value = false;
        _helpMenuOpen!.Value = false;
    }

    private void ToggleFileMenu()
    {
        var next = _fileMenuOpen!.Value is false;
        CloseAllMenus();
        _fileMenuOpen.Value = next;
    }

    private void ToggleViewMenu()
    {
        var next = _viewMenuOpen!.Value is false;
        CloseAllMenus();
        _viewMenuOpen.Value = next;
    }

    private void ToggleHelpMenu()
    {
        var next = _helpMenuOpen!.Value is false;
        CloseAllMenus();
        _helpMenuOpen.Value = next;
    }

    private void RunCommand(string key)
    {
        CloseAllMenus();
        Vm.RunCommand(key);
    }

    private void RunFileNew() => RunCommand("file.new");
    private void RunOpenFolder() => RunCommand("file.open-folder");
    private void RunSave() => RunCommand("file.save");
    private void RunSaveAs() => RunCommand("file.save-as");
    private void RunRename() => RunCommand("file.rename");
    private void RunDelete() => RunCommand("file.delete");
    private void RunExportHtml() => RunCommand("file.export-html");
    private void RunExportMd() => RunCommand("file.export-md");
    private void RunCopyMd() => RunCommand("file.copy-md");
    private void RunCopyWechat() => RunCommand("file.copy-wechat");
    private void RunCopyZhihu() => RunCommand("file.copy-zhihu");
    private void RunCopyJuejin() => RunCommand("file.copy-juejin");
    private void RunThemeToggle() => RunCommand("view.theme");
    private void RunPaletteCycle() => RunCommand("view.palette-cycle");
    private void RunLanguageCycle() => RunCommand("view.language-cycle");
    private void RunLayoutCycle() => RunCommand("view.layout-cycle");
    private void RunPreviewToggle() => RunCommand("view.preview-toggle");
    private void RunGuide() => RunCommand("help.guide");
    private void RunQuickStart() => RunCommand("help.quickstart");
    private void RunChangelog() => RunCommand("help.changelog");
    private void RunCredits() => RunCommand("help.credits");
    private void RunAbout() => RunCommand("help.about");



    private void OnDragStart(PointerEvent e)
    {
        if (e.Button == PointerButtons.Left)
        {
            CurrentWindow?.BeginDragMove();
        }
    }

    private void Minimize() => CurrentWindow?.Minimize();

    private void ToggleMaximize() => CurrentWindow?.ToggleMaximize();

    private void Close() => CurrentWindow?.Close();
}
