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
    public Action<string>? OpenRecent { get; set; }

    private void ChooseRecent(string path)
    {
        CloseAllMenus();
        OpenRecent?.Invoke(path);
    }

    private readonly State<string> _menu = new(string.Empty);
    private readonly Ref<Element> _languageButton = new();
    private readonly Ref<Element> _languageList = new();
    private readonly State<int> _highlighted = new(-1);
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

    private void ToggleLanguage()
    {
        if (_menu.Peek() == "language")
        {
            CloseAllMenus();
            return;
        }
        Reactive.Batch(() =>
        {
            _highlighted.Value = Vm.I18n.SelectedIndex;
            _menu.Value = "language";
        });
        Root?.RequestAfterLayout(() => _languageList.Current?.Focus());
    }

    private void SelectLanguage(int index)
    {
        CloseAllMenus();
        Vm.I18n.Select(index);
        _languageButton.Current?.Focus();
    }

    private void HandleLanguageKey(KeyEvent e)
    {
        var count = Vm.I18n.Cultures.Count;
        var index = _highlighted.Peek();
        switch (e.Key)
        {
            case "ArrowUp": _highlighted.Value = (index + count - 1) % count; break;
            case "ArrowDown": _highlighted.Value = (index + 1) % count; break;
            case "Home": _highlighted.Value = 0; break;
            case "End": _highlighted.Value = count - 1; break;
            case "Enter": case " ": SelectLanguage(index); break;
            case "Escape":
                CloseAllMenus();
                _languageButton.Current?.Focus();
                break;
            case "Tab": CloseAllMenus(); return;
            default: return;
        }
        e.PreventDefault();
        e.StopPropagation();
    }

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
