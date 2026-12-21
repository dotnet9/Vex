using AwAUI;
using StreamMark.AwAUI.Extensions;

namespace StreamMark.Mermaid;

/// <summary>
/// mermaid.js 官方主题配色（取自 mermaid 12.2 流程图输出样式表：dark / default / neutral）。
/// </summary>
internal sealed record MermaidPalette(
    Color Text,
    Color Line,
    Color NodeFill,
    Color NodeBorder,
    Color ClusterFill,
    Color ClusterBorder,
    Color EdgeLabel,
    Color Neutral)
{
    public static MermaidPalette? For(MermaidTheme theme, bool isDark)
    {
        if (theme == MermaidTheme.Native) return null;
        if (isDark) return DarkPalette;
        return theme == MermaidTheme.MermaidJsNeutral ? NeutralPalette : DefaultPalette;
    }

    private static readonly MermaidPalette DarkPalette = new(
        Text: Color.FromRgb(0xCC, 0xCC, 0xCC),
        Line: Color.FromRgb(0xD3, 0xD3, 0xD3),
        NodeFill: Color.FromRgb(0x1F, 0x20, 0x20),
        NodeBorder: Color.FromRgb(0xCC, 0xCC, 0xCC),
        ClusterFill: Color.FromRgb(0x47, 0x49, 0x49),
        ClusterBorder: DiagramRenderContext.Flatten(Color.FromRgba(0xFF, 0xFF, 0xFF, 0x40), Color.FromRgb(0x47, 0x49, 0x49)),
        EdgeLabel: Color.FromRgba(0x58, 0x58, 0x58, 0x80),
        Neutral: Color.FromRgb(0x9A, 0x9A, 0x9A));

    private static readonly MermaidPalette DefaultPalette = new(
        Text: Color.FromRgb(0x33, 0x33, 0x33),
        Line: Color.FromRgb(0x33, 0x33, 0x33),
        NodeFill: Color.FromRgb(0xEC, 0xEC, 0xFF),
        NodeBorder: Color.FromRgb(0x93, 0x70, 0xDB),
        ClusterFill: Color.FromRgb(0xFF, 0xFF, 0xDE),
        ClusterBorder: Color.FromRgb(0xAA, 0xAA, 0x33),
        EdgeLabel: Color.FromRgba(0xE8, 0xE8, 0xE8, 0xCC),
        Neutral: Color.FromRgb(0x77, 0x77, 0x77));

    private static readonly MermaidPalette NeutralPalette = new(
        Text: Color.FromRgb(0x00, 0x00, 0x00),
        Line: Color.FromRgb(0x66, 0x66, 0x66),
        NodeFill: Color.FromRgb(0xEE, 0xEE, 0xEE),
        NodeBorder: Color.FromRgb(0x99, 0x99, 0x99),
        ClusterFill: Color.FromRgb(0xFC, 0xFC, 0xFC),
        ClusterBorder: Color.FromRgb(0x70, 0x70, 0x70),
        EdgeLabel: Color.White,
        Neutral: Color.FromRgb(0x77, 0x77, 0x77));
}
