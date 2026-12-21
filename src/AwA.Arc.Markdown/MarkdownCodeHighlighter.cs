using System.Collections.Immutable;
using System.Runtime.InteropServices;
using StreamMark.Core.Highlighting;

namespace AwA.Arc;

/// <summary>
/// Bridges Arc's <see cref="CodeBlockHighlighter"/> (installed by <c>ArcHighlighting.Enable()</c>) to StreamMark's
/// <see cref="ISyntaxHighlighter"/> using <see cref="CodeBlockSyntaxColors"/> so fenced code blocks in Markdown share
/// the exact same grammar registry and OKLCH color palette as standalone <see cref="CodeBlock"/>.
/// </summary>
public sealed class MarkdownCodeHighlighter : ISyntaxHighlighter
{
    public static MarkdownCodeHighlighter Shared { get; } = new();

    private static readonly Lazy<uint[]> s_darkPalette = new(() => BuildPalette(isDark: true));
    private static readonly Lazy<uint[]> s_lightPalette = new(() => BuildPalette(isDark: false));

    public bool SupportsLanguage(string? language) => CodeBlockHighlighter.SupportsLanguage(language);

    public IHighlightSession CreateSession(string language, HighlightThemeKind theme)
    {
        var session = CodeBlockHighlighter.CreateSession(language);
        if (session is null)
        {
            WarnProviderMissing();
            return EmptySession.Instance;
        }
        return new SessionAdapter(session, theme == HighlightThemeKind.Dark ? s_darkPalette.Value : s_lightPalette.Value);
    }

    private static readonly object WarnGate = new();
    private static bool _warned;

    private static void WarnProviderMissing()
    {
        if (CodeBlockHighlighter.SupportsLanguage("csharp")) return;
        lock (WarnGate)
        {
            if (_warned) return;
            _warned = true;
            System.Diagnostics.Trace.TraceWarning(
                "Arc highlighting provider is not installed; fenced code blocks fall back to plain text.");
        }
    }

    public (uint Foreground, uint Background) GetThemeColors(HighlightThemeKind theme)
    {
        var isDark = theme == HighlightThemeKind.Dark;
        var n = ArcPalette.Neutrals(isDark);
        return (CodeBlockSyntaxColors.ToArgb(n.Foreground), CodeBlockSyntaxColors.ToArgb(n.Surface));
    }

    private static uint[] BuildPalette(bool isDark)
    {
        var colors = new uint[CodeBlockHighlighter.KindCount];
        for (var i = 0; i < colors.Length; i++)
        {
            var kind = (CodeBlockSyntaxKind)i;
            colors[i] = kind == CodeBlockSyntaxKind.None
                ? 0u
                : CodeBlockSyntaxColors.ToArgb(CodeBlockSyntaxColors.Get(kind, isDark));
        }
        return colors;
    }

    private sealed class EmptySession : IHighlightSession
    {
        public static EmptySession Instance { get; } = new();

        public IReadOnlyList<ImmutableArray<HighlightToken>> Update(string code)
        {
            if (string.IsNullOrEmpty(code)) return [ImmutableArray<HighlightToken>.Empty];
            var lines = 1;
            for (var i = 0; i < code.Length; i++)
            {
                if (code[i] == '\n') lines++;
            }
            var result = new ImmutableArray<HighlightToken>[lines];
            Array.Fill(result, ImmutableArray<HighlightToken>.Empty);
            return result;
        }

        public void Dispose() { }
    }

    private sealed class SessionAdapter : IHighlightSession
    {
        private readonly ICodeSyntaxSession _inner;
        private readonly IProjectedCodeSyntaxSession? _projectedInner;
        private readonly uint[] _palette;
        private readonly SyntaxLineProjector<HighlightToken>? _projector;
        private AppendOnlyLineBuffer<HighlightToken> _buffer;
        private IReadOnlyList<ImmutableArray<CodeBlockSyntaxSpan>>? _lastSource;
        private ImmutableArray<HighlightToken>[]? _lastTranslated;

        public SessionAdapter(ICodeSyntaxSession inner, uint[] palette)
        {
            _inner = inner;
            _palette = palette;
            if (inner is IProjectedCodeSyntaxSession projected)
            {
                _projectedInner = projected;
                _projector = ProjectLine;
            }
        }

        public IReadOnlyList<ImmutableArray<HighlightToken>> Update(string code)
        {
            if (_projectedInner is not null)
            {
                return _projectedInner.UpdateProjected(code, ref _buffer, _projector!);
            }

            var raw = _inner.Update(code);
            if (ReferenceEquals(raw, _lastSource) && _lastTranslated is not null)
            {
                return _lastTranslated;
            }
            var prevRaw = _lastSource;
            var prevOut = _lastTranslated;
            var translated = new ImmutableArray<HighlightToken>[raw.Count];
            for (var i = 0; i < raw.Count; i++)
            {
                var spans = raw[i];
                if (prevRaw is not null && prevOut is not null && i < prevRaw.Count && prevRaw[i].Equals(spans))
                {
                    translated[i] = prevOut[i];
                    continue;
                }
                if (spans.IsDefaultOrEmpty)
                {
                    translated[i] = ImmutableArray<HighlightToken>.Empty;
                    continue;
                }
                translated[i] = ProjectLine(spans.AsSpan(), lineStart: 0);
            }
            _lastSource = raw;
            _lastTranslated = translated;
            return translated;
        }

        private ImmutableArray<HighlightToken> ProjectLine(ReadOnlySpan<CodeBlockSyntaxSpan> spans, int lineStart)
        {
            if (spans.IsEmpty)
            {
                return ImmutableArray<HighlightToken>.Empty;
            }
            var palette = _palette;
            var array = new HighlightToken[spans.Length];
            for (var i = 0; i < spans.Length; i++)
            {
                var s = spans[i];
                var kindIndex = (int)s.Kind;
                var fg = (uint)kindIndex < (uint)palette.Length ? palette[kindIndex] : 0u;
                var fontStyle = s.Kind == CodeBlockSyntaxKind.Comment ? HighlightFontStyle.Italic : HighlightFontStyle.None;
                array[i] = new HighlightToken(s.Start - lineStart, s.Length, fg, fontStyle);
            }
            return ImmutableCollectionsMarshal.AsImmutableArray(array);
        }

        public void Dispose()
        {
            _buffer.Reset();
            _lastSource = null;
            _lastTranslated = null;
            _inner.Dispose();
        }
    }
}
