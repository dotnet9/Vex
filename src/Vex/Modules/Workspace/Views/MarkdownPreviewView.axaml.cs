using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

using Microsoft.Extensions.DependencyInjection;
namespace Vex.Modules.Workspace.Views;

public partial class MarkdownPreviewView : UserControl
{
    public static readonly StyledProperty<bool> IsReadingModeProperty = AvaloniaProperty.Register<MarkdownPreviewView, bool>(nameof(IsReadingMode));
    public bool IsReadingMode { get => GetValue(IsReadingModeProperty); set => SetValue(IsReadingModeProperty, value); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsReadingModeProperty && PreviewMarkdownViewer is not null)
        {
            PaneHeader.IsVisible = false;
            PreviewMarkdownViewer.Classes.Set("reading-flow", IsReadingMode);
            ApplyDiagramEditingAffordance();
            ApplyDocumentGeometry();
        }
        else if (change.Property == IsVisibleProperty && IsVisible && _viewModel is not null)
        {
            
            
            ApplyDiagramEditingAffordance();
        }
    }
    private MarkdownPreviewViewModel? _viewModel;
    private MarkdownViewer.MarkdownReadingPosition? _savedReadingPosition;
    private MarkdownViewer.MarkdownReadingPosition? _presentationReadingPosition;
    private string? _presentationReadingSource;
    private bool? _renderedDiagramEditingEnabled;
    private bool _restoringScrollPosition;
    private int _appliedRefreshVersion;
    private int _appliedNavigationSequence;
    private long _lastReadingPositionSampleTick;
    private bool _restoreQueued;
    private string? _restoreSource;
    private int _scrollRequestVersion;
    private IDisposable? _editorFollowTimer;
        private bool _navDrivingOffset;
    private int _restoreAttempts;
    private bool _restoreSettleQueued;
    private const int MaxRestoreAttempts = 24;
    private TopLevel? _displayHost;
    private IDisposable? _outlineNavigation;
    private IDisposable? _readingSample;
        private bool _userScrolling;
    private void ApplyDocumentGeometry()
    {
        var presenting = _viewModel?.IsPresenting == true;
        ApplyPresentationTypography(presenting);
        PreviewScrollViewer.Padding = presenting ? default : new Thickness(0, 0, 10, 0);
        
        
        
        var scale = Math.Max(.1, _viewModel?.DocumentScale ?? 1);
        DocumentTransform.LayoutTransform = scale == 1 ? null : new Avalonia.Media.ScaleTransform(scale, scale);
        DocumentTransform.Margin = default;
        if (presenting) PreviewMarkdownViewer.Width = Math.Max(100, Math.Min(1120, PreviewScrollViewer.Bounds.Width) - 104);
        var clientWidth = TopLevel.GetTopLevel(this)?.ClientSize.Width ?? 1280;
        
        DocumentTransform.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        DocumentTransform.MaxWidth = double.PositiveInfinity;
        if (presenting)
        {
            PreviewMarkdownViewer.MaxWidth = 1016;
            PreviewMarkdownViewer.Margin = new Thickness(52, 32, 52, 64);
        }
        else
        {
            var availableWidth = Math.Max(0, PreviewScrollViewer.Viewport.Width) / scale;
            var margin = IsReadingMode
                ? clientWidth <= 900 ? new Thickness(24, 20, 24, 60)
                    : clientWidth <= 1100 ? new Thickness(36, 24, 36, 70) : new Thickness(52, 30, 52, 88)
                : new Thickness(Math.Clamp(availableWidth * .08, 14, 32), 24,
                    Math.Clamp(availableWidth * .08, 14, 32), 56);
            PreviewMarkdownViewer.Margin = margin;
            
            PreviewMarkdownViewer.MaxWidth = IsReadingMode
                ? _viewModel?.MaximumReadingWidth ?? 960 / scale
                : 820 - margin.Left - margin.Right;
            
            var available = Math.Max(0, PreviewScrollViewer.Viewport.Width
                - PreviewScrollViewer.Padding.Left - PreviewScrollViewer.Padding.Right) / scale;
            PreviewMarkdownViewer.Width = Math.Max(0, Math.Min(PreviewMarkdownViewer.MaxWidth, available - margin.Left - margin.Right));
        }
    }

    public MarkdownPreviewView()
    {
        InitializeComponent();
        PreviewMarkdownViewer.ActualThemeVariantChanged += (_, _) =>
            ApplyPresentationTypography(_viewModel?.IsPresenting == true);
        
        DataContext = App.Services.GetRequiredService<MarkdownPreviewViewModel>();
        
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += (_, _) => StopWatchingDisplay();
        DetachedFromVisualTree += (_, _) => SetViewModel(null);
        PreviewScrollViewer.ScrollChanged += OnPreviewScrollChanged;
        PreviewScrollViewer.SizeChanged += (_, _) => ApplyDocumentGeometry();
        
        
        
        
        
        PreviewScrollViewer.SetValue(ScrollViewer.BringIntoViewOnFocusChangeProperty, false);
        
        
        PreviewScrollViewer.AddHandler(PointerWheelChangedEvent, OnUserTakesOverScroll, RoutingStrategies.Tunnel);
        PreviewScrollViewer.AddHandler(PointerMovedEvent, OnReadingPointerMoved, RoutingStrategies.Tunnel);
        PreviewScrollViewer.AddHandler(PointerPressedEvent, OnUserTakesOverScroll, RoutingStrategies.Tunnel);
        
        
        
        PreviewScrollViewer.AddHandler(PointerPressedEvent, (_, _) => _userScrolling = true, RoutingStrategies.Tunnel);
        PreviewScrollViewer.AddHandler(PointerReleasedEvent, OnUserScrollFinished, RoutingStrategies.Tunnel);
        PreviewScrollViewer.AddHandler(Avalonia.Input.InputElement.PointerCaptureLostEvent, OnUserScrollFinished, RoutingStrategies.Tunnel);
        
        
        
        
        var outlineVm = App.Services.GetRequiredService<Vex.Modules.Shell.ViewModels.ShellOutlineViewModel>();
        outlineVm.PropertyChanged -= OnOutlinePropertyChanged;
        outlineVm.PropertyChanged += OnOutlinePropertyChanged;
        DetachedFromVisualTree += (_, _) => outlineVm.PropertyChanged -= OnOutlinePropertyChanged;
        PreviewMarkdownViewer.ShowTocNumbers = outlineVm.ShowOutlineNumbers;
        
        
        PreviewScrollViewer.AddHandler(PointerWheelChangedEvent, (sender, e) =>
        {
            var delta = e.Delta.Y;
            if (delta == 0) return;
            var max = Math.Max(0, PreviewScrollViewer.Extent.Height - PreviewScrollViewer.Viewport.Height);
            var target = Math.Clamp(PreviewScrollViewer.Offset.Y - delta * 120d, 0, max);
            PreviewScrollViewer.Offset = new global::Avalonia.Vector(PreviewScrollViewer.Offset.X, target);
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        
        
        this.AddHandler(PointerWheelChangedEvent, (sender, e) =>
        {
            var now = Environment.TickCount64;
            if (now - _lastWheelDiagTick < 350) return;
            _lastWheelDiagTick = now;
            var before = PreviewScrollViewer.Offset.Y;
            var paneHash = GetHashCode();
            var scrollHash = PreviewScrollViewer.GetHashCode();
            var visible = IsEffectivelyVisible;
            CodeWF.Toolkit.Logging.Logger.Debug(
                $"滚轮T pane={paneHash} sv={scrollHash} 可见={visible} src={(e.Source ?? (object)"null").GetType().Name} delta={e.Delta.Y} 前offset={before:F0} extent={PreviewScrollViewer.Extent.Height:F0}");
            Dispatcher.UIThread.Post(() =>
            {
                CodeWF.Toolkit.Logging.Logger.Debug(
                    $"滚轮后 pane={paneHash} 后offset={PreviewScrollViewer.Offset.Y:F0} extent={PreviewScrollViewer.Extent.Height:F0} 变化={Math.Abs(PreviewScrollViewer.Offset.Y - before) > 0.5}");
            }, DispatcherPriority.Background);
        }, RoutingStrategies.Tunnel);
        
        PreviewScrollViewer.ScrollChanged += (_, _) =>
        {
            var now = Environment.TickCount64;
            if (now - _lastScrollDiagTick < 350) return;
            _lastScrollDiagTick = now;
            CodeWF.Toolkit.Logging.Logger.Debug(
                $"滚动C pane={GetHashCode()} offset={PreviewScrollViewer.Offset.Y:F0} extent={PreviewScrollViewer.Extent.Height:F0} " +
                $"viewport={PreviewScrollViewer.Viewport.Height:F0} 可见={IsEffectivelyVisible}");
        };
        DetachedFromVisualTree += (_, _) => PreviewMarkdownViewer.TaskWriteBackRequested -= OnTaskWriteBackRequested;
        DetachedFromVisualTree += (_, _) => PreviewMarkdownViewer.TocEntryClicked -= OnTocEntryClicked;
        DetachedFromVisualTree += (_, _) => PreviewMarkdownViewer.LinkClicked -= OnPreviewLinkClicked;
        DetachedFromVisualTree += (_, _) => PreviewMarkdownViewer.LinkContextRequested -= OnPreviewLinkContextRequested;
        
        DetachedFromVisualTree += (_, _) =>
        {
            EventBus.Default.Unsubscribe(this);
            _outlineNavigation?.Dispose(); _outlineNavigation = null;
            _readingSample?.Dispose(); _readingSample = null;
            StopReadingRestore();
            _scrollRequestVersion++;
        };
        SetViewModel(DataContext as MarkdownPreviewViewModel);
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        SetViewModel(DataContext as MarkdownPreviewViewModel);
        StopWatchingDisplay();
        _displayHost = TopLevel.GetTopLevel(this);
        if (_displayHost is not null)
        {
            if (_displayHost.Screens is { } screens) screens.Changed += OnDisplayMetricsChanged;
            _displayHost.ScalingChanged += OnDisplayMetricsChanged;
            if (_displayHost is Window window) window.PositionChanged += OnDisplayMetricsChanged;
        }
        OnDisplayMetricsChanged(this, EventArgs.Empty);
        EventBus.Default.Subscribe(this);
        PreviewMarkdownViewer.TaskWriteBackRequested -= OnTaskWriteBackRequested;
        PreviewMarkdownViewer.TaskWriteBackRequested += OnTaskWriteBackRequested;
        PreviewMarkdownViewer.TocEntryClicked -= OnTocEntryClicked;
        PreviewMarkdownViewer.TocEntryClicked += OnTocEntryClicked;
        PreviewMarkdownViewer.LinkClicked -= OnPreviewLinkClicked;
        PreviewMarkdownViewer.LinkClicked += OnPreviewLinkClicked;
        PreviewMarkdownViewer.LinkContextRequested -= OnPreviewLinkContextRequested;
        PreviewMarkdownViewer.LinkContextRequested += OnPreviewLinkContextRequested;
        CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel.OscillatingEntry -= OnOscillatingEntry;
        CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel.OscillatingEntry += OnOscillatingEntry;
        
        DetachedFromVisualTree += (_, _) =>
            CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel.OscillatingEntry -= OnOscillatingEntry;
        
        PreviewMarkdownViewer.ScrollHost = PreviewScrollViewer;
    }

    
    private long _lastOscillationLogTick;
    private void OnOscillatingEntry(CodeWF.Avalonia.Markdown.Controls.WindowedStackPanel panel,
        (int Index, double Old, double New, string TypeName, string Classes) args)
    {
        var now = Environment.TickCount64;
        if (now - _lastOscillationLogTick < 500) return;
        _lastOscillationLogTick = now;
        CodeWF.Toolkit.Logging.Logger.Debug(
            $"高度振荡 idx={args.Index} {args.Old:F0}->{args.New:F0} type={args.TypeName} classes=[{args.Classes}]");
    }

    private long _lastWheelDiagTick;
    private long _lastScrollDiagTick;

    
    private void OnOutlinePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Vex.Modules.Shell.ViewModels.ShellOutlineViewModel.ShowOutlineNumbers)) return;
        if (sender is Vex.Modules.Shell.ViewModels.ShellOutlineViewModel outline)
        {
            PreviewMarkdownViewer.ShowTocNumbers = outline.ShowOutlineNumbers;
        }
    }

    
    
    private long _lastPreferenceTick;
    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        var now = Environment.TickCount64;
        if (now - _lastPreferenceTick < 200) return;
        _lastPreferenceTick = now;
        Dispatcher.UIThread.Post(() =>
        {
            
            
            PreviewMarkdownViewer.RerenderTocBlocks();
        }, DispatcherPriority.Background);
    }

    private void OnDisplayMetricsChanged(object? sender, EventArgs args)
    {
        if (_displayHost?.Screens?.ScreenFromVisual(this) is { } screen)
            _viewModel?.UpdateDisplayMetrics(screen.Bounds.Width, screen.Scaling);
        ApplyDocumentGeometry();
    }

    private void StopWatchingDisplay()
    {
        if (_displayHost is null) return;
        if (_displayHost.Screens is { } screens) screens.Changed -= OnDisplayMetricsChanged;
        _displayHost.ScalingChanged -= OnDisplayMetricsChanged;
        if (_displayHost is Window window) window.PositionChanged -= OnDisplayMetricsChanged;
        _displayHost = null;
    }

    
    
    private void OnPreviewLinkClicked(object? sender, MarkdownLinkClickEventArgs args)
    {
        args.Cancel = true;
        _ = App.Services.GetRequiredService<MarkdownLinkService>().OpenAsync(args.Url, args.RequiresConfirmation);
    }

    private void OnPreviewLinkContextRequested(object? sender, MarkdownLinkContextEventArgs args) =>
        MarkdownLinkContextMenu.Show(PreviewMarkdownViewer, args.Url, args.LinkText);

    private void OnTocEntryClicked(object? sender, int line) =>
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(
            new Vex.Core.Messaging.NavigateToLineCommand(line));

    private static void OnTaskWriteBackRequested(object? sender, CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownTaskWriteResult result)
    {
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new Core.Messaging.MarkdownTaskWriteBackCommand(
            result.Markdown,
            result.ChangedSpan.Start,
            result.ChangedSpan.Length));
    }

    private void OnDiagramEditCommitted(object? sender, CodeWF.Avalonia.Markdown.Mermaid.MermaidEditEventArgs args)
    {
        if (_viewModel?.Markdown != args.OriginalMarkdown) return;
        _savedReadingPosition = PreviewMarkdownViewer.SaveReadingPosition();
        QueueRestoreReadingPosition(args.Markdown);
        _viewModel.CommitDiagramEdit(args.OriginalMarkdown, args.Markdown, args.Start);
    }

    
    
    
    
    private void ApplyDiagramEditingAffordance()
    {
        if (_viewModel?.IsPresenting == true || _viewModel?.IsPreviewVisible != true) return;
        var editingEnabled = !IsReadingMode;
        if (_renderedDiagramEditingEnabled == editingEnabled) return;
        
        CodeWF.Avalonia.Markdown.Mermaid.MermaidEditing.CommitPendingEdits(PreviewMarkdownViewer);
        PreviewMarkdownViewer.Rerender();
        _renderedDiagramEditingEnabled = editingEnabled;
        QueueRestoreReadingPosition();
    }

    public void FlushDiagramEdits() => CodeWF.Avalonia.Markdown.Mermaid.MermaidEditing.CommitPendingEdits(PreviewMarkdownViewer);

    
    
    
    private void OnReadingPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_viewModel?.IsPresenting == true) return;
        _scrollRequestVersion++;
        _editorFollowTimer?.Dispose();
        _editorFollowTimer = null;
    }

    
    private void OnUserTakesOverScroll(object? sender, RoutedEventArgs e)
    {
        if (_viewModel?.IsPresenting == true) return;
        
        
        _scrollRequestVersion++;
        _editorFollowTimer?.Dispose();
        _editorFollowTimer = null;
        if (_outlineNavigation is not null)
        {
            _outlineNavigation.Dispose();
            _outlineNavigation = null;
        }
        if (_restoringScrollPosition) StopReadingRestore();
        _readingSample?.Dispose();
        _readingSample = null;
    }

    
    private void ArmReadingSampler()
    {
        _readingSample ??= DispatcherTimer.RunOnce(() =>
        {
            _readingSample = null;
            if (!IsEffectivelyVisible || _restoringScrollPosition || _outlineNavigation is not null
                || _viewModel?.IsPresenting == true) return;
            for (var y = 16d; y <= Math.Min(PreviewScrollViewer.Viewport.Height, 128); y += 16)
            {
                if (PreviewScrollViewer.TranslatePoint(new Point(PreviewScrollViewer.Viewport.Width / 2, y), PreviewMarkdownViewer) is { } probe
                    && PreviewMarkdownViewer.TryGetBlockAt(probe, out var hit))
                {
                    EventBus.Default.Publish(new MarkdownReadingPositionChangedCommand(hit.SourceLine));
                    return;
                }
            }
            if (PreviewMarkdownViewer.SaveReadingPosition() is { } anchor
                && anchor.BlockIndex < PreviewMarkdownViewer.CurrentModel.Blocks.Count)
                EventBus.Default.Publish(new MarkdownReadingPositionChangedCommand(
                    PreviewMarkdownViewer.CurrentModel.Blocks[anchor.BlockIndex].SyntaxBlock.Line + 1));
        }, TimeSpan.FromMilliseconds(80));
    }

    
    private void OnUserScrollFinished(object? sender, RoutedEventArgs e)
    {
        if (!_userScrolling) return;
        _userScrolling = false;
        if (_restoringScrollPosition || _outlineNavigation is not null || _viewModel?.IsPresenting == true) return;
        ArmReadingSampler();
    }

    private void OnPreviewScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_navDrivingOffset)
        {
            _navDrivingOffset = false;
        }
        else if (_outlineNavigation is not null && e.OffsetDelta != default)
        {
            
            
            _outlineNavigation.Dispose();
            _outlineNavigation = null;
        }
        if (_restoringScrollPosition || _outlineNavigation is not null || _viewModel?.IsPresenting == true)
        {
            return;
        }

        
        
        if (!_userScrolling)
        {
            ArmReadingSampler();
        }

        
        var now = Environment.TickCount64;
        if (now - _lastReadingPositionSampleTick < 200)
        {
            return;
        }

        _lastReadingPositionSampleTick = now;
        if (PreviewMarkdownViewer.SaveReadingPosition() is { } position)
        {
            _savedReadingPosition = position;
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        SetViewModel(DataContext as MarkdownPreviewViewModel);
    }

    private void SetViewModel(MarkdownPreviewViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Preferences.PreferencesChanged -= OnPreferencesChanged;
        }

        _viewModel = viewModel;

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Preferences.PreferencesChanged += OnPreferencesChanged;
            ApplyRemoteImageRefresh(_viewModel.RemoteImageRefreshVersion);
            QueueScrollToEditorPosition();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MarkdownPreviewViewModel.MaximumReadingWidth)) ApplyDocumentGeometry();
        if (e.PropertyName == nameof(MarkdownPreviewViewModel.Markdown) && _viewModel?.IsPresenting != true
            && _restoringScrollPosition && _restoreSource != _viewModel?.Markdown)
        {
            _restoringScrollPosition = false;
            _savedReadingPosition = null;
        }
        if (e.PropertyName == nameof(MarkdownPreviewViewModel.Markdown) && _viewModel?.IsPresenting == true)
        {
            var version = _scrollRequestVersion;
            Dispatcher.UIThread.Post(() =>
            {
                if (_viewModel?.IsPresenting == true && version == _scrollRequestVersion)
                    PreviewScrollViewer.Offset = default;
            }, DispatcherPriority.Loaded);
            return;
        }
        
        if (e.PropertyName == nameof(MarkdownPreviewViewModel.Markdown) && _presentationReadingPosition is not null)
            return;
        if (e.PropertyName is nameof(MarkdownPreviewViewModel.PreviewSourceLine)
            or nameof(MarkdownPreviewViewModel.Markdown))
        {
            QueueScrollToEditorPosition();
        }
        else if (e.PropertyName is nameof(MarkdownPreviewViewModel.RemoteImageRefreshVersion))
        {
            ApplyRemoteImageRefresh(_viewModel?.RemoteImageRefreshVersion ?? 0);
        }
        else if (e.PropertyName == nameof(MarkdownPreviewViewModel.IsPresenting))
        {
            _scrollRequestVersion++;
            if (_viewModel?.IsPresenting == true)
            {
                _presentationReadingPosition = PreviewMarkdownViewer.SaveReadingPosition();
                _presentationReadingSource = PreviewMarkdownViewer.CurrentModel.Source;
            }
            else
            {
                _savedReadingPosition = _viewModel?.Markdown == _presentationReadingSource ? _presentationReadingPosition : null;
                _presentationReadingPosition = null; _presentationReadingSource = null;
                
                
                if (_savedReadingPosition is not null) _restoringScrollPosition = true;
            }
            ApplyDocumentGeometry();
            if (_viewModel?.IsPresenting == true) { PreviewScrollViewer.Focus(); PreviewScrollViewer.Offset = default; }
            else QueueRestoreReadingPosition();
        }
        else if (e.PropertyName is nameof(MarkdownPreviewViewModel.PresentationZoom)
                 or nameof(MarkdownPreviewViewModel.TypographyTheme)
                 or nameof(MarkdownPreviewViewModel.TypographySize))
        {
            if (_viewModel?.IsPresenting == true)
            {
                var position = PreviewMarkdownViewer.SaveReadingPosition();
                ApplyDocumentGeometry();
                if (position is not null) Dispatcher.UIThread.Post(() =>
                {
                    if (_viewModel?.IsPresenting == true) PreviewMarkdownViewer.RestoreReadingPosition(position);
                }, DispatcherPriority.Loaded);
                return;
            }
            
            QueueRestoreReadingPosition();
        }
        else if (e.PropertyName == nameof(MarkdownPreviewViewModel.DocumentScale) && _viewModel?.IsPresenting != true)
        {
            
            
            
            if (!_restoringScrollPosition && PreviewMarkdownViewer.SaveReadingPosition() is { } anchor) _savedReadingPosition = anchor;
            ApplyDocumentGeometry();
            QueueRestoreReadingPosition();
        }
    }

    private void ApplyRemoteImageRefresh(int version)
    {
        if (version <= _appliedRefreshVersion)
        {
            return;
        }

        _appliedRefreshVersion = version;
        
        PreviewMarkdownViewer.RefreshRemoteImages();
    }

        [EventHandler]
    private void OnDocumentSwitched(MarkdownDocumentSwitchedCommand command)
    {
        StopReadingRestore();
        _outlineNavigation?.Dispose(); _outlineNavigation = null;
        _readingSample?.Dispose(); _readingSample = null;
        var version = ++_scrollRequestVersion;
        _savedReadingPosition = null;
        _lastReadingPositionSampleTick = 0;
        Dispatcher.UIThread.Post(() => { if (version == _scrollRequestVersion && _viewModel?.IsPresenting == false) PreviewScrollViewer.Offset = default; },
            DispatcherPriority.Loaded);
    }

    [EventHandler]
    private void OnNavigateToLine(NavigateToLineCommand command)
    {
        if (command.Sequence == _appliedNavigationSequence || _viewModel is null)
        {
            return;
        }

        _appliedNavigationSequence = command.Sequence;
        StopReadingRestore();
        _outlineNavigation?.Dispose();
        _readingSample?.Dispose(); _readingSample = null;
        _viewModel.PreviewSourceLine = command.Line;
        var version = ++_scrollRequestVersion;
        var source = _viewModel.Markdown;
        var attempts = 0;
        var stable = 0;
        
        _outlineNavigation = DispatcherTimer.Run(() =>
        {
            if (version != _scrollRequestVersion || source != _viewModel?.Markdown
                || !IsEffectivelyVisible || _viewModel.IsPresenting || ++attempts > 100)
            {
                _outlineNavigation = null;
                return false;
            }
            if (PreviewMarkdownViewer.CurrentModel.Source == source
                && PreviewMarkdownViewer.TryGetSourceLineBounds(command.Line, out var bounds)
                && PreviewMarkdownViewer.TranslatePoint(new Point(0, bounds.Top), PreviewScrollViewer) is { } target)
            {
                var limit = Math.Max(0, PreviewScrollViewer.Extent.Height - PreviewScrollViewer.Viewport.Height);
                var offset = Math.Clamp(PreviewScrollViewer.Offset.Y + target.Y - 14, 0, limit);
                stable = Math.Abs(offset - PreviewScrollViewer.Offset.Y) < 1 ? stable + 1 : 0;
                _navDrivingOffset = true;
                PreviewScrollViewer.Offset = new Vector(PreviewScrollViewer.Offset.X, offset);
                if (stable >= 3)
                {
                    _savedReadingPosition = PreviewMarkdownViewer.SaveReadingPosition();
                    _outlineNavigation = null;
                    return false;
                }
            }
            return true;
        }, TimeSpan.FromMilliseconds(50));
    }

    private void QueueRestoreReadingPosition(string? expectedSource = null)
    {
        if (_savedReadingPosition is null)
        {
            return;
        }

        _restoringScrollPosition = true;
        _restoreAttempts = 0;
        _restoreSettleQueued = false;
        _restoreSource = expectedSource ?? _viewModel?.Markdown;
        _scrollRequestVersion++;
        LayoutUpdated -= OnRestoreLayoutUpdated;
        LayoutUpdated += OnRestoreLayoutUpdated;
        Dispatcher.UIThread.Post(RestoreReadingPosition, DispatcherPriority.Background);
    }

    private void OnRestoreLayoutUpdated(object? sender, EventArgs e)
    {
        if (!_restoringScrollPosition) { LayoutUpdated -= OnRestoreLayoutUpdated; return; }
        if (_restoreQueued || PreviewMarkdownViewer.CurrentModel.Source != _restoreSource) return;
        _restoreQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            try { if (_restoringScrollPosition) RestoreReadingPosition(); }
            finally { _restoreQueued = false; }
        }, DispatcherPriority.Background);
    }

    private void RestoreReadingPosition()
    {
        if (_savedReadingPosition is not { } anchor)
        {
            StopReadingRestore();
            return;
        }

        
        
        if (PreviewMarkdownViewer.CurrentModel.Source != _restoreSource) return;
        if (ReadingAnchorLanded(anchor))
        {
            
            
            if (_restoreSettleQueued) return;
            _restoreSettleQueued = true;
            Dispatcher.UIThread.Post(() =>
            {
                _restoreSettleQueued = false;
                if (!_restoringScrollPosition) return;
                if (_savedReadingPosition is { } held && !ReadingAnchorLanded(held)) RestoreReadingPosition();
                else StopReadingRestore();
            }, DispatcherPriority.ContextIdle);
            return;
        }

        
        if (++_restoreAttempts >= MaxRestoreAttempts)
        {
            StopReadingRestore();
            return;
        }
        PreviewMarkdownViewer.RestoreReadingPosition(anchor);
    }

    private void StopReadingRestore()
    {
        _restoringScrollPosition = false;
        LayoutUpdated -= OnRestoreLayoutUpdated;
    }

    
    private bool ReadingAnchorLanded(CodeWF.Avalonia.Markdown.Controls.MarkdownViewer.MarkdownReadingPosition anchor) =>
        PreviewMarkdownViewer.SaveReadingPosition() is { } probe && probe.BlockIndex == anchor.BlockIndex
        && Math.Abs(probe.BlockRatio - anchor.BlockRatio) < .01;

    private void QueueScrollToEditorPosition()
    {
        if (_restoringScrollPosition || _outlineNavigation is not null || _userScrolling || _viewModel?.IsPresenting == true) return;
        var version = ++_scrollRequestVersion;
        _editorFollowTimer?.Dispose();
        
        
        _editorFollowTimer = DispatcherTimer.RunOnce(() =>
        {
            _editorFollowTimer = null;
            if (version == _scrollRequestVersion) ScrollToEditorPosition();
        }, TimeSpan.FromMilliseconds(80));
    }

    private void ScrollToEditorPosition()
    {
        if (_viewModel is null || _restoringScrollPosition || _userScrolling || _viewModel.IsPresenting)
        {
            return;
        }

        
        
        
        _scrollRequestVersion++;
        if (_outlineNavigation is not null)
        {
            _outlineNavigation.Dispose();
            _outlineNavigation = null;
        }

        
        if (PreviewMarkdownViewer.TryGetSourceLineBounds(_viewModel.PreviewSourceLine, out var bounds)
            && PreviewMarkdownViewer.TranslatePoint(new Point(0, bounds.Top), PreviewScrollViewer) is { } target)
        {
            
            
            
            const double margin = 24d;
            var viewport = PreviewScrollViewer.Viewport.Height;
            if (target.Y >= margin && target.Y <= viewport - margin) return;
            var scrollableHeight = Math.Max(0d, PreviewScrollViewer.Extent.Height - viewport);
            var offset = target.Y < margin
                ? PreviewScrollViewer.Offset.Y + target.Y - margin
                : PreviewScrollViewer.Offset.Y + target.Y - viewport + margin;
            PreviewScrollViewer.Offset = new Vector(0d, Math.Clamp(offset, 0d, scrollableHeight));
            return;
        }

        
        
        var height = Math.Max(0d, PreviewScrollViewer.Extent.Height - PreviewScrollViewer.Viewport.Height);
        PreviewScrollViewer.Offset = new Vector(
            0d,
            height * Math.Clamp(PreviewMarkdownViewer.GetSourceLineFallbackRatio(_viewModel.PreviewSourceLine), 0d, 1d));
        Dispatcher.UIThread.Post(
            () => PreviewMarkdownViewer.TryGetSourceLineBounds(_viewModel.PreviewSourceLine, out _),
            DispatcherPriority.Background);
    }
}
