using System;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class TitleBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public bool FilesVisible { get; set; }
    public bool OutlineVisible { get; set; }
    public int LanguageVersion { get; set; }
    public Action? ToggleFiles { get; set; }
    public Action? ToggleOutline { get; set; }

    private readonly State<string> _menu = new(string.Empty);
    private readonly State<string> _dismissedUpdate = new(string.Empty);

    private void ShowUpdate()
    {
        DismissUpdate();
        RunCommand("help.about");
    }

    private void DismissUpdate() => _dismissedUpdate.Value = Vm.UpdateVersionText;

    private Window? CurrentWindow => Root?.Host?.TopLevel;

    private string T(string key) => Vm.T(key);

    protected override void OnMount() => Vm.PropertyChanged += OnDocumentChanged;

    protected override void OnUnmount() => Vm.PropertyChanged -= OnDocumentChanged;

    private void OnDocumentChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.FileName) or nameof(WorkbenchViewModel.IsDirty)
            or nameof(WorkbenchViewModel.UpdateVersionText))
        {
            Invalidate();
        }
    }

    private void CloseAllMenus() => _menu.Value = string.Empty;

    private void ToggleMenu(string name) => _menu.Value = _menu.Peek() == name ? string.Empty : name;

    private void RunCommand(string key)
    {
        CloseAllMenus();
        Vm.RunCommand(key);
    }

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
