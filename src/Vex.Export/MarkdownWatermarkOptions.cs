using System.Globalization;

namespace Vex.Export;

public sealed record MarkdownWatermarkOptions(string? Text = null, int Opacity = 12, int Size = 21, int Weight = 400, string? Color = null)
{
    public bool Enabled => !string.IsNullOrWhiteSpace(Text);

    public string TextStyle()
    {
        var rgb = Rgb();
        return FormattableString.Invariant(
            $"color:rgba({rgb >> 16},{rgb >> 8 & 255},{rgb & 255},{Math.Clamp(Opacity, 0, 50) / 100d});font-size:{Math.Clamp(Size, 12, 36)}px;font-weight:{(Weight is 300 or 700 ? Weight : 400)};");
    }

    private int Rgb()
    {
        var hex = Color is { Length: 7 } && Color[0] == '#' &&
            Color.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") == -1
            ? Color
            : "#24766B";
        return int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }
}
