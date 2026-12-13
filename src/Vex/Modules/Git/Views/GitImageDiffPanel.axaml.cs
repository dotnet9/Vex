using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vex.Modules.Git.Views;

public partial class GitImageDiffPanel : UserControl
{
    public GitImageDiffPanel()
    {
        InitializeComponent();
        ModeSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property.Name == "Value") UpdateSwipeClip();
        };
        SwipeOldImage.SizeChanged += (_, _) => UpdateSwipeClip();
        SwipeNewImage.SizeChanged += (_, _) => UpdateSwipeClip();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        
        if (e.Property == IsVisibleProperty && e.NewValue is true) UpdateSwipeClip();
    }

        private void UpdateSwipeClip()
    {
        var width = SwipeOldImage.Bounds.Width;
        if (width <= 0) return;
        var ratio = Math.Clamp(ModeSlider.Value / 100.0, 0, 1);
        SwipeOldImage.Clip = new RectangleGeometry(new Rect(0, 0, width * ratio, SwipeOldImage.Bounds.Height));
    }
}
