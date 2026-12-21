using AwAUI;
using AwAUI.Graphics;
using AwAUI.Svg;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;

namespace StreamMark.Mermaid;

/// <summary>
/// 原生矢量 Mermaid 图表结果：通过 Wave 0 扩展的 <see cref="SvgDocument"/>（支持 <c>&lt;marker&gt;</c> 箭头与
/// <see cref="TextEngineSvgTextRenderer"/> 文本渲染）直接绘制到 AwAUI <see cref="DrawingContext"/>，零 Skia 依赖。
/// </summary>
public sealed class SvgDiagramResult : DiagramResult
{
    private static readonly Lazy<SvgTextRenderer> s_textRenderer = new(() =>
        new TextEngineSvgTextRenderer(new DefaultTextEngine(SystemFonts.CreateCollection())));

    private static readonly Lazy<SvgParseOptions> s_parseOptions = new(() => new SvgParseOptions
    {
        TextRenderer = s_textRenderer.Value,
    });

    private static readonly Lazy<SvgRenderOptions> s_renderOptions = new(() => new SvgRenderOptions
    {
        TextRenderer = s_textRenderer.Value,
        ClipToViewport = false,
    });

    internal static SvgParseOptions SharedParseOptions => s_parseOptions.Value;

    private readonly SvgDocument _document;
    private readonly Size _size;
    private readonly string? _warning;
    private readonly Lock _displayListGate = new();
    private DisplayList? _cachedDisplayList;
    private Rect _cachedViewBox;

    internal SvgDiagramResult(SvgDocument document, Size size, string svg, string? warning = null)
    {
        _document = document;
        _size = size;
        Svg = svg;
        _warning = warning;
    }

    /// <summary>渲染后经过主题展开的标准 SVG 源码。</summary>
    public string Svg { get; }

    public override Size Size => _size;
    public override string? Warning => _warning;

    public override void Draw(DrawingContext context, Rect destination)
    {
        if (destination.Width <= 0 || destination.Height <= 0) return;
        if (_document.UsesCurrentColor)
        {
            _document.Draw(context, destination, s_renderOptions.Value);
            return;
        }

        var list = EnsureDisplayList(out var normalizedViewBox);
        if (list is null) return;

        var transform = _document.PreserveAspectRatio.GetTransform(normalizedViewBox, destination);
        context.Save();
        context.ClipRect(destination);
        context.Transform(transform);
        context.DrawDisplayList(list);
        context.Restore();
    }

    private DisplayList? EnsureDisplayList(out Rect normalizedViewBox)
    {
        var existing = Volatile.Read(ref _cachedDisplayList);
        if (existing is not null)
        {
            normalizedViewBox = _cachedViewBox;
            return existing;
        }

        lock (_displayListGate)
        {
            if (_cachedDisplayList is not null)
            {
                normalizedViewBox = _cachedViewBox;
                return _cachedDisplayList;
            }

            var vb = _document.ViewBox;
            if (vb.Width <= 0 || vb.Height <= 0)
            {
                vb = new Rect(0, 0, _size.Width, _size.Height);
            }
            if (vb.Width <= 0 || vb.Height <= 0)
            {
                normalizedViewBox = default;
                return null;
            }

            var normalized = new Rect(0, 0, vb.Width, vb.Height);
            var recorded = _document.ToDisplayList(normalized, s_renderOptions.Value);
            _cachedViewBox = normalized;
            Volatile.Write(ref _cachedDisplayList, recorded);
            normalizedViewBox = normalized;
            return recorded;
        }
    }
}
