using System;
using System.Threading;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Vex.Controls;

public class VexZoomDock : TemplatedControl
{
        private const double FallbackThumbWidth = 15;

        private static readonly TimeSpan DismissDelay = TimeSpan.FromMilliseconds(120);

        private static readonly TimeSpan Linger = TimeSpan.FromMilliseconds(600);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<VexZoomDock, double>(nameof(Minimum), 0);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<VexZoomDock, double>(nameof(Maximum), 100);

        public static readonly StyledProperty<double> StepProperty =
        AvaloniaProperty.Register<VexZoomDock, double>(nameof(Step), 1);

    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<VexZoomDock, double>(nameof(Value), 100, defaultBindingMode: BindingMode.TwoWay);

        public static readonly StyledProperty<double> PercentMultiplierProperty =
        AvaloniaProperty.Register<VexZoomDock, double>(nameof(PercentMultiplier), 1d);

    public static readonly StyledProperty<ICommand?> ResetCommandProperty =
        AvaloniaProperty.Register<VexZoomDock, ICommand?>(nameof(ResetCommand));

        public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<VexZoomDock, string?>(nameof(Label));

        public static readonly StyledProperty<string?> ResetLabelProperty =
        AvaloniaProperty.Register<VexZoomDock, string?>(nameof(ResetLabel));

        public static readonly StyledProperty<object?> ResetGeometryProperty =
        AvaloniaProperty.Register<VexZoomDock, object?>(nameof(ResetGeometry));

        public static readonly StyledProperty<string?> CenterLabelProperty =
        AvaloniaProperty.Register<VexZoomDock, string?>(nameof(CenterLabel));

    public static readonly StyledProperty<object?> CenterGeometryProperty =
        AvaloniaProperty.Register<VexZoomDock, object?>(nameof(CenterGeometry));

    private Slider? _slider;
    private Canvas? _bubbleTrack;
    private Border? _bubble;
    private TextBlock? _bubbleText;
    private Thumb? _thumb;
    private TranslateTransform? _bubbleShift;
    private ScaleTransform? _bubbleScale;
    private Timer? _dismissTimer;
    private bool _isPointerDown;
    private bool _isLingering;

    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Step { get => GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double PercentMultiplier { get => GetValue(PercentMultiplierProperty); set => SetValue(PercentMultiplierProperty, value); }
    public ICommand? ResetCommand { get => GetValue(ResetCommandProperty); set => SetValue(ResetCommandProperty, value); }
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? ResetLabel { get => GetValue(ResetLabelProperty); set => SetValue(ResetLabelProperty, value); }
    public object? ResetGeometry { get => GetValue(ResetGeometryProperty); set => SetValue(ResetGeometryProperty, value); }
    public string? CenterLabel { get => GetValue(CenterLabelProperty); set => SetValue(CenterLabelProperty, value); }
    public object? CenterGeometry { get => GetValue(CenterGeometryProperty); set => SetValue(CenterGeometryProperty, value); }

        public event EventHandler? ResetRequested;

        public event EventHandler? CenterRequested;

        public string PercentText => $"{Math.Round(Value * PercentMultiplier)}%";

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _slider = e.NameScope.Find<Slider>("PART_Slider");
        _bubbleTrack = e.NameScope.Find<Canvas>("PART_BubbleTrack");
        _bubble = e.NameScope.Find<Border>("PART_Bubble");
        _bubbleText = e.NameScope.Find<TextBlock>("PART_BubbleText");
        if (_slider is null || _bubble is null || _bubbleTrack is null) return;
        
        _bubble.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
        _bubbleShift = new TranslateTransform();
        _bubbleScale = new ScaleTransform(.9, .9);
        _bubble.RenderTransform = new TransformGroup { Children = { _bubbleShift, _bubbleScale } };
        
        HookThumb();
        _slider.SizeChanged += (_, _) => Place();
        _bubbleTrack.SizeChanged += (_, _) => Place();
        _bubble.SizeChanged += (_, _) => Place();
        _slider.AddHandler(PointerPressedEvent, new EventHandler<PointerPressedEventArgs>((_, _) => OnPressed()),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        _slider.AddHandler(PointerReleasedEvent, new EventHandler<PointerReleasedEventArgs>((_, _) => OnReleased()),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        _slider.AddHandler(PointerCaptureLostEvent, new EventHandler<PointerCaptureLostEventArgs>((_, _) => OnReleased()),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        _slider.AddHandler(KeyDownEvent, new EventHandler<KeyEventArgs>(OnSliderKeyDown), RoutingStrategies.Tunnel);
        _slider.AddHandler(LostFocusEvent, new EventHandler<RoutedEventArgs>((_, _) =>
        {
            _isPointerDown = false;
            Show(TimeSpan.Zero);
        }), RoutingStrategies.Tunnel);
        if (e.NameScope.Find<Button>("PART_Reset") is { } reset) reset.Click += (_, _) => RaiseReset();
        if (e.NameScope.Find<Button>("PART_Center") is { } center)
        {
            center.IsVisible = !string.IsNullOrEmpty(CenterLabel);
            center.Click += (_, _) => CenterRequested?.Invoke(this, EventArgs.Empty);
        }
        Place();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        
        HookThumb();
        Place();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _dismissTimer?.Dispose();
        _dismissTimer = null;
    }

    private void HookThumb()
    {
        if (_slider is null || _thumb is not null) return;
        _thumb = FindThumb(_slider);
        if (_thumb is not null) _thumb.SizeChanged += (_, _) => Place();
    }

    private static Thumb? FindThumb(Visual root)
    {
        foreach (var child in root.GetVisualChildren())
        {
            if (child is Thumb thumb) return thumb;
            var nested = FindThumb(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private void OnPressed()
    {
        _isPointerDown = true;
        Show(null);
    }

    private void OnReleased()
    {
        _isPointerDown = false;
        Show(DismissDelay);
    }

    private void OnSliderKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End) Show(Linger);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            Place();
            
            if (_isPointerDown) Show(null);
            else if (IsKeyboardFocusWithin) Show(Linger);
        }
        else if (change.Property == MinimumProperty || change.Property == MaximumProperty
                 || change.Property == StepProperty || change.Property == PercentMultiplierProperty)
        {
            Place();
        }
    }

        private void Show(TimeSpan? after)
    {
        _dismissTimer?.Dispose();
        _dismissTimer = null;
        _isLingering = after is not null;
        var visible = after != TimeSpan.Zero;
        if (_bubble is not null) _bubble.Opacity = visible ? 1 : 0;
        if (_bubbleScale is { } scale) (scale.ScaleX, scale.ScaleY) = (visible ? 1 : .9, visible ? 1 : .9);
        if (after is { } delay && delay > TimeSpan.Zero)
        {
            _dismissTimer = new Timer(_ => Dispatcher.UIThread.Post(() =>
            {
                if (!_isLingering || _bubble is null) return;
                _bubble.Opacity = 0;
                if (_bubbleScale is { } scale) (scale.ScaleX, scale.ScaleY) = (.9, .9);
            }), null, delay, Timeout.InfiniteTimeSpan);
        }
    }

        private void Place()
    {
        if (_slider is null || _bubble is null || _bubbleText is null || _bubbleTrack is null) return;
        _bubbleText.Text = PercentText;
        
        Canvas.SetBottom(_bubble, (_bubbleTrack.Bounds.Height + _slider.Bounds.Height) / 2 + 6);
        
        var center = _thumb?.TranslatePoint(new Point(_thumb.Bounds.Width / 2, _thumb.Bounds.Height / 2), _bubbleTrack)?.X
                     ?? EstimatedThumbCenter();
        Canvas.SetLeft(_bubble, center);
        if (_bubbleShift is not null) _bubbleShift.X = -_bubble.Bounds.Width / 2;
    }

    private double EstimatedThumbCenter()
    {
        var width = _slider?.Bounds.Width ?? 0;
        if (width <= 0) return 0;
        var span = Maximum - Minimum;
        var ratio = span <= 0 ? 0 : Math.Clamp((Value - Minimum) / span, 0, 1);
        return FallbackThumbWidth / 2 + ratio * Math.Max(0, width - FallbackThumbWidth);
    }

    internal void RaiseReset()
    {
        ResetRequested?.Invoke(this, EventArgs.Empty);
        if (ResetCommand?.CanExecute(null) == true) ResetCommand.Execute(null);
    }
}
