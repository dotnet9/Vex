using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vex.Modules.Workspace.Views;

public sealed class WatermarkOverlay : CodeWF.Avalonia.Controls.Controls.WatermarkOverlay
{
    public static readonly StyledProperty<string?> HexInkProperty = AvaloniaProperty.Register<WatermarkOverlay, string?>(nameof(HexInk));
    public static readonly StyledProperty<int> WeightValueProperty = AvaloniaProperty.Register<WatermarkOverlay, int>(nameof(WeightValue), 400);
    private IDisposable? _themeInkBinding;

    public WatermarkOverlay()
    {
        Text = "维刻 Vex";
        _themeInkBinding = this.Bind(InkProperty, this.GetResourceObservable("VexAccentBrush"));
    }

        public string? HexInk { get => GetValue(HexInkProperty); set => SetValue(HexInkProperty, value); }
        public int WeightValue { get => GetValue(WeightValueProperty); set => SetValue(WeightValueProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HexInkProperty)
        {
            if (HexInk is { } hex && Color.TryParse(hex, out var color))
            {
                
                _themeInkBinding?.Dispose();
                _themeInkBinding = null;
                Ink = new SolidColorBrush(color);
            }
            else
                _themeInkBinding ??= this.Bind(InkProperty, this.GetResourceObservable("VexAccentBrush"));
        }
        else if (change.Property == WeightValueProperty)
        {
            FontWeight = (FontWeight)Math.Clamp(WeightValue, 100, 900);
        }
    }
}
