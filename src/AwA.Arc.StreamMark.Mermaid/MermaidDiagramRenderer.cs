using System.Globalization;
using AwAUI;
using AwAUI.Svg;
using Mermaider;
using StreamMark.AwAUI.Extensions;
using RenderOptions = Mermaider.Models.RenderOptions;

namespace StreamMark.Mermaid;

/// <summary>
/// Mermaid 图表渲染器：Mermaider（纯 C#）解析布局 → SVG → 展开 <c>var()</c>/<c>color-mix()</c> 为字面颜色 →
/// <see cref="SvgDocument"/> 原生解析并矢量绘制。全程托管、NativeAOT 安全，零 Skia / 零浏览器依赖。
/// </summary>
public sealed class MermaidDiagramRenderer : IDiagramRenderer
{
    private const int CacheCapacity = 32;

    private static readonly Lock RenderGate = new();

    private readonly record struct CacheKey(
        string Code,
        MermaidTheme Theme,
        bool IsDark,
        Color Foreground,
        Color Background,
        Color Accent,
        string? FontFamily,
        double FontSize);

    private sealed record CachedDiagram(CacheKey Key, SvgDiagramResult Result);

    private readonly object _cacheGate = new();
    private readonly Dictionary<CacheKey, LinkedListNode<CachedDiagram>> _cacheMap = new();
    private readonly LinkedList<CachedDiagram> _cacheLru = new();

    public MermaidTheme Theme { get; init; } = MermaidTheme.MermaidJs;

    public Func<RenderOptions, DiagramRenderContext, RenderOptions>? ConfigureOptions { get; init; }

    public Action<string, Exception>? ErrorReported { get; init; }

    public bool CanRender(string? language) =>
        string.Equals(language?.Trim(), "mermaid", StringComparison.OrdinalIgnoreCase);

    public Task<DiagramResult?> RenderAsync(string language, string code, DiagramRenderContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<DiagramResult?>(cancellationToken);
        }

        return Task.Run(() => Render(code, context, cancellationToken), cancellationToken);
    }

    public DiagramResult? Render(string code, DiagramRenderContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CacheKey cacheKey = default;
        var canCache = ConfigureOptions is null;
        if (canCache)
        {
            cacheKey = new CacheKey(code, Theme, context.IsDark, context.Foreground, context.Background, context.Accent, context.FontFamily, context.FontSize);
            lock (_cacheGate)
            {
                if (_cacheMap.TryGetValue(cacheKey, out var node))
                {
                    _cacheLru.Remove(node);
                    _cacheLru.AddFirst(node);
                    return node.Value.Result;
                }
            }
        }

        string svg;
        var violations = new List<string>();
        try
        {
            svg = BuildSvg(code, context, violations);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Report(ex.Message, ex);
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var resolved = ResolveSvg(svg);
            cancellationToken.ThrowIfCancellationRequested();

            var doc = SvgDocument.Parse(resolved, SvgDiagramResult.SharedParseOptions);
            var size = doc.IntrinsicSize;
            if (size.Width <= 0 || size.Height <= 0)
            {
                size = new Size(doc.ViewBox.Width, doc.ViewBox.Height);
            }
            if (size.Width <= 0 || size.Height <= 0)
            {
                Report("Mermaid diagram is empty.", null);
                return null;
            }

            var warning = violations.Count > 0 ? "Sanitized: " + string.Join("; ", violations) : null;
            var diagramResult = new SvgDiagramResult(doc, size, resolved, warning);
            if (canCache)
            {
                lock (_cacheGate)
                {
                    if (_cacheMap.TryGetValue(cacheKey, out var existing))
                    {
                        return existing.Value.Result;
                    }
                    var node = _cacheLru.AddFirst(new CachedDiagram(cacheKey, diagramResult));
                    _cacheMap[cacheKey] = node;
                    while (_cacheMap.Count > CacheCapacity && _cacheLru.Last is { } last)
                    {
                        _cacheLru.RemoveLast();
                        _cacheMap.Remove(last.Value.Key);
                    }
                }
            }
            return diagramResult;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Report(ex.Message, ex);
            return null;
        }
    }

    internal string BuildSvg(string code, DiagramRenderContext context, List<string> violations)
    {
        var kind = MermaidThemer.Detect(code);
        var options = CreateOptions(context, Theme, kind) with
        {
            OnSanitized = list =>
            {
                foreach (var v in list)
                {
                    violations.Add(v.ToString() ?? string.Empty);
                }
            },
        };
        if (ConfigureOptions is { } configure)
        {
            options = configure(options, context);
        }

        if (Vex.ExtraDiagrams.ExtraDiagramRenderer.TryRender(code, options, out var extra) && extra is not null)
        {
            return CssColorResolver.Resolve(extra, Vex.ExtraDiagrams.ExtraPalette.InlineTokens(options));
        }

        lock (RenderGate)
        {
            var svg = MermaidRenderer.RenderSvg(code, options);
            return MermaidPalette.For(Theme, context.IsDark) is { } palette
                ? MermaidThemer.PaintSvg(svg, palette, OpaqueBackground(context), kind)
                : svg;
        }
    }

    public static string ResolveSvg(string svg) => CssColorResolver.Resolve(svg);

    public static RenderOptions CreateOptions(DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var bg = OpaqueBackground(context);
        var fg = DiagramRenderContext.Flatten(context.Foreground, bg);
        if (context.Foreground.A <= 0.001f)
        {
            fg = context.IsDark ? Color.FromRgb(0xD4, 0xD4, 0xD4) : Color.FromRgb(0x27, 0x27, 0x2A);
        }

        var options = new RenderOptions
        {
            Bg = CssColorResolver.Format(bg),
            Fg = CssColorResolver.Format(fg),
            Transparent = true,
            Tint = context.IsDark ? 0.9 : null,
        };

        if (context.Accent.A > 0.001f)
        {
            options = options with { Accent = CssColorResolver.Format(DiagramRenderContext.Flatten(context.Accent, bg)) };
        }

        if (context.FontSize > 0 && double.IsFinite(context.FontSize))
        {
            options = options with { FontSize = context.FontSize.ToString("0.##", CultureInfo.InvariantCulture) + "px" };
        }

        if (ToCssFontFamily(context.FontFamily) is { } font)
        {
            options = options with { Font = font };
        }

        return options;
    }

    public static RenderOptions CreateOptions(DiagramRenderContext context, MermaidTheme theme) =>
        CreateOptions(context, theme, DiagramKind.Other);

    private static RenderOptions CreateOptions(DiagramRenderContext context, MermaidTheme theme, DiagramKind kind)
    {
        var options = CreateOptions(context);
        return MermaidPalette.For(theme, context.IsDark) is { } palette ? MermaidThemer.Apply(options, palette, kind) : options;
    }

    private static Color OpaqueBackground(DiagramRenderContext context)
    {
        var fallback = context.IsDark ? Color.FromRgb(0x1E, 0x1E, 0x1E) : Color.White;
        return DiagramRenderContext.Flatten(context.Background, fallback);
    }

    internal static string? ToCssFontFamily(string? family)
    {
        if (string.IsNullOrWhiteSpace(family)) return null;

        foreach (var raw in family.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var name = raw;
            var hash = name.LastIndexOf('#');
            if (hash >= 0) name = name[(hash + 1)..];
            name = name.Trim().Trim('\'', '"');
            if (name.Length == 0 || name.StartsWith('$') || name.IndexOfAny(['\'', '"', '<', '>', '&', ';', '{', '}']) >= 0)
            {
                continue;
            }
            return name;
        }

        return null;
    }

    private void Report(string message, Exception? ex)
    {
        try
        {
            ErrorReported?.Invoke(message, ex ?? new InvalidOperationException(message));
        }
        catch
        {
        }
    }
}
