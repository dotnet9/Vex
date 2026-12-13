using CodeWF.Avalonia.Controls.Helpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Controls.Controls;
using Vex.Core.Models;
using Vex.Modules.Shell.ViewModels;
using System.ComponentModel;

namespace Vex.Modules.Shell.Views;

public sealed class WorkspaceViewController
{
    private readonly MainWindow _window;
    private readonly Grid _surface;
    private readonly Dictionary<string, Border> _frames = [];
    private readonly Dictionary<string, Border> _headers = [];
    private readonly Dictionary<string, CodeWFWindow> _floating = [];
    private readonly StackPanel _shelf;
    private MainWindowViewModel? _vm;
    private Vex.Core.Services.EditorPreferences? _pinPreferences;
    private bool _arranging;
    private bool _closing;
    private StackPanel? _renderCaption;
    private TextBlock? _renderLabel;
    private TextBlock? _renderTypographyPrefix;
    private TextBlock? _renderTypographyName;
    private Button? _renderTypographyTrigger;
    private Grid? _editorLayout;
    private Control? _editorOptions;

        private void ApplyEditorPin()
    {
        if (_editorOptions is null || _editorLayout is null) return;
        var pinned = _pinPreferences?.PinEditorToolbar ?? true;
        Grid.SetRow(_editorOptions, pinned ? 0 : 1);
        _editorOptions.VerticalAlignment = pinned ? VerticalAlignment.Stretch : VerticalAlignment.Top;
    }

        public Border ReadingHeader => _headers["render"];
    public ToggleButton? ReadingPin { get; private set; }

        public Control? RenderTypographyTrigger => _renderTypographyTrigger;

        public Button? ActiveTypographyTrigger
    {
        get
        {
            if (_renderTypographyTrigger is { IsEffectivelyVisible: true }) return _renderTypographyTrigger;
            var editor = _window.Workspace.FindControl<ShellEditorOptionsView>("EditorOptions")?.FindControl<Button>("TypographyTarget");
            return editor is { IsEffectivelyVisible: true } ? editor : null;
        }
    }

        private void ApplyReadingPin()
    {
        if (ReadingPin is null) return;
        var pinned = _pinPreferences?.PinReadingToolbar ?? true;
        var header = ReadingHeader;
        Grid.SetRow(header, pinned ? 0 : 1);
        header.VerticalAlignment = pinned ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        header.Classes.Set("floating", !pinned);
    }

    private void OnPinPreferenceChanged(object? sender, EventArgs e) { ApplyReadingPin(); ApplyEditorPin(); }

    private static Panel BuildPinIcon(double size)
    {
        static Viewbox State(string className)
        {
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(new Avalonia.Controls.Shapes.Path { Classes = { "pin-head" }, Data = Geometry.Parse("M8 3h8l-1 8H9l-1-8z") });
            canvas.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M12 11v9") });
            if (className == "pin-off") canvas.RenderTransform = new RotateTransform(45, 12, 11);
            return new Viewbox { Classes = { className }, Child = canvas };
        }
        return new Panel { Width = size, Height = size, Children = { State("pin-on"), State("pin-off") } };
    }
    public sealed record FloatingSession(IReadOnlyDictionary<string, CodeWFWindow> Windows);
    private FloatingSession? _presentationSession;
    private (CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView.ViewportState Viewport, object? Root)? _presentationMapState;
    private readonly TextBlock _empty = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    
    private readonly GridSplitter _horizontalSplit = new() { Classes = { "workspace-gap", "gap-horizontal" }, ResizeDirection = GridResizeDirection.Columns, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
    private readonly GridSplitter _verticalSplit = new() { Classes = { "workspace-gap", "gap-vertical" }, ResizeDirection = GridResizeDirection.Rows, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
    private static GridLength NoGap => new(0);
    public IReadOnlyDictionary<string, CodeWFWindow> FloatingWindows => _floating;
    
    private string SplitKey(bool vertical) => (_vm?.Workbench.WorkspaceLayout ?? WorkbenchLayoutKeys.ViewEdit) + (vertical ? ":v" : ":h");
    private static GridLength Star(double value) => new(value, GridUnitType.Star);

        private void ApplySplit(bool vertical, bool enabled)
    {
        var ratio = enabled && _vm is not null ? _vm.Layout.SplitRatio(SplitKey(vertical)) : 1d;
        if (vertical)
        {
            _surface.RowDefinitions[0].Height = Star(enabled ? ratio : 1);
            _surface.RowDefinitions[2].Height = enabled ? Star(1 - ratio) : NoGap;
        }
        else
        {
            _surface.ColumnDefinitions[0].Width = Star(enabled ? ratio : 1);
            _surface.ColumnDefinitions[2].Width = enabled ? Star(1 - ratio) : NoGap;
        }
    }

        private void OnSplitKeyDown(bool vertical, KeyEventArgs e)
    {
        if (_vm is null) return;
        var step = (vertical, e.Key) switch
        {
            (false, Key.Left) => -ShellWindowLayoutViewModel.SplitRatioStep,
            (false, Key.Right) => ShellWindowLayoutViewModel.SplitRatioStep,
            (true, Key.Up) => -ShellWindowLayoutViewModel.SplitRatioStep,
            (true, Key.Down) => ShellWindowLayoutViewModel.SplitRatioStep,
            _ => 0d,
        };
        if (step == 0 && e.Key is not (Key.Home or Key.End)) return;
        var key = SplitKey(vertical);
        _vm.Layout.SetSplitRatio(key, step != 0
            ? _vm.Layout.SplitRatio(key) + step
            : e.Key == Key.Home ? ShellWindowLayoutViewModel.SplitRatioMin : ShellWindowLayoutViewModel.SplitRatioMax);
        e.Handled = true;
        Arrange();
    }

    private string[] _topIds = [];

        private void CaptureSplitRatio(bool vertical)
    {
        if (_vm is null) return;
        _surface.UpdateLayout();
        double first, second;
        if (vertical)
        {
            if (_topIds.Length < 1 || !_frames.TryGetValue(WorkbenchLayoutKeys.Map, out var map)) return;
            first = _frames[_topIds[0]].Bounds.Height; second = map.Bounds.Height;
        }
        else
        {
            if (_topIds.Length < 2) return;
            first = _frames[_topIds[0]].Bounds.Width; second = _frames[_topIds[1]].Bounds.Width;
        }
        if (first > 0 && second > 0) _vm.Layout.SetSplitRatio(SplitKey(vertical), first / (first + second));
    }

    private Grid? _tabRow;

        private void ParkTypographyTrigger(bool inTabRow, Grid renderBar)
    {
        if (_renderTypographyTrigger is not { } trigger) return;
        var target = inTabRow ? _tabRow ??= _window.Workspace.FindControl<Grid>("TabRowGrid") : renderBar;
        if (target is null || ReferenceEquals(trigger.Parent, target)) return;
        (trigger.Parent as Panel)?.Children.Remove(trigger);
        Grid.SetColumn(trigger, 1);
        target.Children.Add(trigger);
    }

    private static void NameSplit(GridSplitter splitter, string key)
    {
        var text = WorkbenchText.Get(key);
        ToolTipHelper.SetText(splitter, text);
        Avalonia.Automation.AutomationProperties.SetName(splitter, text);
    }
    public WorkspaceViewController(MainWindow window, Grid surface, StackPanel shelf)
    {
        _window = window; _surface = surface; _shelf = shelf;
        
        surface.UseLayoutRounding = false;
        var source = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownEditorView>("EditorGuideTarget")!;
        source.UseLayoutRounding = true;
        var instant = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownInstantView>("InstantGuideTarget")!;
        var preview = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownPreviewView>("PreviewGuideTarget")!;
        var map = window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownMindMapHost>("MindMapGuideTarget")!;
        surface.Children.Clear();
        surface.ColumnDefinitions = new ColumnDefinitions("*,0,*");
        surface.RowDefinitions = new RowDefinitions("*,0,*");
        _horizontalSplit.ZIndex = 9; _verticalSplit.ZIndex = 9;
        _horizontalSplit.Focusable = _verticalSplit.Focusable = true;
        _horizontalSplit.DragCompleted += (_, _) => CaptureSplitRatio(false);
        _verticalSplit.DragCompleted += (_, _) => CaptureSplitRatio(true);
        _horizontalSplit.AddHandler(InputElement.KeyDownEvent, (_, e) => OnSplitKeyDown(false, e), global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _verticalSplit.AddHandler(InputElement.KeyDownEvent, (_, e) => OnSplitKeyDown(true, e), global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
        NameSplit(_horizontalSplit, "ViewSplitHorizontal"); NameSplit(_verticalSplit, "ViewSplitVertical");
        Grid.SetColumn(_horizontalSplit, 1); Grid.SetColumnSpan(_horizontalSplit, 1); Grid.SetRow(_horizontalSplit, 0);
        Grid.SetColumn(_verticalSplit, 0); Grid.SetColumnSpan(_verticalSplit, 3); Grid.SetRow(_verticalSplit, 1);
        surface.Children.Add(_horizontalSplit); surface.Children.Add(_verticalSplit);
        source.FindControl<Border>("SourceHeader")!.IsVisible = false;
        preview.FindControl<Border>("PaneHeader")!.IsVisible = false;
        var editors = new Grid(); editors.Children.Add(source); editors.Children.Add(instant);
        Add("editor", editors); Add("render", preview); Add(WorkbenchLayoutKeys.Map, map);
        
        
        _editorOptions = window.Workspace.FindControl<Control>("EditorOptions");
        if (_editorOptions is not null && _editorLayout is not null)
        {
            (_editorOptions.Parent as Panel)?.Children.Remove(_editorOptions);
            _editorOptions.ZIndex = 2;
            _editorLayout.Children.Add(_editorOptions);
        }
        window.DataContextChanged += (_, _) => Attach();
        window.Closed += (_, _) =>
        {
            _closing = true;
            CodeWF.Toolkit.Lang.I18nManager.Instance.CultureChanged -= CultureChanged;
            if (_vm is not null) { _vm.Workbench.PropertyChanged -= Changed; _vm.DocumentInfo.PropertyChanged -= DocumentChanged; _vm.Appearance.PropertyChanged -= AppearanceChanged; }
            foreach (var floating in _floating.Values.ToArray()) floating.Close();
            if (_presentationSession is { } session) foreach (var floating in session.Windows.Values) floating.Close();
        };
        CodeWF.Toolkit.Lang.I18nManager.Instance.CultureChanged += CultureChanged;
        Attach();
    }
        private void AppearanceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellAppearanceViewModel.SelectedTypography)
            or nameof(ShellAppearanceViewModel.CurrentTypographyTheme))
        {
            Dispatcher.UIThread.Post(UpdateRenderTypographyName);
        }
    }

    private void UpdateRenderTypographyName()
    {
        if (_renderTypographyName is null || _vm is null) return;
        
        _renderTypographyName.Text = CodeWF.Toolkit.Lang.I18nManager.Instance.GetResource(_vm.Appearance.SelectedTypography?.NameKey ?? "Vex.VexL.TypographyBasic") ?? string.Empty;
    }

    
    private void CultureChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        NameSplit(_horizontalSplit, "ViewSplitHorizontal"); NameSplit(_verticalSplit, "ViewSplitVertical");
        Arrange();
    });
    private void Attach()
    {
        if (_vm is not null) { _vm.Workbench.PropertyChanged -= Changed; _vm.DocumentInfo.PropertyChanged -= DocumentChanged; _vm.Appearance.PropertyChanged -= AppearanceChanged; }
        if (_pinPreferences is not null) _pinPreferences.PreferencesChanged -= OnPinPreferenceChanged;
        _vm = _window.DataContext as MainWindowViewModel;
        if (_vm is not null) { _vm.Workbench.PropertyChanged += Changed; _vm.DocumentInfo.PropertyChanged += DocumentChanged; _vm.Appearance.PropertyChanged += AppearanceChanged; }
        _pinPreferences = _vm?.Workbench.Preferences;
        if (_pinPreferences is not null)
        {
            _pinPreferences.PreferencesChanged += OnPinPreferenceChanged;
            ReadingPin?.Bind(ToggleButton.IsCheckedProperty, new Binding("PinReadingToolbar") { Source = _pinPreferences });
        }
        Arrange();
    }
    private void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellWorkbenchViewModel.IsPresenting))
        {
            var map = _window.Workspace.FindControl<Vex.Modules.Workspace.Views.MarkdownMindMapHost>("MindMapGuideTarget")!.FindControl<CodeWF.Avalonia.MindView.Controls.MarkdownMindMapView>("Map")!;
            if (_vm?.Workbench.IsPresenting == true) _presentationMapState = (map.CaptureViewport(), _vm.Workbench.Root);
            if (_vm?.Workbench.IsPresenting == true && _presentationSession is null) _presentationSession = SuspendFloating();
            else if (_vm?.Workbench.IsPresenting == false && _presentationSession is { } session) { _presentationSession = null; RestoreFloating(session); }
            if (_vm?.Workbench.IsPresenting == false && _presentationMapState is { } state)
            {
                _presentationMapState = null;
                if (ReferenceEquals(state.Root, _vm.Workbench.Root)) Dispatcher.UIThread.Post(() => map.RestoreViewport(state.Viewport), DispatcherPriority.Loaded);
            }
        }
        if (e.PropertyName is nameof(ShellWorkbenchViewModel.WorkspaceLayout) or nameof(ShellWorkbenchViewModel.IsPresenting) or nameof(ShellWorkbenchViewModel.PresentationMap)) Arrange();
    }
    private void DocumentChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => UpdateTitles();
    private void UpdateTitles()
    { foreach (var (id, floating) in _floating) floating.Title = Label(id) + " · " + _vm?.DocumentInfo.PropertyNameText + " · Vex"; }
    private string Label(string id) => WorkbenchText.Get(id == "editor" ? _vm?.Workbench.EditMode == WorkbenchLayoutKeys.Source ? "WSSource" : "WSInstant" : id == WorkbenchLayoutKeys.Map ? "WSMap" : "WSRead");
    private void Add(string id, Control content)
    {
        content.ClearValue(Grid.ColumnProperty); content.ClearValue(Grid.ColumnSpanProperty); content.ClearValue(Grid.RowProperty);
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        if (id == "editor") _editorLayout = layout;
        
        
        layout.SizeChanged += (_, e) => layout.Clip = _vm?.Workbench.IsPresenting == true
            ? null
            : new RectangleGeometry(new Rect(default, e.NewSize), 0, 0);
        if (id == "render")
        {
            
            var header = new Border { Classes = { "workspace-pane-header" }, BorderThickness = new Thickness(0, 0, 0, 1) };
            header.Bind(Border.HeightProperty, _window.GetResourceObservable("VexUiHeaderHeight"));
            header.Bind(Border.BorderBrushProperty, _window.GetResourceObservable("VexPaneHeadBorderBrush"));
            var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), VerticalAlignment = VerticalAlignment.Center };
            var caption = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var icon = new global::Avalonia.Controls.Shapes.Path { Classes = { "wb-icon" }, Width = 12, Height = 12,
                Data = Geometry.Parse("M2 12C7 3 17 3 22 12C17 21 7 21 2 12Z M15 12A3 3 0 1 1 9 12A3 3 0 1 1 15 12"), VerticalAlignment = VerticalAlignment.Center };
            caption.Children.Add(icon);
            var label = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Tag = id };
            label.Bind(TextBlock.ForegroundProperty, _window.GetResourceObservable("VexMutedBrush"));
            caption.Children.Add(label);
            Grid.SetColumn(caption, 0); bar.Children.Add(caption);
            _renderCaption = caption; _renderLabel = label;
            var typography = new Button { Classes = { "wb-quiet", "typography-trigger" }, VerticalAlignment = VerticalAlignment.Center };
            
            typography.Click += (_, _) => _vm?.Workbench.ToggleTypography();
            _renderTypographyTrigger = typography;
            _renderTypographyPrefix = new TextBlock { Text = WorkbenchText.Get("Typography"), VerticalAlignment = VerticalAlignment.Center };
            _renderTypographyName = new TextBlock { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            
            _renderTypographyName.Bind(TextBlock.ForegroundProperty, _window.GetResourceObservable("VexValueBrush"));
            var trigger = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            trigger.Children.Add(_renderTypographyPrefix); trigger.Children.Add(_renderTypographyName);
            trigger.Children.Add(new global::Avalonia.Controls.Shapes.Path { Classes = { "expand-chevron" }, Data = Geometry.Parse("M6 9L12 15L18 9") });
            typography.Content = trigger;
            Grid.SetColumn(typography, 1); bar.Children.Add(typography);
            var pin = new ToggleButton { Classes = { "toolbar-pin" }, Padding = new Thickness(4, 2), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            pin.Content = BuildPinIcon(14);
            ToolTipHelper.SetText(pin, WorkbenchText.Get("WBPinToolbar"));
            Avalonia.Automation.AutomationProperties.SetName(pin, WorkbenchText.Get("WBPinToolbar"));
            ReadingPin = pin;
            Grid.SetColumn(pin, 2); bar.Children.Add(pin);
            header.ZIndex = 1;
            header.Child = bar; _headers[id] = header; layout.Children.Add(header); Grid.SetRow(content, 1);
        }
        layout.Children.Add(content);
        
        Grid.SetRow(content, 1);
        var frame = new Border { Classes = { "workspace-block" }, Child = layout, Tag = id };
        frame.Bind(Border.BorderBrushProperty, _window.GetResourceObservable("VexPanelBorderBrush")); _frames[id] = frame;
    }
    public void Arrange()
    {
        if (_vm is null || _arranging || _closing) return;
        _arranging = true;
        try
        {
            var state = _vm.Workbench; var option = state.LayoutOption;
            var wanted = state.IsPresenting ? new[] { state.PresentationMap ? WorkbenchLayoutKeys.Map : "render" } : new[] { option.Editor is null ? null : "editor", option.Render ? "render" : null, option.Map ? WorkbenchLayoutKeys.Map : null }.OfType<string>().ToArray();
            var viewports = _frames.Values.SelectMany(frame => frame.GetVisualDescendants().OfType<ScrollViewer>()).Select(scroll => (scroll, scroll.Offset)).ToArray();
            foreach (var id in _floating.Keys.Where(id => !wanted.Contains(id)).ToArray()) Return(id);
            _surface.Children.Remove(_empty);
            foreach (var (id, frame) in _frames)
            {
                frame.DataContext = _vm;
                frame.IsVisible = wanted.Contains(id);
                
                
                if (state.IsPresenting)
                {
                    frame.CornerRadius = new CornerRadius(0);
                    frame.BorderThickness = new Thickness(0);
                    frame.BoxShadow = default;
                    if (frame.Child is Grid bleed) bleed.Clip = null;
                }
                else
                {
                    frame.ClearValue(Border.CornerRadiusProperty);
                    frame.ClearValue(Border.BorderThicknessProperty);
                    frame.ClearValue(Border.BoxShadowProperty);
                    if (frame.Child is Grid bleed && bleed.Bounds.Size != default)
                        bleed.Clip = new RectangleGeometry(new Rect(default, bleed.Bounds.Size), 9, 9);
                }
                if (!_floating.ContainsKey(id) && frame.Parent is null) _surface.Children.Add(frame);
            }
            
            if (_headers.TryGetValue("render", out var renderHeader) && renderHeader.Child is Grid renderBar)
            {
                _renderLabel!.Text = Label("render");
                _renderTypographyPrefix!.Text = WorkbenchText.Get("Typography");
                UpdateRenderTypographyName();
                var inPlace = wanted.Contains("render") && !state.IsPresenting && !_floating.ContainsKey("render");
                var singleRender = inPlace && wanted.Length == 1;
                renderHeader.IsVisible = inPlace && !singleRender;
                renderHeader.BorderThickness = new Thickness(0, 0, 0, 1);
                ParkTypographyTrigger(singleRender, renderBar);
                _renderTypographyTrigger!.IsVisible = inPlace;
            }
            
            ApplyReadingPin(); ApplyEditorPin();
            var local = wanted.Where(id => !_floating.ContainsKey(id)).ToArray();
            
            var top = local.Length == 3 ? local[..2] : local;
            var twoUp = local.Length >= 2;
            var stacked = local.Length == 3;
            _topIds = top;
            
            ApplySplit(false, twoUp); ApplySplit(true, stacked);
            _surface.ColumnDefinitions[1].Width = NoGap;
            _surface.RowDefinitions[1].Height = NoGap;
            _horizontalSplit.IsVisible = twoUp;
            _verticalSplit.IsVisible = stacked;
            for (var i = 0; i < top.Length; i++) Place(top[i], i * 2, 0);
            if (stacked) Place(WorkbenchLayoutKeys.Map, 0, 2, 3);
            if (local.Length == 0) { _empty.Text = WorkbenchText.Get("WSSeparate"); _surface.Children.Add(_empty); }
            _shelf.Children.Clear(); _shelf.IsVisible = _floating.Count > 0;
            foreach (var (id, floating) in _floating)
            {
                floating.Title = Label(id) + " · " + _vm.DocumentInfo.PropertyNameText + " · Vex";
                var back = new Button { Classes = { "wb-quiet" }, Content = Label(id) + " · " + WorkbenchText.Get("WSReturn") };
                back.Click += (_, _) => Return(id); _shelf.Children.Add(back);
            }
            Dispatcher.UIThread.Post(() => { foreach(var (scroll,offset) in viewports) scroll.Offset = offset; },DispatcherPriority.Loaded);
        }
        finally { _arranging = false; }
    }
    private void Place(string id,int column,int row,int span=1)
    {
        var frame=_frames[id]; Grid.SetColumn(frame,column); Grid.SetRow(frame,row); Grid.SetColumnSpan(frame,span);
        if (!_surface.Children.Contains(frame)) _surface.Children.Add(frame);
    }
    public void Float(string id)
    {
        if (_vm is null || !_frames.ContainsKey(id)) return;
        var option = _vm.Workbench.LayoutOption;
        if (id == "editor" && option.Editor is null || id == "render" && !option.Render || id == WorkbenchLayoutKeys.Map && !option.Map) return;
        if (_floating.TryGetValue(id,out var existing)) { existing.Activate(); return; }
        var frame=_frames[id]; if(frame.Parent is Panel panel) panel.Children.Remove(frame);
        _window.UpdateLayout();
        var floating=new CodeWFWindow { Width=920,Height=740,MinWidth=540,MinHeight=360,TitleBarHeight=40,CaptionButtonWidth=46,CaptionGlyphSize=14,DataContext=_vm,Content=frame,Icon=_window.Icon };
        var occupied = _floating.Values.Select(view => _window.Screens.ScreenFromWindow(view)).Append(_window.Screens.ScreenFromWindow(_window)).ToArray();
        var screen = _window.Screens.All.FirstOrDefault(candidate => !occupied.Any(used => Equals(used, candidate)));
        if (screen is not null)
        {
            var area = screen.WorkingArea; var scaling = screen.Scaling;
            floating.Width = Math.Min(floating.Width, area.Width / scaling); floating.Height = Math.Min(floating.Height, area.Height / scaling);
            floating.Position = new PixelPoint(area.X + (int)((area.Width - floating.Width * scaling) / 2), area.Y + (int)((area.Height - floating.Height * scaling) / 2));
        }
        else floating.Position = new PixelPoint(_window.Position.X + 36 * (_floating.Count + 1), _window.Position.Y + 36 * (_floating.Count + 1));
        var header=new StackPanel { Orientation=Orientation.Horizontal,Spacing=12,Margin=new Thickness(16,0),VerticalAlignment=VerticalAlignment.Center };
        var name=new TextBlock {FontSize=12,VerticalAlignment=VerticalAlignment.Center}; name.Bind(TextBlock.TextProperty,new Binding("DocumentInfo.PropertyNameText")); header.Children.Add(name);
        var back=new Button {Content=WorkbenchText.Get("WSReturn"),Classes={"wb-quiet"}}; back.Click+=(_,_)=>Return(id); header.Children.Add(back); floating.LeftContent=header;
        _floating[id]=floating;
        floating.Closed+=(_,_)=>{if(_floating.Remove(id)){floating.Content=null;Arrange();}};
        floating.AddHandler(InputElement.KeyDownEvent, (_,e)=>_window.ForwardWorkspaceShortcut(e),global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
        floating.Show(_window); Arrange();
    }
    public void Separate()
    {
        if(_vm is null)return;
        if(_vm.Workbench.LayoutOption.Render)Float("render");
        if(_vm.Workbench.LayoutOption.Map)Float(WorkbenchLayoutKeys.Map);
    }
    public void Return(string id)
    {
        if(!_floating.Remove(id,out var floating))return;
        floating.Content=null; floating.UpdateLayout(); floating.Close(); Arrange();
    }
    public FloatingSession SuspendFloating()
    {
        var session = new FloatingSession(new Dictionary<string, CodeWFWindow>(_floating));
        _floating.Clear();
        foreach (var floating in session.Windows.Values) { floating.Content = null; floating.UpdateLayout(); floating.Hide(); }
        Arrange(); return session;
    }
    public void RestoreFloating(FloatingSession session)
    {
        foreach (var (id, floating) in session.Windows)
        {
            var frame = _frames[id]; if (frame.Parent is Panel panel) panel.Children.Remove(frame);
            _window.UpdateLayout();
            _floating[id] = floating; floating.Content = frame; floating.Show(_window);
        }
        Arrange();
    }
}
