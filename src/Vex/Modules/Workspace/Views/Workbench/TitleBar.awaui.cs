using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwAUI;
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
    public Action? OpenLanguageManager { get; set; }

    private void ChooseRecent(string path)
    {
        CloseAllMenus();
        OpenRecent?.Invoke(path);
    }

    private string ManagerOptionClass() => _highlighted.Value == 0
        ? "language-option highlighted language-manager"
        : "language-option language-manager";

    private void OpenLanguageManagerMenu()
    {
        CloseAllMenus();
        OpenLanguageManager?.Invoke();
    }

    private readonly State<string> _menu = new(string.Empty);
    private readonly Ref<Element> _languageButton = new();
    private readonly Ref<Element> _languageList = new();
    private readonly State<int> _highlighted = new(-1);
    private readonly State<string> _dismissedUpdate = new(string.Empty);

    private readonly State<bool> _updatePopOpen = new(false);
    private Vex.Core.Services.UpdateChangelogSection? _changelog;
    private readonly State<bool> _saveDetailsOpen = new(false);

    private void ToggleSaveDetails()
    {
        _saveDetailsOpen.Value = !_saveDetailsOpen.Peek();
        Invalidate();
    }

    private void CloseSaveDetails()
    {
        _saveDetailsOpen.Value = false;
        Invalidate();
    }

    private string SaveDetailsLastSave() => Vm.Store.SavedAtUtc == DateTime.MinValue
        ? T(Lang.TitleBar.SaveDetailsNeverSaved)
        : Vm.Store.SavedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    private string SaveDetailsLocation()
    {
        if (!Vm.HasPath) return T(Lang.TitleBar.SaveDetailsLocationNew);
        if (Vm.ActiveRoot is { } root && Path.GetDirectoryName(root) is { } baseDirectory)
        {
            var relative = Path.GetRelativePath(baseDirectory, Path.GetFullPath(Vm.FilePath!));
            return relative.Replace('\\', '/');
        }
        return Vm.FilePath!;
    }

    private void ToggleUpdatePop()
    {
        if (Vm.UpdateVersionText.Length == 0) return;
        _updatePopOpen.Value = !_updatePopOpen.Peek();
        if (_updatePopOpen.Peek())
        {
            _changelog = Vex.Core.Services.UpdateChangelog.Parse(
                Vex.Core.Services.UpdateChangelog.LoadInstalled(Vm.I18n.Culture),
                Vm.UpdateVersionText,
                Vex.Modules.Help.Services.ChangelogMarkers.For(Vm.I18n));
        }
        Invalidate();
    }

    private static (string Key, string Title, IReadOnlyList<Vex.Core.Services.UpdateChangelogEntry> Entries)[] UpdateGroups(Vex.Core.Services.UpdateChangelogSection section)
    {
        (string, string)[] titles =
        [
            ("new", Lang.TitleBar.UpdateGroupNew),
            ("opt", Lang.TitleBar.UpdateGroupOpt),
            ("fix", Lang.TitleBar.UpdateGroupFix),
            ("remove", Lang.TitleBar.UpdateGroupRm),
        ];
        var list = new List<(string Key, string Title, IReadOnlyList<Vex.Core.Services.UpdateChangelogEntry> Entries)>();
        foreach (var (key, title) in titles)
        {
            var entries = new List<Vex.Core.Services.UpdateChangelogEntry>();
            foreach (var entry in section.Entries)
            {
                if (entry.Group == key) entries.Add(entry);
            }
            if (entries.Count > 0) list.Add((key, title, entries));
        }
        return list.ToArray();
    }

    private void ShowUpdate()
    {
        DismissUpdate();
        RunCommand("help.check-update");
    }

    private void DismissUpdate() => _dismissedUpdate.Value = Vm.UpdateVersionText;

    private Vex.Modules.Help.Services.UpdatePhase PillPhase => Vm.Update.Phase;

    private bool UpdateToastVisible => PillPhase == Vex.Modules.Help.Services.UpdatePhase.Available;

    private bool UpdatePillVisible => PillPhase
        is Vex.Modules.Help.Services.UpdatePhase.Downloading
        or Vex.Modules.Help.Services.UpdatePhase.Ready
        or Vex.Modules.Help.Services.UpdatePhase.Installing
        or Vex.Modules.Help.Services.UpdatePhase.Available;

    private string UpdatePillClass => PillPhase
        is Vex.Modules.Help.Services.UpdatePhase.Ready or Vex.Modules.Help.Services.UpdatePhase.Installing
        ? "update-pill ready" : "update-pill";

    private int PillPercent => Math.Min(99, Vm.Update.ProgressPercent);

    private string UpdatePillStyle => PillPhase == Vex.Modules.Help.Services.UpdatePhase.Downloading
        ? FormattableString.Invariant($"background:linear-gradient(90deg, color-mix(in srgb, var(--accent) 74%, var(--fg)) {PillPercent}%, var(--accent) {PillPercent}%);")
        : string.Empty;

    private string UpdatePillText() => PillPhase switch
    {
        Vex.Modules.Help.Services.UpdatePhase.Downloading => Vm.T(Lang.UpdateWindowView.UpdatePillDownloadingFormat,
            PillPercent.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        Vex.Modules.Help.Services.UpdatePhase.Ready or Vex.Modules.Help.Services.UpdatePhase.Installing => T(Lang.UpdateWindowView.UpdatePillReady),
        _ => T(Lang.TitleBar.AboutCheckUpdateLabel),
    };

    private string UpdatePillTip => PillPhase switch
    {
        Vex.Modules.Help.Services.UpdatePhase.Downloading => T(Lang.UpdateWindowView.UpdatePillDownloadingTip),
        Vex.Modules.Help.Services.UpdatePhase.Ready or Vex.Modules.Help.Services.UpdatePhase.Installing => T(Lang.UpdateWindowView.UpdatePillReadyTip),
        _ => Vm.Update.LatestVersion.Length > 0
            ? Vm.T(Lang.TitleBar.UpdatePillFoundTipFormat, Vm.Update.LatestVersion)
            : T(Lang.TitleBar.UpdatePillFoundTip),
    };

    private void PillClicked()
    {
        if (PillPhase is Vex.Modules.Help.Services.UpdatePhase.Downloading
            or Vex.Modules.Help.Services.UpdatePhase.Ready
            or Vex.Modules.Help.Services.UpdatePhase.Installing)
        {
            _updatePopOpen.Value = false;
            RunCommand("help.check-update");
            return;
        }
        ToggleUpdatePop();
    }

    private void PopGo()
    {
        _updatePopOpen.Value = false;
        RunCommand("help.check-update");
    }

    private Window? CurrentWindow => Root?.Host?.TopLevel;
    private bool IsFullScreen => CurrentWindow?.WindowState == WindowState.FullScreen;
    internal static bool WindowsChromeOverride;
    internal static bool? MacOSPlatform;
    private static bool IsMacPlatform => MacOSPlatform ?? OperatingSystem.IsMacOS();
    public bool IsMacOS => IsMacPlatform && !WindowsChromeOverride;
    private readonly State<double> _leadingInset = new(0);

    private string Gesture(string commandKey, string fallback)
    {
        var gesture = Vm.Shortcuts.GestureOf(commandKey);
        if (gesture.Length == 0) gesture = fallback;
        return FormatGesture(gesture, IsMacPlatform);
    }

    internal static string FormatGesture(string shortcut, bool mac) => mac
        ? shortcut.Replace("Ctrl+", "⌘").Replace("Shift+", "⇧").Replace("Alt+", "⌥")
        : shortcut;

    private void OnShortcutsChanged() => Invalidate();

    private string T(string key) => Vm.T(key);

    protected override void OnMount()
    {
        Vm.ShowDocumentDetails = () => _saveDetailsOpen.Value = true;
        Vm.PropertyChanged += OnDocumentChanged;
        Vm.Update.Changed += OnUpdatePillChanged;
        Vm.Shortcuts.Changed += OnShortcutsChanged;
        if (Root is not null) Root.Input.PreviewKeyDown += OnAcceleratorKey;
        if (IsMacOS && CurrentWindow is { } window)
        {
            _leadingInset.Value = window.TitleBarInsets.Left;
            window.TitleBarInsetsChanged += OnTitleBarInsetsChanged;
        }
    }

    protected override void OnUnmount()
    {
        Vm.ShowDocumentDetails = null;
        if (Root is not null) Root.Input.PreviewKeyDown -= OnAcceleratorKey;
        Vm.PropertyChanged -= OnDocumentChanged;
        Vm.Update.Changed -= OnUpdatePillChanged;
        Vm.Shortcuts.Changed -= OnShortcutsChanged;
        if (IsMacOS && CurrentWindow is { } window) window.TitleBarInsetsChanged -= OnTitleBarInsetsChanged;
        CancelRecentTimers();
    }

    private void OnTitleBarInsetsChanged(Window window) => _leadingInset.Value = window.TitleBarInsets.Left;

    private void OnAcceleratorKey(KeyEvent e)
    {
        if (_menu.Peek() == "appearance" && (e.Key == "Escape" || e.Modifiers.HasFlag(KeyModifiers.Control) && e.Key.ToLowerInvariant() is "f" or "h"))
        {
            CloseAllMenus();
            if (e.Key == "Escape")
            {
                e.PreventDefault();
                e.StopPropagation();
                return;
            }
        }
        if (!e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Alt) || e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control)) return;
        var name = e.Key.ToLowerInvariant() switch
        {
            "f" => "file",
            "v" => "view",
            "g" => "git",
            "h" => "help",
            _ => null,
        };
        if (name is null || Array.IndexOf(MenuOrder, name) < 0) return;
        e.PreventDefault();
        if (_menu.Peek() == name) CloseAllMenus();
        else
        {
            CancelRecentTimers();
            _menu.Value = name;
            Invalidate();
        }
    }

    private void OnDocumentChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.IsGuiding) or nameof(WorkbenchViewModel.GuideMode) or nameof(WorkbenchViewModel.GuideStep))
            CloseAllMenus();
        if (e.PropertyName is nameof(WorkbenchViewModel.FileName) or nameof(WorkbenchViewModel.IsDirty)
            or nameof(WorkbenchViewModel.IsWelcome) or nameof(WorkbenchViewModel.UpdateVersionText)
            or nameof(WorkbenchViewModel.UpdateDownloadProgressText))
        {
            Invalidate();
        }
    }

    private void OnUpdatePillChanged() => Invalidate();

    private static readonly string[] MenuOrder = ["file", "view", "git", "help"];

    private void GitAction(string action)
    {
        CloseAllMenus();
        if (!Vm.IsGitActionEnabled(action)) return;
        Vm.RequestGitAction(action);
    }

    private readonly State<string> _submenu = new(string.Empty);
    private readonly Ref<Element> _flyout = new();
    private readonly Ref<Element> _nested = new();
    private State<string>? _positionState;
    private State<string> _nestedPosition => _positionState ??= new(string.Empty);
    private System.Threading.Timer? _submenuTimer;
    private int _pending;

    private void CloseAllMenus()
    {
        CloseSubmenu();
        _menu.Value = string.Empty;
    }

    private void ToggleMenu(string name)
    {
        if (IsMacOS) return;
        CloseSubmenu();
        _menu.Value = _menu.Peek() == name ? string.Empty : name;
    }

    private void HoverMenu(string name)
    {
        if (IsMacOS || Vm.IsGuiding) return;
        var current = _menu.Peek();
        if (current == name || Array.IndexOf(MenuOrder, current) < 0) return;
        ToggleMenu(name);
    }

    private void OnMenuKey(KeyEvent e)
    {
        var current = Array.IndexOf(MenuOrder, _menu.Peek());
        if (current < 0 || Root is null) return;
        var nested = _submenu.Peek().Length > 0;
        var focus = Root.FocusManager.FocusedElement;
        switch (e.Key)
        {
            case "ArrowRight" when !nested && focus?.Classes.Contains("file-export") == true:
                ShowSubmenu("export");
                break;
            case "ArrowRight" when !nested && focus?.Classes.Contains("file-recent") == true:
                ShowSubmenu("recent");
                break;
            case "ArrowRight" when !nested && focus?.Classes.Contains("file-import") == true:
                ShowSubmenu("import");
                break;
            case "ArrowRight" when !nested && focus?.Classes.Contains("file-reopen-encoding") == true:
                ShowSubmenu("encoding");
                break;
            case "Escape" when nested:
            case "ArrowLeft" when nested:
                CloseSubmenu();
                break;
            case "ArrowRight":
            case "ArrowLeft":
                ToggleMenu(MenuOrder[(current + (e.Key == "ArrowRight" ? 1 : -1) + MenuOrder.Length) % MenuOrder.Length]);
                break;
            case "ArrowUp":
            case "ArrowDown":
            case "Home":
            case "End":
                if ((nested ? _nested : _flyout).Current is not { } panel) return;
                var items = Root.FocusManager.GetTabOrder(panel);
                if (items.Count == 0) return;
                var index = -1;
                for (var i = 0; i < items.Count; i++) if (items[i] == focus) index = i;
                var next = e.Key switch
                {
                    "Home" => 0,
                    "End" => items.Count - 1,
                    "ArrowUp" => index <= 0 ? items.Count - 1 : index - 1,
                    _ => (index + 1) % items.Count
                };
                items[next].Focus();
                _ = panel.ScrollController?.ScrollIntoView(items[next], ScrollAlignment.Nearest);
                break;
            case "Escape":
                CloseAllMenus();
                break;
            default: return;
        }
        e.PreventDefault();
        e.StopPropagation();
    }

    private void CancelRecentTimers()
    {
        _pending++;
        _submenuTimer?.Dispose();
        _submenuTimer = null;
    }

    private void CloseSubmenu()
    {
        CancelRecentTimers();
        _submenu.Value = string.Empty;
    }

    private void ShowSubmenu(string name)
    {
        CancelRecentTimers();
        if (name == _submenu.Peek()) return;
        Reactive.Batch(() =>
        {
            _nestedPosition.Value = string.Empty;
            _submenu.Value = name;
        });
        Root?.RequestAfterLayout(() =>
        {
            if (Root is null || _submenu.Peek() != name || _nested.Current is not { } child ||
                _flyout.Current is not { } parent) return;
            var viewport = Root.ViewportSize;
            var menu = parent.GetBoundingClientRect();
            var panel = child.GetBoundingClientRect();
            var left = menu.X + menu.Width + 4;
            if (left + panel.Width > viewport.Width - 8) left = menu.X - panel.Width - 4;
            left = Math.Clamp(left, 8, Math.Max(8, viewport.Width - panel.Width - 8));
            var top = Math.Clamp(panel.Y, 8, Math.Max(8, viewport.Height - panel.Height - 8));
            _nestedPosition.Value = FormattableString.Invariant($"position:fixed;left:{left}px;top:{top}px;");
        });
    }

    private void ScheduleSubmenu(string name)
    {
        CancelRecentTimers();
        var pending = _pending;
        var dispatcher = Root?.Host?.Dispatcher;
        _submenuTimer = new System.Threading.Timer(_ => dispatcher?.Post(() =>
        {
            if (pending == _pending && _menu.Peek() == "file") ShowSubmenu(name);
        }), null, 120, System.Threading.Timeout.Infinite);
    }

    private void ToggleLanguage()
    {
        if (_menu.Peek() == "language")
        {
            CloseAllMenus();
            return;
        }
        Reactive.Batch(() =>
        {
            _highlighted.Value = Vm.I18n.SelectedIndex + 1;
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
        var count = Vm.I18n.Cultures.Count + 1;
        var index = _highlighted.Peek();
        switch (e.Key)
        {
            case "ArrowUp": _highlighted.Value = (index + count - 1) % count; break;
            case "ArrowDown": _highlighted.Value = (index + 1) % count; break;
            case "Home": _highlighted.Value = 0; break;
            case "End": _highlighted.Value = count - 1; break;
            case "Enter": case " ":
                if (index == 0) OpenLanguageManagerMenu();
                else SelectLanguage(index - 1);
                break;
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

    private void Minimize() => CurrentWindow?.Minimize();

    private void ToggleMaximize() => CurrentWindow?.ToggleMaximize();

    private void Close() => CurrentWindow?.Close();

    private readonly Ref<Element> _bar = new();
    private const float DragThreshold = 2f;
    private Window? _dragWindow;
    private Point _dragOrigin;
    private Point _dragPointer;
    private Point _dragApplied;
    private bool _dragActive;

    private void OnDragPointerDown(PointerEvent e)
    {
        if (e.Button != AwAUI.Platform.PointerButtons.Left) return;
        if (PressOriginatesFromInteractive(e)) return;
        var window = CurrentWindow;
        if (window is null) return;
        _dragWindow = window;
        _dragPointer = e.Position;
        _dragApplied = default;
        _dragActive = false;
        if (window.WindowState == WindowState.Maximized)
        {
            var restore = window.GetPlacement();
            var maximizedSize = window.ClientSize;
            window.ToggleMaximize();
            var restoredSize = window.ClientSize;
            var valid = restore.Size.Width > 0 && restore.Size.Height > 0 && maximizedSize.Width > 0 && maximizedSize.Height > 0;
            var ratioX = valid ? Math.Clamp(e.Position.X / maximizedSize.Width, 0f, 1f) : 0.5f;
            var ratioY = valid ? Math.Clamp(e.Position.Y / maximizedSize.Height, 0f, 1f) : 0.1f;
            _dragApplied = new Point(ratioX * restoredSize.Width - e.Position.X, ratioY * restoredSize.Height - e.Position.Y);
            _dragActive = true;
        }
        _dragOrigin = window.Position;
        _bar.Current?.SetPointerCapture(e.PointerId);
    }

    private void OnDragPointerMove(PointerEvent e)
    {
        if (_dragWindow is null) return;
        if (!e.Buttons.HasFlag(AwAUI.Platform.PointerButtons.Left))
        {
            EndDrag(e.PointerId);
            return;
        }
        var moved = e.Position - _dragPointer + _dragApplied;
        if (!_dragActive)
        {
            if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold) return;
            _dragActive = true;
        }
        _dragApplied = moved;
        _dragWindow.Position = _dragOrigin + moved;
    }

    private void OnBarClick(PointerEvent e)
    {
        if (e.ClickCount < 2) return;
        if (PressOriginatesFromInteractive(e)) return;
        CurrentWindow?.ToggleMaximize();
    }

    private void OnDragPointerUp(PointerEvent e)
    {
        if (_dragWindow is null) return;
        EndDrag(e.PointerId);
    }

    private void EndDrag(long pointerId)
    {
        _dragWindow = null;
        _dragActive = false;
        _bar.Current?.ReleasePointerCapture(pointerId);
    }

    private bool PressOriginatesFromInteractive(PointerEvent e)
    {
        for (var target = e.Target; target is not null && target != e.CurrentTarget; target = target.Parent)
        {
            if (IsInteractiveTitleBarElement(target)) return true;
        }
        return false;
    }

    private static bool IsInteractiveTitleBarElement(Element element)
    {
        var classes = element.Classes;
        if (classes.Contains("tb-document") || classes.Contains("aw-button")) return true;
        if (classes.Contains("menu-dismiss") || classes.Contains("update-toast")) return true;
        if (classes.Contains("appearance-popup")) return true;
        return element.GetAttribute("role") is "button" or "menu" or "dialog" or "menuitem";
    }
}
