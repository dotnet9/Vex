using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vex.Modules.Git.Views;

/// <summary>图片对比面板（2-up/Swipe/Onion Skin/Difference）。Swipe 的滑块裁剪涉及渲染像素尺寸，走 code-behind。</summary>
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
        // 重新进入 Swipe 模式（面板可见性翻转）时按当前滑块值恢复裁剪
        if (e.Property == IsVisibleProperty && e.NewValue is true) UpdateSwipeClip();
    }

    /// <summary>上层旧版本按滑块比例保留左侧区域，其余露出底层新版本。</summary>
    private void UpdateSwipeClip()
    {
        var width = SwipeOldImage.Bounds.Width;
        if (width <= 0) return;
        var ratio = Math.Clamp(ModeSlider.Value / 100.0, 0, 1);
        SwipeOldImage.Clip = new RectangleGeometry(new Rect(0, 0, width * ratio, SwipeOldImage.Bounds.Height));
    }
}
