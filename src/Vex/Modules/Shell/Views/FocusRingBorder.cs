using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vex.Modules.Shell.Views;

public sealed class FocusRingBorder : Border
{
    static FocusRingBorder() => ClipProperty.OverrideMetadata<FocusRingBorder>(
        new StyledPropertyMetadata<Geometry?>(coerce: (_, _) => null));
    protected override Type StyleKeyOverride => typeof(Border);
    
    public FocusRingBorder() => this.Bind(BorderBrushProperty, this.GetResourceObservable("VexAccentBrush"));
}