using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reactive.Linq;
using System.Runtime.InteropServices;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using CodeWF.Avalonia.MindView.Controls;
using CodeWF.Avalonia.MindView.Markdown;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Modules.Shell.ViewModels;
using Vex.Core.Models;

namespace Vex.Modules.Workspace.Views;

public partial class MarkdownMindMapHost : UserControl
{
    public Control GuideSettingsTarget => SettingsTarget;
    private ShellWorkbenchViewModel? _workbench;
    private bool _applyingMapZoom;
    private int? _renamingStart;
    private MarkdownMindMapNode? _pendingDeleteNode;
    private (bool Paragraphs, bool Lists, bool Code, bool Tables)? _savedVisibility;
    private Vex.Core.Services.EditorPreferences? _pinPreferences;
    
    private Flyout? _styleFlyout;
    private ContentControl? _styleFlyoutHost;
    private MarkdownMindMapView.ViewportState _preStyleFlyoutViewport;
    private bool _styleFlyoutViewportSaved;
    private IDisposable? _styleFlyoutCollapseTimer;
    private TextBlock? _styleBadge;
    private ShellWorkbenchViewModel? _badgeWorkbench;

    public MarkdownMindMapHost()
    {
        InitializeComponent();
        
        MapEditingToolbar.ZIndex = 1;
        InspectorView.ChapterCommandRequested += ExecuteChapter;
        InspectorView.CanvasFocusRequested += () => Map.Focus();
        DataContextChanged += OnMapPinContextChanged;
        DataContextChanged += OnStyleBadgeContextChanged;
        
        BuildMapStyleFlyout();
    }

    private void OnMapPinContextChanged(object? sender, EventArgs e)
    {
        if (_pinPreferences is not null)
        {
            _pinPreferences.PreferencesChanged -= OnMapPinPreferenceChanged;
            _pinPreferences = null;
        }
        if (DataContext is MainWindowViewModel vm)
        {
            _pinPreferences = vm.Workbench.Preferences;
            _pinPreferences.PreferencesChanged += OnMapPinPreferenceChanged;
        }
        ApplyMapPin();
    }

    private void OnMapPinPreferenceChanged(object? sender, EventArgs e) => ApplyMapPin();

    private void OnStyleBadgeContextChanged(object? sender, EventArgs e)
    {
        if (_badgeWorkbench is not null) { _badgeWorkbench.PropertyChanged -= OnStyleBadgePropertyChanged; _badgeWorkbench = null; }
        if (DataContext is MainWindowViewModel vm)
        {
            _badgeWorkbench = vm.Workbench;
            _badgeWorkbench.PropertyChanged += OnStyleBadgePropertyChanged;
        }
        SyncStyleBadge();
    }

    private void OnStyleBadgePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellWorkbenchViewModel.MindMapLayout) or nameof(ShellWorkbenchViewModel.MindMapStyle)) SyncStyleBadge();
    }

        private void SyncStyleBadge()
    {
        if (_badgeWorkbench is null || _styleBadge is null) return;
        _styleBadge.Text = _badgeWorkbench.MindMapLayoutLabel + " · " + _badgeWorkbench.MindMapStyleLabel;
    }

        private void ApplyStyleFlyoutAvoidance()
    {
        if (_styleFlyoutHost is null) return;
        var presenter = _styleFlyoutHost.GetVisualAncestors().OfType<FlyoutPresenter>().FirstOrDefault();
        if (presenter is null) return;
        var frame = (Control?)presenter.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "LayoutRoot") ?? presenter;
        var presenterTopLeft = frame.TranslatePoint(default, this);
        if (presenterTopLeft is not { } point) return;
        var mapTopLeft = Map.TranslatePoint(default, this) ?? default;
        _styleFlyoutViewportSaved = true;
        _preStyleFlyoutViewport = Map.CaptureViewport();
        var occludedBottom = point.Y + frame.Bounds.Height - mapTopLeft.Y;
        if (occludedBottom > 0)
            Map.RestoreViewport(_preStyleFlyoutViewport with { Y = _preStyleFlyoutViewport.Y + occludedBottom / 2 });
    }

    private void OnStyleFlyoutClosed(object? sender, EventArgs e)
    {
        _styleFlyoutCollapseTimer?.Dispose();
        _styleFlyoutCollapseTimer = null;
        if (!_styleFlyoutViewportSaved) return;
        _styleFlyoutViewportSaved = false;
        Map.RestoreViewport(_preStyleFlyoutViewport);
    }

        private void ScheduleStyleFlyoutCollapse()
    {
        _styleFlyoutCollapseTimer?.Dispose();
        _styleFlyoutCollapseTimer = DispatcherTimer.RunOnce(() => _styleFlyout?.Hide(), TimeSpan.FromMilliseconds(650));
    }

        private void ApplyMapPin()
    {
        var pinned = _pinPreferences?.PinMapToolbar ?? true;
        Grid.SetRow(MapEditingToolbar, pinned ? 0 : 1);
        MapEditingToolbar.VerticalAlignment = pinned ? Avalonia.Layout.VerticalAlignment.Stretch : Avalonia.Layout.VerticalAlignment.Top;
        MapEditingToolbar.Classes.Set("floating", !pinned);
    }


        private void BuildMapStyleFlyout()
    {
        
        var title = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        var icon = new Avalonia.Controls.Shapes.Path
        {
            Classes = { "wb-icon" }, Width = 12, Height = 12, Stretch = Stretch.Uniform,
            StrokeThickness = 1.7, VerticalAlignment = VerticalAlignment.Center
        };
        icon.Bind(Avalonia.Controls.Shapes.Path.DataProperty, icon.GetResourceObservable("WBMapIcon"));
        var button = new Button
        {
            Classes = { "wb-quiet", "map-tool", "map-appearance-trigger" },
            FontSize = 12, MinHeight = 32, Padding = new Thickness(8, 4), CornerRadius = new CornerRadius(4),
            FontFamily = new FontFamily("Microsoft YaHei UI, PingFang SC, Noto Sans CJK SC, Segoe UI"),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children =
                {
                    icon,
                    title,
                    new Avalonia.Controls.Shapes.Path { Classes = { "expand-chevron" }, Data = Avalonia.Media.Geometry.Parse("M6 9L12 15L18 9") },
                },
            },
        };
        
        MapEditingToolbar.Padding = new Thickness(10, 1.5);
        
        if (new CodeWF.Avalonia.Lang.MarkupExtensions.I18nBinding(VexL.WBMapStyleButton).ProvideValue(null!) is Avalonia.Data.BindingBase mapStyleBinding)
        {
            button.Bind(ToolTip.TipProperty, mapStyleBinding);
        }
        _styleBadge = title;
        
        
        var panel = new StackPanel { Spacing = 0, Width = 498 };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 8) };
        var headerTitle = new TextBlock { FontWeight = Avalonia.Media.FontWeight.SemiBold, FontSize = 13, LineHeight = 20.8, VerticalAlignment = VerticalAlignment.Center };
        var closeButton = new Button { Classes = { "vex-dismiss" }, Content = "×", Width = 28, Height = 28, MinHeight = 0, MinWidth = 0, FontSize = 19, Padding = new Thickness(0) };
        header.Children.Add(headerTitle); Grid.SetColumn(closeButton, 1); header.Children.Add(closeButton);
        panel.Children.Add(header);

        
        var layoutCards = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10, RowSpacing = 10, Margin = new Thickness(2) };
        var styleCards = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10, RowSpacing = 10, Margin = new Thickness(2) };
        var body = new StackPanel { Spacing = 0 };
        var scroll = new ScrollViewer { Content = body, Padding = new Thickness(2), MaxHeight = 180, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        panel.Children.Add(scroll);

        var flyoutHost = new ContentControl();
        var flyout = new Flyout { Content = flyoutHost, Placement = PlacementMode.BottomEdgeAlignedRight, HorizontalOffset = 32, VerticalOffset = -12 };
        _styleFlyout = flyout; _styleFlyoutHost = flyoutHost;
        
        MapToolsRight.Children.Insert(MapToolsRight.Children.IndexOf(MapSourceButton) + 1, button);
        closeButton.Click += (_, _) => flyout.Hide();
        
        flyout.Opened += (_, _) => Dispatcher.UIThread.Post(ApplyStyleFlyoutAvoidance, DispatcherPriority.Loaded);
        flyout.Closed += OnStyleFlyoutClosed;

        StackPanel? styleStep = null;
        IDisposable? nudgeTimer = null;
        
        void NudgeStyle()
        {
            if (styleStep is null) return;
            styleStep.Classes.Add("map-step-nudge");
            nudgeTimer?.Dispose();
            nudgeTimer = DispatcherTimer.RunOnce(() => styleStep.Classes.Remove("map-step-nudge"), TimeSpan.FromMilliseconds(900));
        }

        Action refresh = null!; 
        refresh = () =>
        {
            if (DataContext is not MainWindowViewModel shell) return;
            var vm = shell.Workbench;
            string T(string key) => CodeWF.Toolkit.Lang.I18nManager.Instance.GetResource(key) ?? key;
            headerTitle.Text = T(VexL.WBMapStyleButton);
            layoutCards.Children.Clear(); styleCards.Children.Clear();
            layoutCards.RowDefinitions.Clear(); styleCards.RowDefinitions.Clear();
            
            body.Children.Clear();
            body.Children.Add(BuildStepLabel("1", T(VexL.MapStepLayout), string.Empty));
            body.Children.Add(layoutCards);
            styleStep = BuildStepLabel("2", T(VexL.MapStepStyle), string.Empty);
            styleStep.Margin = new Thickness(0, 14, 0, 9);
            body.Children.Add(styleStep);
            body.Children.Add(styleCards);
            
            var cards = new List<(Button Card, Func<bool> IsSelected)>();
            void AddCard(Grid host, string label, string key, string shape, string style, string? purpose, Func<bool> selected, Action apply)
            {
                
                var card = new Button { Classes = { "map-choice" }, Content = BuildStyleCard(label, shape, style, purpose), Name = (host == layoutCards ? "MapChoiceLayout_" : "MapChoiceStyle_") + key };
                Avalonia.Automation.AutomationProperties.SetName(card, purpose is null ? label : label + "：" + purpose);
                card.Click += (_, _) => { var layout = host == layoutCards; apply(); refresh(); if (layout) NudgeStyle(); else ScheduleStyleFlyoutCollapse(); }; 
                Grid.SetColumn(card, host.Children.Count % 3);
                if (host.Children.Count % 3 == 0) host.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                Grid.SetRow(card, host.RowDefinitions.Count - 1);
                host.Children.Add(card);
                cards.Add((card, selected));
            }
            void Sync() { foreach (var (card, selected) in cards) card.Classes.Set("map-choice-on", selected()); }
            foreach (var key in ShellWorkbenchViewModel.MindMapLayoutKeys)
            {
                var captured = key;
                AddCard(layoutCards, ShellWorkbenchViewModel.MindMapLayoutKeyLabel(key), key,
                    key, vm.MindMapStyle, null,
                    () => vm.MindMapLayout == captured, () => vm.MindMapLayout = captured);
            }
            foreach (var key in ShellWorkbenchViewModel.MindMapStyleKeys)
            {
                var captured = key;
                AddCard(styleCards, ShellWorkbenchViewModel.MindMapStyleKeyLabel(key), key,
                    vm.MindMapLayout, key, ShellWorkbenchViewModel.MindMapStyleKeyPurpose(key),
                    () => vm.MindMapStyle == captured, () => vm.MindMapStyle = captured);
            }
            SyncStyleBadge();
            Sync();
        };
        flyout.FlyoutPresenterClasses.Add("map-appearance-popover");
        flyout.Opening += (_, _) => { refresh(); flyoutHost.Content = panel; };
        button.Flyout = flyout;
        Map.NodeSelected += (_, node) =>
        {
            if (_workbench?.IsPresenting == true) return;
            FlushInspector();
            if (DataContext is not MainWindowViewModel vm) return;
            vm.Workbench.ShowMapSettings = false;
            vm.Workbench.SelectedNode = node;
        };
        Map.SourceRequested += (_, node) =>
        {
            if (_workbench?.IsPresenting == true)
            {
                var section = _workbench.PresentationSections.LastOrDefault(section => section.Start <= node.SourceStart) ?? _workbench.PresentationSections.FirstOrDefault();
                if (section is not null) { _workbench.NavigatePresentation(section.Index); _workbench.ShowPresentationDocument(); }
            }
            else (DataContext as MainWindowViewModel)?.Workbench.LocateSource(node);
        };
        Map.ChapterActionRequested += (_, action) => { if (_workbench is null) return; _workbench.SelectedNode = action.Node; if (action.Action == "rename") BeginRename(action.Node); else ExecuteChapter(action.Action); };
        Map.ChapterMoveRequested += (_, move) => { FlushInspector(); _workbench?.MoveChapter(move.Node.SourceStart, move.Target.SourceStart, move.Position); };
        Map.ZoomChanged += (_, _) => PublishMapZoom();
        Map.VisibleNodesChanged += (_, _) => { if (DataContext is MainWindowViewModel vm) vm.Workbench.VisibleNodeCount = Map.VisibleNodeCount; };
        DataContextChanged += (_, _) => AttachWorkbench();
        AttachedToVisualTree += (_, _) => { EventBus.Default.Subscribe(this); AttachWorkbench(); };
        DetachedFromVisualTree += (_, _) => { EventBus.Default.Unsubscribe(this); if (_workbench is not null) _workbench.PropertyChanged -= WorkbenchChanged; _workbench = null; };
        SizeChanged += (_, _) =>
        {
            
            
            var rowBase = MapToolsRow.DesiredSize.Width - MapToolsRight.Margin.Left;
            MapToolsRight.Margin = new Thickness(Math.Max(0, MapToolsScroll.Bounds.Width - rowBase), 0, 0, 0);
            SettingsTarget.MaxHeight = Math.Max(100, Bounds.Height - 74);
            var wide = TopLevel.GetTopLevel(this)?.ClientSize.Width > 1100;
            SettingsTarget.Margin = new Thickness(12, 13, wide ? 120 : 12, 18);
            
            scroll.MaxHeight = Math.Max(180, Bounds.Height - 96);
        };
        Map.Bind(CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView.AccentColorProperty, this.GetResourceObservable("StudioAccentColor").Select(r => r is Color color ? color : Colors.MediumPurple));
        Map.Bind(CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView.SuccessColorProperty, this.GetResourceObservable("VexSuccessBrush").Select(r => r is ISolidColorBrush b ? b.Color : Colors.SeaGreen));
        Map.Bind(CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView.WarningColorProperty, this.GetResourceObservable("VexWarningBrush").Select(r => r is ISolidColorBrush b ? b.Color : Colors.Orange));
        Map.Bind(CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView.DangerColorProperty, this.GetResourceObservable("VexDangerBrush").Select(r => r is ISolidColorBrush b ? b.Color : Colors.Red));
        MapDotGrid.Bind(Border.BackgroundProperty, this.GetResourceObservable("VexAccentBrush").Select(MapDotGridBrush));
        PropertyChanged += (_, e) =>
        {
            if (e.Property.Name == "IsVisible" && IsVisible)
                Avalonia.Threading.Dispatcher.UIThread.Post(Map.EnsureViewport, Avalonia.Threading.DispatcherPriority.Render);
        };
    }

        [EventHandler]
    public void ApplyMarkdownTextChanged(MarkdownTextChangedCommand command)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyMarkdownTextChanged(command));
            return;
        }
        Map.UpdateFocusLine(command.CaretLine);
    }
        private static readonly ConcurrentDictionary<Color, IImageBrushSource> DotTiles = new();

    private static IBrush MapDotGridBrush(object? resource) => new ImageBrush
    {
        TileMode = TileMode.Tile,
        Source = DotTiles.GetOrAdd(resource is ISolidColorBrush accent ? accent.Color : Colors.Gray, CreateDotTile),
        DestinationRect = new RelativeRect(0, 0, 22, 22, RelativeUnit.Absolute),
    };

    private static IImageBrushSource CreateDotTile(Color accent)
    {
        const int size = 22;
        var buffer = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                float coverage = 0;
                for (var sy = 0; sy < 4; sy++)
                {
                    for (var sx = 0; sx < 4; sx++)
                    {
                        var dx = x + (sx + .5f) / 4 - size / 2f;
                        var dy = y + (sy + .5f) / 4 - size / 2f;
                        coverage += Math.Clamp((.9f - MathF.Sqrt(dx * dx + dy * dy)) / .25f, 0, 1);
                    }
                }
                var alpha = coverage / 16 * .18f;
                var offset = (y * size + x) * 4;
                
                buffer[offset] = (byte)(accent.B * alpha);
                buffer[offset + 1] = (byte)(accent.G * alpha);
                buffer[offset + 2] = (byte)(accent.R * alpha);
                buffer[offset + 3] = (byte)(alpha * 255);
            }
        }
        var tile = new WriteableBitmap(new PixelSize(size, size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var framebuffer = tile.Lock())
        {
            Marshal.Copy(buffer, 0, framebuffer.Address, buffer.Length);
        }
        return tile;
    }
    
    public Control DetachConfirmation()
    {
        if (ChapterDeleteLayer.Parent is Panel host) host.Children.Remove(ChapterDeleteLayer);
        return ChapterDeleteLayer;
    }
    private void AttachWorkbench()
    {
        if (_workbench is not null) _workbench.PropertyChanged -= WorkbenchChanged;
        _workbench = (DataContext as MainWindowViewModel)?.Workbench;
        if (_workbench is not null) _workbench.PropertyChanged += WorkbenchChanged;
        Map.IsChapterEditingEnabled = _workbench?.IsPresenting != true;
        ApplyMapZoom(ActiveMapScale());
        RefreshInspector();
        RefreshHeadingsOnly();
    }

        private double ActiveMapScale() => _workbench is { } state
        ? state.PresentationMap ? state.PresentationMapScale : state.MapZoomPercent / 100
        : 1;

    private void PublishMapZoom()
    {
        if (_applyingMapZoom || _workbench is not { } state) return;
        if (state.PresentationMap) state.PresentationMapScale = Map.Zoom;
        else state.MapZoomPercent = Map.Zoom * 100;
    }

    private void ApplyMapZoom(double scale)
    {
        if (Math.Abs(Map.Zoom - scale) < .005) return;
        _applyingMapZoom = true;
        try { Map.SetZoom(scale); }
        finally { _applyingMapZoom = false; }
    }

    private void WorkbenchChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellWorkbenchViewModel.IsPresenting))
        { Map.IsChapterEditingEnabled = _workbench?.IsPresenting != true; }
        if (e.PropertyName is nameof(ShellWorkbenchViewModel.MapZoomPercent) or nameof(ShellWorkbenchViewModel.PresentationMapScale) or nameof(ShellWorkbenchViewModel.PresentationMap))
            ApplyMapZoom(ActiveMapScale());
        if (e.PropertyName == nameof(ShellWorkbenchViewModel.SelectedNode))
        { Map.SelectNode(_workbench?.SelectedNode?.Id); RefreshInspector(); }
        if (e.PropertyName is nameof(ShellWorkbenchViewModel.ShowParagraphs) or nameof(ShellWorkbenchViewModel.ShowLists) or nameof(ShellWorkbenchViewModel.ShowCode) or nameof(ShellWorkbenchViewModel.ShowTables))
            RefreshHeadingsOnly();
    }
    private void RefreshInspector() => InspectorView.Refresh();
    public void FlushInspector() => InspectorView.Flush();
    private void ChapterClick(object? sender, RoutedEventArgs e) { if (sender is Button { Tag: string command }) ExecuteChapter(command); }
    private void ExecuteChapter(string command)
    {
        FlushInspector();
        if (command == "delete")
        {
            if (_workbench?.IsChapterSelected != true || ReferenceEquals(_workbench.SelectedNode, _workbench.Root)) return;
            _pendingDeleteNode = _workbench.SelectedNode;
            DeleteChapterName.Text = _workbench.SelectedTitle; KeepChapterContent.IsChecked = false;
            ChapterDeleteLayer.IsVisible = true; CancelDeleteChapter.Focus(); return;
        }
        _workbench?.ExecuteChapter(command);
        if (command is "child" or "sibling") Dispatcher.UIThread.Post(InspectorView.FocusTitle, DispatcherPriority.Background);
    }
    private void BeginRename(MarkdownMindMapNode node)
    {
        if (node.Kind != MarkdownMindMapNodeKind.Heading || Map.GetNodeBounds(node.Id) is not { } rect) return;
        _renamingStart = node.SourceStart; InlineChapterTitle.Text = _workbench?.ChapterTitle;
        InlineChapterTitle.Width = Math.Max(130, rect.Width - 16);
        Canvas.SetLeft(InlineChapterTitle, Math.Clamp(rect.X + 8, 4, Math.Max(4, Map.Bounds.Width - InlineChapterTitle.Width - 4)));
        Canvas.SetTop(InlineChapterTitle, Math.Clamp(rect.Center.Y - 15, 4, Math.Max(4, Map.Bounds.Height - 34)));
        RenameLayer.IsVisible = true; InlineChapterTitle.Focus(); InlineChapterTitle.SelectAll();
    }
    private void EndRename(bool commit)
    {
        var start = _renamingStart; _renamingStart = null;
        if (commit && start is not null && _workbench?.SelectedNode?.SourceStart == start) _workbench.CommitChapterTitle(InlineChapterTitle.Text ?? "");
        RenameLayer.IsVisible = false;
    }
    private void InlineTitleKeyDown(object? sender, KeyEventArgs e)
    { if (e.Key is Key.Enter or Key.Escape) { EndRename(e.Key == Key.Enter); Map.Focus(); e.Handled = true; } }
    private void InlineTitleLostFocus(object? sender, RoutedEventArgs e) => EndRename(true);
    public bool HandleEscape()
    {
        if (RenameLayer.IsVisible) { EndRename(false); Map.Focus(); return true; }
        if (ChapterDeleteLayer.IsVisible) { _pendingDeleteNode = null; ChapterDeleteLayer.IsVisible = false; Map.Focus(); return true; }
        return false;
    }
    private void CancelDeleteClick(object? sender, RoutedEventArgs e) { _pendingDeleteNode = null; ChapterDeleteLayer.IsVisible = false; Map.Focus(); }
    private void ConfirmDeleteClick(object? sender, RoutedEventArgs e)
    {
        var target = _pendingDeleteNode; _pendingDeleteNode = null;
        _workbench?.DeleteChapter(KeepChapterContent.IsChecked == true, target);
        ChapterDeleteLayer.IsVisible = false; Map.Focus();
    }
    private void HeadingsOnlyClick(object? sender, RoutedEventArgs e)
    {
        if (_workbench is not { } state) return;
        var only = HeadingsOnlyButton.IsChecked == true;
        if (only) { _savedVisibility = (state.ShowParagraphs, state.ShowLists, state.ShowCode, state.ShowTables); state.ShowParagraphs = state.ShowLists = state.ShowCode = state.ShowTables = false; }
        else { var saved = _savedVisibility ?? (false, false, false, false); state.ShowParagraphs = saved.Item1; state.ShowLists = saved.Item2; state.ShowCode = saved.Item3; state.ShowTables = saved.Item4; }
    }
    private void RefreshHeadingsOnly()
    {
        if (_workbench is { } state) HeadingsOnlyButton.IsChecked = !state.ShowParagraphs && !state.ShowLists && !state.ShowCode && !state.ShowTables;
    }
    [EventHandler]
    public void NavigateTo(NavigateToLineCommand command)
    {
        if (_workbench?.IsMapVisible != true || _workbench.Root is null) return;
        var nodes = Flatten(_workbench.Root);
        var node = nodes.Where(n => n.Kind == MarkdownMindMapNodeKind.Heading && n.SourceLine <= command.Line).OrderByDescending(n => n.SourceLine).FirstOrDefault() ?? _workbench.Root;
        Map.RevealNode(node.Id);
        static IEnumerable<MarkdownMindMapNode> Flatten(MarkdownMindMapNode n) { yield return n; foreach (var c in n.Children) foreach (var d in Flatten(c)) yield return d; }
    }
    public void ZoomPresentation(bool increase) { if (increase) Map.ZoomIn(); else Map.ZoomOut(); }
        public void FitMap() => Map.Fit();

        public void CenterMap() => Map.CenterOnRoot();
    private void ExpandClick(object? sender, RoutedEventArgs e) => Map.ExpandAll();
    private void CollapseClick(object? sender, RoutedEventArgs e)
    {
        if (HasCollapsed(Map.Root)) Map.ExpandAll(); else Map.CollapseAll();
        CollapseBranchesButton.Content = WorkbenchText.Get(HasCollapsed(Map.Root) ? "WBExpand" : "WBCollapse");
        static bool HasCollapsed(MarkdownMindMapNode? node) => node is not null && (node.IsCollapsed || node.Children.Any(HasCollapsed));
    }

        private IBrush? ThemeBrush(string key) => this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;

        private static readonly Dictionary<string, (double W, double H, Rect[] Nodes, string[] Links)> MapGlyphs = new()
    {
        ["right"] = (404, 280,
            new[] { new Rect(40, 117, 52, 22), new Rect(164, 71, 52, 22), new Rect(164, 163, 52, 22), new Rect(288, 48, 52, 22), new Rect(288, 94, 52, 22), new Rect(288, 140, 52, 22), new Rect(288, 186, 52, 22) },
            new[] { "M92,128 C128,128 128,82 164,82", "M92,128 C128,128 128,174 164,174", "M216,82 C252,82 252,59 288,59", "M216,82 C252,82 252,105 288,105", "M216,174 C252,174 252,151 288,151", "M216,174 C252,174 252,197 288,197" }),
        ["balanced"] = (652, 188,
            new[] { new Rect(288, 71, 52, 22), new Rect(412, 71, 52, 22), new Rect(164, 71, 52, 22), new Rect(536, 48, 52, 22), new Rect(536, 94, 52, 22), new Rect(40, 48, 52, 22), new Rect(40, 94, 52, 22) },
            new[] { "M340,82 C376,82 376,82 412,82", "M288,82 C252,82 252,82 216,82", "M464,82 C500,82 500,59 536,59", "M464,82 C500,82 500,105 536,105", "M164,82 C128,82 128,59 92,59", "M164,82 C128,82 128,105 92,105" }),
        ["radial"] = (549.5, 443.9,
            new[] { new Rect(236.8, 199, 52, 22), new Rect(360.8, 199, 52, 22), new Rect(112.8, 199, 52, 22), new Rect(433.5, 48, 52, 22), new Rect(433.5, 349.9, 52, 22), new Rect(40, 349.9, 52, 22), new Rect(40, 48, 52, 22) },
            new[] { "M288.75,209.97 L360.75,209.97", "M236.75,209.97 L164.75,209.97", "M392.05,198.97 L454.20,70", "M392.05,220.97 L454.20,349.95", "M133.45,220.97 L71.30,349.95", "M133.45,198.97 L71.30,70" }),
        ["down"] = (384, 346,
            new[] { new Rect(154, 48, 52, 22), new Rect(78, 150, 52, 22), new Rect(230, 150, 52, 22), new Rect(40, 252, 52, 22), new Rect(116, 252, 52, 22), new Rect(192, 252, 52, 22), new Rect(268, 252, 52, 22) },
            new[] { "M180,70 C180,110 104,110 104,150", "M180,70 C180,110 256,110 256,150", "M104,172 C104,212 66,212 66,252", "M104,172 C104,212 142,212 142,252", "M256,172 C256,212 218,212 218,252", "M256,172 C256,212 294,212 294,252" }),
        ["outline"] = (284, 382,
            new[] { new Rect(40, 48, 52, 22), new Rect(104, 88, 52, 22), new Rect(104, 208, 52, 22), new Rect(168, 128, 52, 22), new Rect(168, 168, 52, 22), new Rect(168, 248, 52, 22), new Rect(168, 288, 52, 22) },
            new[] { "M56,70 V99 H104", "M56,70 V219 H104", "M120,110 V139 H168", "M120,110 V179 H168", "M120,230 V259 H168", "M120,230 V299 H168" }),
        ["fishbone"] = (652, 590,
            new[] { new Rect(536, 272, 52, 22), new Rect(78, 150, 52, 22), new Rect(306, 394, 52, 22), new Rect(40, 48, 52, 22), new Rect(116, 48, 52, 22), new Rect(268, 496, 52, 22), new Rect(344, 496, 52, 22) },
            new[] { "M168,283 H536", "M168,283 L104,172", "M396,283 L332,394", "M104,150 C104,110 66,110 66,70", "M104,150 C104,110 142,110 142,70", "M332,416 C332,456 294,456 294,496", "M332,416 C332,456 370,456 370,496" }),
    };

        private static StackPanel BuildStepLabel(string badge, string title, string hint)
    {
        var label = new StackPanel
        {
            Classes = { "map-step-label" },
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            Margin = new Thickness(0, 0, 0, 9),
        };
        label.Children.Add(new Border { Classes = { "map-step-badge" }, Child = new TextBlock { Classes = { "map-step-badge-text" }, Text = badge, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        label.Children.Add(new TextBlock { Classes = { "map-step-text" }, Text = title, VerticalAlignment = VerticalAlignment.Center });
        
        if (hint.Length > 0) label.Children.Add(new TextBlock { Classes = { "map-step-hint" }, Text = hint, VerticalAlignment = VerticalAlignment.Center });
        return label;
    }

    private Control BuildStyleCard(string label, string shape, string style, string? purpose)
    {
        var accent = ThemeBrush("VexAccentBrush") ?? Brushes.Purple;
        var paperBrush = ThemeBrush("VexPanelBackgroundBrush") ?? Brushes.Transparent;
        var foreground = ThemeBrush("VexEditorForegroundBrush") ?? Brushes.Black;
        var muted = ThemeBrush("VexMutedBrush") ?? Brushes.Gray;
        var paper = SolidColor(paperBrush, Colors.Transparent);
        var accentColor = SolidColor(accent, Colors.Purple);
        var branch = new[]
        {
            accentColor,
            Tint(accentColor, SolidColor(ThemeBrush("VexSuccessBrush") ?? muted, Colors.Green), 0.4),
            Tint(accentColor, SolidColor(ThemeBrush("VexWarningBrush") ?? muted, Colors.Orange), 0.45),
            SolidColor(muted, Colors.Gray),
        };
        if (style == "colorful" && this.TryFindResource("CodeWFMindViewDefaultPalette", ActualThemeVariant, out var palette) && palette is string paletteText)
        {
            var colors = new List<Color>();
            foreach (var value in paletteText.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (Color.TryParse(value, out var color)) colors.Add(color);
            if (colors.Count > 0) branch = colors.ToArray();
        }
        var colorful = style == "colorful";
        var mono = style == "mono";
        var hollowRoot = style == "outline";
        var capsule = style == "capsule";
        var veined = style == "underline";
        var glyph = MapGlyphs.TryGetValue(shape, out var found) ? found : MapGlyphs["right"];
        var canvas = new Canvas { Width = glyph.W, Height = glyph.H };
        for (var i = 0; i < glyph.Links.Length; i++)
            canvas.Children.Add(new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(glyph.Links[i]),
                Stroke = colorful ? new SolidColorBrush(branch[i % branch.Length]) : mono ? foreground : accent,
                StrokeThickness = 2,
                Opacity = colorful ? 1 : 0.6,
                RenderTransform = new TranslateTransform(12, 12),
            });
        for (var i = 0; i < glyph.Nodes.Length; i++)
        {
            var node = glyph.Nodes[i];
            var root = i == 0;
            var color = colorful && !root
                ? new SolidColorBrush(Tint(branch[i % branch.Length], SolidColor(foreground, Colors.Black), .24))
                : mono ? foreground : accent;
            Control piece = veined && !root
                ? new Avalonia.Controls.Shapes.Rectangle { Width = node.Width, Height = 2, Fill = color }
                : new Avalonia.Controls.Shapes.Rectangle
                {
                    Width = node.Width,
                    Height = node.Height,
                    RadiusX = capsule ? 12 : 4,
                    RadiusY = capsule ? 12 : 4,
                    Stroke = color,
                    StrokeThickness = root && hollowRoot ? 3 : colorful && !root ? 1.5 : 2,
                    Fill = root
                        ? mono ? foreground : hollowRoot ? paperBrush : accent
                        : colorful ? new SolidColorBrush(branch[i % branch.Length])
                        : capsule ? new SolidColorBrush(Tint(paper, accentColor, 0.12))
                        : paperBrush,
                };
            Canvas.SetLeft(piece, node.X + 12);
            Canvas.SetTop(piece, veined && !root ? node.Bottom + 11 : node.Y + 12);
            canvas.Children.Add(piece);
        }
        var mini = new Border { Classes = { "map-choice-mini" }, Child = new Viewbox { Child = canvas, Stretch = Stretch.Uniform } };
        var name = new TextBlock { Classes = { "map-choice-label" }, Text = label };
        
        return new Grid { Children = { mini, name } };
    }

    private static Color SolidColor(IBrush brush, Color fallback) => brush is ISolidColorBrush solid ? solid.Color : fallback;

    private static Color Tint(Color background, Color overlay, double amount) => Color.FromArgb(
        background.A,
        (byte)(background.R + (overlay.R - background.R) * amount),
        (byte)(background.G + (overlay.G - background.G) * amount),
        (byte)(background.B + (overlay.B - background.B) * amount));

}
