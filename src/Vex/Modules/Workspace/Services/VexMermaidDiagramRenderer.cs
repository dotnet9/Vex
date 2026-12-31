using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Svg;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Plugins;
using StreamMark.Core.Model;
using StreamMark.Mermaid;
using Vex.ExtraDiagrams;

namespace Vex.Modules.Workspace.Services;

public sealed class VexSvgDiagramResult : DiagramResult
{
    private static readonly Lazy<SvgTextRenderer> s_textRenderer = new(() =>
        new TextEngineSvgTextRenderer(new DefaultTextEngine(new FontCollection { SystemFonts = SystemFonts.Default })));

    internal static readonly Lazy<SvgParseOptions> SharedParseOptions = new(() => new SvgParseOptions
    {
        TextRenderer = s_textRenderer.Value,
    });

    private static readonly Lazy<SvgRenderOptions> s_renderOptions = new(() => new SvgRenderOptions
    {
        TextRenderer = s_textRenderer.Value,
        ClipToViewport = false,
    });

    private readonly SvgDocument _document;
    private readonly Size _size;
    private readonly string? _warning;
    private readonly Lock _displayListGate = new();
    private DisplayList? _cachedDisplayList;
    private Rect _cachedViewBox;

    public VexSvgDiagramResult(SvgDocument document, Size size, string svg, string? warning = null)
    {
        _document = document;
        _size = size;
        Svg = svg;
        _warning = warning;
    }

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

public sealed partial class VexMermaidDiagramRenderer : IDiagramRenderer
{
    private const int ExtraCacheCapacity = 32;
    private static readonly Lock RenderGate = new();

    public static VexMermaidDiagramRenderer Shared { get; } = new();

    [GeneratedRegex(@"var\(--([A-Za-z0-9_-]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex CssVarTokenPattern();

    private readonly record struct ExtraCacheKey(
        string Code,
        MermaidTheme Theme,
        bool IsDark,
        Color Foreground,
        Color Background,
        Color Accent,
        string? FontFamily,
        double FontSize);

    private sealed record CachedExtraDiagram(ExtraCacheKey Key, VexSvgDiagramResult Result);

    private readonly Lock _extraCacheGate = new();
    private readonly Dictionary<ExtraCacheKey, LinkedListNode<CachedExtraDiagram>> _extraCacheMap = new();
    private readonly LinkedList<CachedExtraDiagram> _extraCacheLru = new();
    private readonly MermaidDiagramRenderer _inner = new();

    public MermaidTheme Theme
    {
        get => _inner.Theme;
        init => _inner = new MermaidDiagramRenderer { Theme = value };
    }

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
        var cacheKey = new ExtraCacheKey(
            code,
            _inner.Theme,
            context.IsDark,
            context.Foreground,
            context.Background,
            context.Accent,
            context.FontFamily,
            context.FontSize);

        lock (_extraCacheGate)
        {
            if (_extraCacheMap.TryGetValue(cacheKey, out var cached))
            {
                _extraCacheLru.Remove(cached);
                _extraCacheLru.AddFirst(cached);
                return cached.Value.Result;
            }
        }

        var options = ToExtraOptions(MermaidDiagramRenderer.CreateOptions(context, _inner.Theme));
        try
        {
            if (ExtraDiagramRenderer.TryRender(code, options, out var extra))
            {
                if (string.IsNullOrEmpty(extra)) return null;
                var resolved = ResolveExtraTokens(extra, ExtraPalette.InlineTokens(options));
                resolved = MermaidDiagramRenderer.ResolveSvg(resolved);
                cancellationToken.ThrowIfCancellationRequested();
                var doc = SvgDocument.Parse(resolved, VexSvgDiagramResult.SharedParseOptions.Value);
                var size = doc.IntrinsicSize;
                if (size.Width <= 0 || size.Height <= 0)
                {
                    size = new Size(doc.ViewBox.Width, doc.ViewBox.Height);
                }
                if (size.Width <= 0 || size.Height <= 0) return null;
                var result = new VexSvgDiagramResult(doc, size, resolved);
                lock (_extraCacheGate)
                {
                    if (_extraCacheMap.TryGetValue(cacheKey, out var existing))
                    {
                        return existing.Value.Result;
                    }
                    var node = _extraCacheLru.AddFirst(new CachedExtraDiagram(cacheKey, result));
                    _extraCacheMap[cacheKey] = node;
                    while (_extraCacheMap.Count > ExtraCacheCapacity && _extraCacheLru.Last is { } last)
                    {
                        _extraCacheLru.RemoveLast();
                        _extraCacheMap.Remove(last.Value.Key);
                    }
                }
                return result;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[VexMermaidDiagramRenderer.Extra] {error.Message}", error);
            return null;
        }

        lock (RenderGate)
        {
            return _inner.Render(code, context, cancellationToken);
        }
    }

    public static string? ExtractSvg(DiagramResult? result) => result switch
    {
        SvgDiagramResult svg => svg.Svg,
        VexSvgDiagramResult extra => extra.Svg,
        _ => null,
    };

    private static Mermaider.Models.RenderOptions ToExtraOptions(MermaidRenderOptions options) => new()
    {
        Bg = options.Bg,
        Fg = options.Fg,
        Line = options.Line,
        Accent = options.Accent,
        Muted = options.Muted,
        Surface = options.Surface,
        Border = options.Border,
        Font = options.Font,
        MonoFont = options.MonoFont,
        Transparent = options.Transparent,
        DataPalette = options.DataPalette is { Count: > 0 } palette ? [.. palette] : null,
    };

    private static string ResolveExtraTokens(string svg, IReadOnlyDictionary<string, string> tokens) =>
        CssVarTokenPattern().Replace(svg, match =>
            tokens.TryGetValue(match.Groups[1].Value, out var replacement) ? replacement : match.Value);
}

internal sealed class VexMermaidPlugin(
    VexMermaidDiagramRenderer renderer,
    Func<CodeBlock, string, bool>? onDiagramSourceEdit = null,
    bool showActions = true) : IMarkdownPlugin
{
    public string Name => "Vex.Mermaid";

    public void Configure(MarkdownPluginBuilder builder)
    {
        builder.AddDiagramRenderer(renderer);
        builder.AddFenceView("mermaid", _ => new VexDiagramBlockView(onDiagramSourceEdit, showActions));
    }
}
