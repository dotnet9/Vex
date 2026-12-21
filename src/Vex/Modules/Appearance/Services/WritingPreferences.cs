using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Vex.Modules.Appearance.Services;

public sealed record MarkdownPreferences(bool Math = true, bool Chemistry = true, bool Diagrams = true,
    bool Subscript = true, bool Highlight = true, bool AutoLinks = true, bool SoftBreaks = true, bool MediaZoom = true);

public sealed record WritingPreferences
{
    public int Motion { get; init; }
    public int Radius { get; init; } = 2;
    public bool LineNumbers { get; init; } = true;
    public bool AutoPair { get; init; } = true;
    public int IndentSize { get; init; } = 2;
    public MarkdownPreferences Markdown { get; init; } = new();
    public bool SyntaxHighlight { get; init; } = true;
    public bool ToolbarPinned { get; init; } = true;
    public bool MapToolbarPinned { get; init; } = true;
    public bool Wrap { get; init; }
    public bool ShowCount { get; init; } = true;
    public bool OutlineNumbers { get; init; }
    public bool ShowWatermark { get; init; }
    public string? Watermark { get; init; }
    public int Size { get; init; } = 21;
    public int Opacity { get; init; } = 12;
    public int Weight { get; init; } = 400;
    public string Color { get; init; } = "#24766B";
    public string AssetFolder { get; init; } = "assets";
    public bool ImageCopy { get; init; } = true;
    public bool ImageRelative { get; init; } = true;
    public bool MediaZoom { get; init; } = true;

    public static bool ValidFolder(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 80 && name.Trim() == name &&
        !name.EndsWith('.') && name.AsSpan().IndexOfAny("<>:\"/\\|?*") < 0 && !name.Any(char.IsControl);

    public static bool ValidColor(string? color) => color is { Length: 7 } && color[0] == '#' &&
        color.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") == -1;

    public WritingPreferences Normalize() => this with
    {
        Motion = Math.Clamp(Motion, 0, 2),
        IndentSize = Math.Clamp(IndentSize, 2, 8),
        Radius = Math.Clamp(Radius, 0, 2),
        Size = Math.Clamp(Size, 12, 36),
        Opacity = Math.Clamp(Opacity, 0, 50),
        Weight = Weight is 300 or 700 ? Weight : 400,
        Color = ValidColor(Color) ? Color : "#24766B",
        AssetFolder = ValidFolder(AssetFolder) ? AssetFolder : "assets",
        Watermark = Watermark is null ? null : string.Concat(Watermark.EnumerateRunes().Take(60))
    };

    public string WatermarkStyle()
    {
        var rgb = int.Parse(Color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return FormattableString.Invariant($"color:rgba({rgb >> 16},{rgb >> 8 & 255},{rgb & 255},{Opacity / 100d});font-size:{Size}px;font-weight:{Weight};");
    }

    public static WritingPreferences From(Vex.Core.Models.AppSettings settings) => new WritingPreferences
    {
        Motion = MotionFrom(settings.MotionMode),
        Radius = RadiusFrom(settings.RadiusMode),
        LineNumbers = settings.ShowLineNumbers ?? true,
        AutoPair = settings.EnableAutoPair ?? true,
        IndentSize = settings.IndentSize ?? 2,
        SyntaxHighlight = settings.SourceHighlight ?? settings.SyntaxHighlight ?? true,
        Markdown = new MarkdownPreferences(settings.SyntaxMath ?? true, settings.SyntaxChemistry ?? true,
            settings.SyntaxDiagrams ?? true, settings.SyntaxSubscript ?? true, settings.SyntaxHighlight ?? true,
            settings.SyntaxAutoLinks ?? true, settings.SyntaxSoftBreaks ?? true, settings.MediaZoom ?? true),
        ToolbarPinned = settings.PinEditorToolbar ?? true,
        MapToolbarPinned = settings.PinMapToolbar ?? true,
        Wrap = settings.CodeWrap ?? false,
        ShowCount = settings.WordCountVisible ?? true,
        OutlineNumbers = settings.ShowOutlineNumbers ?? false,
        ShowWatermark = settings.WatermarkPreview ?? false,
        Watermark = settings.WatermarkText,
        Size = (int)Math.Clamp(settings.WatermarkFontSize ?? 21, 12, 36),
        Opacity = (int)Math.Clamp(settings.WatermarkOpacity ?? 12, 0, 50),
        Weight = settings.WatermarkWeight is 300 or 700 ? settings.WatermarkWeight.Value : 400,
        Color = ValidColor(settings.WatermarkColor) ? settings.WatermarkColor! : "#24766B",
        AssetFolder = ValidFolder(settings.ImageFolder) ? settings.ImageFolder! : "assets",
        ImageCopy = settings.ImageCopy ?? true,
        ImageRelative = settings.ImageRelative ?? true,
        MediaZoom = settings.MediaZoom ?? true,
    }.Normalize();

    public Vex.Core.Models.AppSettings Apply(Vex.Core.Models.AppSettings settings) => settings with
    {
        MotionMode = Motion switch { 1 => "reduced", 2 => "off", _ => "full" },
        RadiusMode = Radius switch { 1 => "compact", 0 => "square", _ => "standard" },
        ShowLineNumbers = LineNumbers,
        EnableAutoPair = AutoPair,
        IndentSize = IndentSize,
        SourceHighlight = SyntaxHighlight,
        SyntaxMath = Markdown.Math,
        SyntaxChemistry = Markdown.Chemistry,
        SyntaxDiagrams = Markdown.Diagrams,
        SyntaxSubscript = Markdown.Subscript,
        SyntaxHighlight = Markdown.Highlight,
        SyntaxAutoLinks = Markdown.AutoLinks,
        SyntaxSoftBreaks = Markdown.SoftBreaks,
        PinEditorToolbar = ToolbarPinned,
        PinMapToolbar = MapToolbarPinned,
        CodeWrap = Wrap,
        WordCountVisible = ShowCount,
        ShowOutlineNumbers = OutlineNumbers,
        WatermarkPreview = ShowWatermark,
        WatermarkText = Watermark,
        WatermarkFontSize = Size,
        WatermarkOpacity = Opacity,
        WatermarkWeight = Weight,
        WatermarkColor = Color,
        ImageFolder = AssetFolder,
        ImageCopy = ImageCopy,
        ImageRelative = ImageRelative,
        MediaZoom = MediaZoom,
    };

    private static int MotionFrom(string? mode) => mode switch
    {
        "reduced" => 1,
        "off" => 2,
        _ => 0,
    };

    private static int RadiusFrom(string? mode) => mode switch
    {
        "compact" => 1,
        "square" => 0,
        _ => 2,
    };
}
