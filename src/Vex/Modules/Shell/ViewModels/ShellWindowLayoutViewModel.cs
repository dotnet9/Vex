using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using ReactiveUI;
using Vex.Core.Messaging;
using Vex.Core.Motion;
using Vex.Core.Services;
using Vex.Controls;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Shell.ViewModels;


public sealed partial class ShellWindowLayoutViewModel : ReactiveObject
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly IShellStatusPublisher _statusPublisher;
    private bool _isSidebarVisible = true;
    private bool _isPreviewVisible = true;
    private bool _isAlwaysOnTop;
    private WindowState _windowState;
    private WindowState _windowStateBeforeFullScreen;
    private bool _isPresentationMode;
    private bool _isSourceMode = true;
    private string _motionMode = MotionModes.Full;
    private bool _isFocusMode;
    private bool _isTypewriterMode;
    private bool? _sidebarVisibleBeforeFocus;
    private double _sidebarWidth = DefaultSidebarWidth;
    private bool _isSidebarResizing;
    private bool _isOutlineVisible;
    private double _outlineWidth = DefaultOutlineWidth;
    private double _workspaceWidth = 1280;
    private bool _isThreeViewLayout;
    private bool? _outlineBeforeFocus;
    private bool _isOutlineResizing;
        private bool _outlineAutoCollapsed;
    private readonly WidthAnimator _sidebarAnimator;
    private readonly WidthAnimator _outlineAnimator;
    private readonly Dictionary<string, double> _splitRatios;

        public const double DefaultSidebarWidth = 226d;

        
    public const double BlockGap = 1d;

        public const double DefaultOutlineWidth = 312d;

        public double ContentMinWidth => 280d;
        private const double ChromeAllowance = 64d;

    private const double MinOutlineWidth = 280d;

    private const double MaxOutlineWidth = 480d;

    private const double MinSidebarWidth = 200d;

    private const double MaxSidebarWidth = 560d;

    public ShellWindowLayoutViewModel(
        IAppSettingsStore settingsStore,
        IShellStatusPublisher statusPublisher)
    {
        _sidebarAnimator = new WidthAnimator(() =>
        {
            foreach (var name in new[] { nameof(VisibleSidebarWidth), nameof(SidebarColumnWidth), nameof(MinimumVisibleSidebarWidth), nameof(MaximumVisibleSidebarWidth) })
                OnPropertyChanged(name);
            NotifyOutlineLayout();
        });
        _outlineAnimator = new WidthAnimator(NotifyOutlineLayout);
        _settingsStore = settingsStore;
        _statusPublisher = statusPublisher;
        var settings = _settingsStore.Current;
        _wasWindowMaximized = settings.IsWindowMaximized == true;
        _windowState = _wasWindowMaximized ? WindowState.Maximized : WindowState.Normal;
        _windowStateBeforeFullScreen = _windowState;
        _isSidebarVisible = settings.IsSidebarVisible ?? true;
        _isPreviewVisible = settings.IsPreviewVisible ?? true;
        _isSourceMode = settings.IsSourceMode ?? true;
        _isAlwaysOnTop = settings.IsAlwaysOnTop ?? false;
        _motionMode = settings.MotionMode ?? MotionModes.Full;
        _isTypewriterMode = settings.IsTypewriterMode ?? false;
        _isFocusMode = settings.IsFocusMode ?? false;
        _sidebarWidth = Math.Clamp(settings.SidebarWidth ?? DefaultSidebarWidth, MinSidebarWidth, MaxSidebarWidth);
        _isOutlineVisible = settings.IsOutlineVisible ?? false;
        _outlineWidth = Math.Clamp(settings.OutlineWidth ?? DefaultOutlineWidth, MinOutlineWidth, MaxOutlineWidth);
        _splitRatios = ParseRatios(settings.ViewSplitRatios);
        MotionResources.Apply(_motionMode);
        if (_isFocusMode)
        {
            _sidebarVisibleBeforeFocus = true;
            _isSidebarVisible = false;
        }
    }

    public bool IsSidebarVisible
    {
        get => _isSidebarVisible;
        set => SetSidebarVisible(value, persist: true);
    }

        public void CollapseSidebarForLayout() => SetSidebarVisible(false, persist: false);

    private void SetSidebarVisible(bool value, bool persist)
    {
        var widthBefore = VisibleSidebarWidth;
        if (!SetProperty(ref _isSidebarVisible, value)) return;
        OnPropertyChanged(nameof(ShowSidebar));
        OnPropertyChanged(nameof(SidebarColumnWidth));
        OnPropertyChanged(nameof(VisibleSidebarWidth));
        OnPropertyChanged(nameof(SidebarSplitterWidth));
        OnPropertyChanged(nameof(MinimumVisibleSidebarWidth));
        OnPropertyChanged(nameof(MaximumVisibleSidebarWidth));
        _sidebarAnimator.Animate(widthBefore, SidebarTargetWidth, MotionResources.Mid);
        NotifyOutlineLayout();
        if (persist) PersistLayoutSettings();
    }

    public bool IsPreviewVisible
    {
        get => _isPreviewVisible;
        set
        {
            if (SetProperty(ref _isPreviewVisible, value))
            {
                OnPropertyChanged(nameof(PreviewColumnWidth));
                OnPropertyChanged(nameof(PreviewSplitterWidth));
                PersistLayoutSettings();
            }
        }
    }

        public double SidebarWidth
    {
        get => _sidebarWidth;
        set
        {
            var clamped = Math.Clamp(value, MinSidebarWidth, MaxSidebarWidth);
            if (!SetProperty(ref _sidebarWidth, clamped))
            {
                return;
            }

            OnPropertyChanged(nameof(SidebarColumnWidth));
            OnPropertyChanged(nameof(VisibleSidebarWidth));
            NotifyOutlineLayout();
            if (!_isSidebarResizing) PersistLayoutSettings();
        }
    }

        public void BeginSidebarResize() => _isSidebarResizing = true;

    public void CompleteSidebarResize()
    {
        _isSidebarResizing = false;
        if (_settingsStore.Current.SidebarWidth != SidebarWidth) PersistLayoutSettings();
    }

    public GridLength SidebarColumnWidth
    {
        get => new(VisibleSidebarWidth);
        set
        {
            
            if (ShowSidebar && _sidebarAnimator.Value is null && value.IsAbsolute && double.IsFinite(value.Value)) SidebarWidth = value.Value;
        }
    }

    public double MinimumVisibleSidebarWidth => ShowSidebar && _sidebarAnimator.Value is null ? MinSidebarWidth : 0;
    public double MaximumVisibleSidebarWidth => ShowSidebar || _sidebarAnimator.Value is not null ? MaxSidebarWidth : 0;
    public bool ShowSidebar => IsSidebarVisible && !IsPresentationMode;
    public bool ShowDocumentTools => !IsFocusMode && !IsPresentationMode;

        public const double SplitRatioMin = .2, SplitRatioMax = .8, SplitRatioStep = .05;

        public double SplitRatio(string key) => _splitRatios.TryGetValue(key, out var ratio) ? ratio : .5;

    public void SetSplitRatio(string key, double value)
    {
        var clamped = Math.Clamp(value, SplitRatioMin, SplitRatioMax);
        if (_splitRatios.TryGetValue(key, out var current) && Math.Abs(current - clamped) < .0005) return;
        _splitRatios[key] = clamped;
        PersistLayoutSettings();
    }

    private static string SerializeRatios(Dictionary<string, double> ratios) => string.Join(';',
        ratios.Select(pair => pair.Key + "=" + pair.Value.ToString("0.###", CultureInfo.InvariantCulture)));

    private static Dictionary<string, double> ParseRatios(string? stored)
    {
        var parsed = new Dictionary<string, double>();
        foreach (var entry in (stored ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var split = entry.IndexOf('=');
            if (split <= 0 || !double.TryParse(entry[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) continue;
            parsed[entry[..split]] = Math.Clamp(value, SplitRatioMin, SplitRatioMax);
        }
        return parsed;
    }

    public bool IsOutlineVisible
    {
        get => _isOutlineVisible;
        set
        {
            var widthBefore = VisibleOutlineWidth;
            SetProperty(ref _isOutlineVisible, value);
            NotifyOutlineLayout();
            _outlineAnimator.Animate(widthBefore, OutlineTargetWidth, MotionResources.Mid);
            PersistLayoutSettings();
        }
    }

    public bool ShowOutlineSidebar => IsOutlineVisible && !IsPresentationMode && !IsFocusMode;
    
    
    public bool IsThreeViewLayout
    {
        get => _isThreeViewLayout;
        set { if (SetProperty(ref _isThreeViewLayout, value)) NotifyOutlineLayout(); }
    }
    public double WorkspaceWidth
    {
        get => _workspaceWidth;
        set
        {
            _workspaceWidth = value;
            OnPropertyChanged(nameof(WorkspaceWidth));
            NotifyOutlineLayout();
        }
    }

    public double OutlineWidth
    {
        get => _outlineWidth;
        set
        {
            if (!double.IsFinite(value) || !SetProperty(ref _outlineWidth, Math.Clamp(value, MinOutlineWidth, MaxOutlineWidth))) return;
            NotifyOutlineLayout();
            if (!_isOutlineResizing) PersistLayoutSettings();
        }
    }
    private double VisibleOutlineWidth => _outlineAnimator.Value ?? OutlineTargetWidth;
    private double OutlineTargetWidth => ShowOutlineSidebar && !_outlineAutoCollapsed ? OutlineWidth : 0;
        public bool IsOutlineAutoCollapsed => _outlineAutoCollapsed && ShowOutlineSidebar;
    public GridLength OutlineColumnWidth
    {
        get => new(VisibleOutlineWidth);
        
        set { if (ShowOutlineSidebar && !_outlineAutoCollapsed && _outlineAnimator.Value is null && value.IsAbsolute) OutlineWidth = value.Value; }
    }
    public double MinimumOutlineWidth => ShowOutlineSidebar && !_outlineAutoCollapsed && _outlineAnimator.Value is null ? MinOutlineWidth : 0;
    public double MaximumOutlineWidth => ShowOutlineSidebar || _outlineAnimator.Value is not null ? MaxOutlineWidth : 0;
    public GridLength OutlineSplitterWidth => new(ShowOutlineSidebar && !_outlineAutoCollapsed ? BlockGap : 0);
    public void BeginOutlineResize() => _isOutlineResizing = true;
    public void CompleteOutlineResize() { _isOutlineResizing = false; PersistLayoutSettings(); }
    public void ToggleOutline() => IsOutlineVisible = !ShowOutlineSidebar;
    private void NotifyOutlineLayout()
    {
        UpdateOutlineNarrowState();
        foreach (var name in new[] { nameof(ShowOutlineSidebar), nameof(OutlineColumnWidth), nameof(OutlineSplitterWidth), nameof(MinimumOutlineWidth), nameof(MaximumOutlineWidth), nameof(IsOutlineAutoCollapsed) })
            OnPropertyChanged(name);
    }

        public void UpdateOutlineNarrowState()
    {
        var availableForOutline = _workspaceWidth - ChromeAllowance - VisibleSidebarWidth - SidebarSplitterWidth.Value - ContentMinWidth - OutlineSplitterWidth.Value;
        var shouldCollapse = ShowOutlineSidebar && availableForOutline < MinOutlineWidth;
        if (_outlineAutoCollapsed != shouldCollapse)
        {
            _outlineAutoCollapsed = shouldCollapse;
            OnPropertyChanged(nameof(IsOutlineAutoCollapsed));
        }
    }
        public bool IsPresentationMode
    {
        get => _isPresentationMode;
        set
        {
            if (!SetProperty(ref _isPresentationMode, value)) return;
            NotifyOutlineLayout();
            foreach (var name in new[] { nameof(ShowSidebar), nameof(ShowDocumentTools), nameof(SidebarColumnWidth), nameof(VisibleSidebarWidth), nameof(SidebarSplitterWidth), nameof(MinimumVisibleSidebarWidth), nameof(MaximumVisibleSidebarWidth) }) OnPropertyChanged(name);
        }
    }

    private bool _isCompactWindow;
    public bool IsCompactWindow
    {
        get => _isCompactWindow;
        set { if (!SetProperty(ref _isCompactWindow, value)) return; OnPropertyChanged(nameof(VisibleSidebarWidth)); OnPropertyChanged(nameof(SidebarColumnWidth)); }
    }
    private double SidebarTargetWidth => ShowSidebar ? IsCompactWindow && Math.Abs(SidebarWidth - DefaultSidebarWidth) < .01 ? 200 : SidebarWidth : 0;
    public double VisibleSidebarWidth => _sidebarAnimator.Value ?? SidebarTargetWidth;

    public GridLength SidebarSplitterWidth => ShowSidebar ? new GridLength(BlockGap) : new GridLength(0);

    public GridLength SourceColumnWidth => IsSourceMode ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

    public GridLength PreviewColumnWidth => IsPreviewVisible ? new GridLength(1.06, GridUnitType.Star) : new GridLength(0);

    public GridLength PreviewSplitterWidth => IsSourceMode && IsPreviewVisible ? new GridLength(1) : new GridLength(0);

        public string MotionMode
    {
        get => _motionMode;
        set
        {
            if (!SetProperty(ref _motionMode, value)) return;
            MotionResources.Apply(value);
            _statusPublisher.PublishResource(value == MotionModes.Off ? VexL.StatusMotionDisabled : VexL.StatusMotionEnabled);
            PersistLayoutSettings();
        }
    }

        public bool EnableMotion
    {
        get => _motionMode != MotionModes.Off;
        set => MotionMode = value ? MotionModes.Full : MotionModes.Off;
    }

        public bool IsFocusMode
    {
        get => _isFocusMode;
        set
        {
            if (!SetProperty(ref _isFocusMode, value))
            {
                return;
            }

            if (value)
            {
                _outlineBeforeFocus = IsOutlineVisible;
                _sidebarVisibleBeforeFocus = IsSidebarVisible;
                _isSidebarVisible = false;
            }
            else
            {
                _isOutlineVisible = _outlineBeforeFocus ?? true;
                _isSidebarVisible = _sidebarVisibleBeforeFocus ?? true;
            }

            OnPropertyChanged(nameof(IsSidebarVisible));
            OnPropertyChanged(nameof(IsOutlineVisible));
            OnPropertyChanged(nameof(ShowSidebar));
            OnPropertyChanged(nameof(ShowDocumentTools));
            NotifyOutlineLayout();
            OnPropertyChanged(nameof(SidebarColumnWidth));
            OnPropertyChanged(nameof(SidebarSplitterWidth));
            OnPropertyChanged(nameof(VisibleSidebarWidth));
            OnPropertyChanged(nameof(MinimumVisibleSidebarWidth));
            OnPropertyChanged(nameof(MaximumVisibleSidebarWidth));
            _statusPublisher.PublishResource(value
                ? VexL.StatusFocusModeEnabled
                : VexL.StatusFocusModeDisabled);
            PersistLayoutSettings();

            if (!value)
            {
                FocusEditor();
            }
        }
    }

        public bool IsTypewriterMode
    {
        get => _isTypewriterMode;
        set
        {
            if (SetProperty(ref _isTypewriterMode, value))
            {
                _statusPublisher.PublishResource(value
                    ? VexL.StatusTypewriterEnabled
                    : VexL.StatusTypewriterDisabled);
                PersistLayoutSettings();
                FocusEditor();
            }
        }
    }

    public bool IsAlwaysOnTop
    {
        get => _isAlwaysOnTop;
        set
        {
            if (SetProperty(ref _isAlwaysOnTop, value))
            {
                PersistLayoutSettings();
            }
        }
    }

    public bool IsFullScreen
    {
        get => CurrentWindowState == WindowState.FullScreen;
        set => CurrentWindowState = value ? WindowState.FullScreen : _windowStateBeforeFullScreen;
    }

    public WindowState CurrentWindowState
    {
        get => _windowState;
        set
        {
            if (_windowState == value) return;
            if (value is WindowState.Normal or WindowState.Maximized)
                _wasWindowMaximized = value == WindowState.Maximized;
            if (_windowState != WindowState.FullScreen) _windowStateBeforeFullScreen = _windowState;
            this.RaiseAndSetIfChanged(ref _windowState, value);
            OnPropertyChanged(nameof(IsFullScreen));
        }
    }

    public bool IsSourceMode
    {
        get => _isSourceMode;
        set
        {
            if (SetProperty(ref _isSourceMode, value))
            {
                OnPropertyChanged(nameof(SourceColumnWidth));
                OnPropertyChanged(nameof(PreviewSplitterWidth));
                PersistLayoutSettings();
            }
        }
    }

    public void ToggleSidebar()
    {
        IsSidebarVisible = !IsSidebarVisible;
    }

    public void ToggleMotion()
    {
        EnableMotion = !EnableMotion;
    }

    public void ToggleFocusMode()
    {
        IsFocusMode = !IsFocusMode;
    }

    public void ToggleTypewriterMode()
    {
        IsTypewriterMode = !IsTypewriterMode;
    }

    public void ShowOutline()
    {
        IsOutlineVisible = true;
    }

    public void ShowFiles()
    {
        IsSidebarVisible = true;
        SelectSidebarTab(0);
    }

    public void TogglePreview()
    {
        IsPreviewVisible = !IsPreviewVisible;
    }

    public void ToggleSourceMode()
    {
        
        IsSourceMode = !IsSourceMode;
        _statusPublisher.PublishResource(IsSourceMode ? VexL.StatusSourceModeEnabled : VexL.StatusSourceModeDisabled);
        if (IsSourceMode)
        {
            FocusEditor();
        }
    }

    public void ToggleAlwaysOnTop()
    {
        IsAlwaysOnTop = !IsAlwaysOnTop;
    }

    public void ToggleFullScreen()
    {
        IsFullScreen = !IsFullScreen;
    }

    public void ToggleMaximize() => CurrentWindowState = CurrentWindowState == WindowState.Maximized
        ? WindowState.Normal : WindowState.Maximized;

    private void FocusEditor()
    {
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new EditorActionCommand(EditorActionKind.FocusEditor));
    }

    private void SelectSidebarTab(int selectedIndex)
    {
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new ShellSidebarTabSelectedCommand(selectedIndex));
    }

    private void PersistLayoutSettings()
    {
        if (IsPresentationMode) return;
        _settingsStore.Update(settings => settings with
        {
            IsSidebarVisible = IsSidebarVisible,
            IsPreviewVisible = IsPreviewVisible,
            IsSourceMode = IsSourceMode,
            IsAlwaysOnTop = IsAlwaysOnTop,
            SidebarWidth = SidebarWidth,
            IsOutlineVisible = IsOutlineVisible,
            OutlineWidth = OutlineWidth,
            MotionMode = MotionMode,
            IsFocusMode = IsFocusMode,
            IsTypewriterMode = IsTypewriterMode,
            ViewSplitRatios = SerializeRatios(_splitRatios)
        });
    }

    private bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
        {
            return false;
        }

        this.RaiseAndSetIfChanged(ref storage, value, propertyName);
        return true;
    }

    private void OnPropertyChanged(string propertyName)
    {
        this.RaisePropertyChanged(propertyName);
    }
}
