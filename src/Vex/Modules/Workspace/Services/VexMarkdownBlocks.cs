using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Controls;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;
using StreamMark.Core.Parsing;

namespace Vex.Modules.Workspace.Services;

internal sealed class RubyInlineDrawable : InlineObjectDrawable
{
    private readonly TextLayout _ruby;
    private readonly TextLayout _body;
    private readonly float _rubyHeight;

    public RubyInlineDrawable(TextEngine engine, string body, string ruby, float fontSize, Color color)
    {
        _ruby = engine.CreateLayout(ruby, new ParagraphStyle
        {
            TextAlign = global::AwAUI.Text.TextAlign.Center,
            TextStyle = new TextStyle { FontSize = fontSize * 0.55f, Color = color },
        }, float.PositiveInfinity);
        _body = engine.CreateLayout(body, new ParagraphStyle
        {
            TextAlign = global::AwAUI.Text.TextAlign.Center,
            TextStyle = new TextStyle { FontSize = fontSize, Color = color },
        }, float.PositiveInfinity);
        _rubyHeight = _ruby.Height + 2f;
    }

    public override Size Size => new(MathF.Max(_body.Width, _ruby.Width) + 2f, _rubyHeight + _body.Height + 1f);

    public override float Baseline => _rubyHeight + (_body.Height * 0.8f);

    public override void Draw(DrawingContext dc, Point origin, TextEngine textEngine)
    {
        _ruby.Paint(dc, new Point(origin.X + 1f, origin.Y));
        _body.Paint(dc, new Point(origin.X + 1f, origin.Y + _rubyHeight));
    }
}

internal sealed class RubyInlineComponentRenderer : IInlineComponentRenderer
{
    public InlineObjectDrawable? CreateDrawable(InlineObject component, InlineComponentContext context)
    {
        var body = component.Attributes["body"] ?? string.Empty;
        var ruby = component.Attributes["ruby"] ?? component.Alt ?? string.Empty;
        if (body.Length == 0) return null;
        return new RubyInlineDrawable(context.TextEngine, body, ruby, context.FontSize, context.Foreground);
    }

    public string ToPlainText(InlineObject component) => component.Attributes["body"] ?? string.Empty;
}

internal sealed class TocBlockRule : IBlockSyntaxRule
{
    public const string BlockName = "vex-toc";

    public string OpeningCharacters => "[";

    public bool CanInterruptParagraph => false;

    public bool TryOpen(ReadOnlySpan<char> line, out BlockRuleState state)
    {
        var trimmed = line.Trim();
        if (trimmed.Equals("[TOC]", StringComparison.OrdinalIgnoreCase))
        {
            state = new BlockRuleState
            {
                Kind = BlockRuleKind.SingleLine,
                Name = BlockName,
                ConsumedLength = line.Length,
                CloseAfterLine = true,
                SawClose = true,
            };
            return true;
        }
        state = default;
        return false;
    }

    public BlockContinueResult TryContinue(ReadOnlySpan<char> line, ref BlockRuleState state) => BlockContinueResult.None;

    private static bool CouldContainMultipleImages(ReadOnlySpan<char> line)
    {
        var span = line.TrimStart();
        var startsWithMd = span.Length >= 2 && span[0] == '!' && span[1] == '[';
        var startsWithImg = span.Length >= 4 && span[0] == '<'
            && (span[1] is 'i' or 'I')
            && (span[2] is 'm' or 'M')
            && (span[3] is 'g' or 'G')
            && (span.Length == 4 || char.IsWhiteSpace(span[4]));
        if (!startsWithMd && !startsWithImg) return false;

        var count = 0;
        for (var i = 0; i < span.Length - 1; i++)
        {
            if (span[i] == '!' && span[i + 1] == '[')
            {
                if (++count >= 2) return true;
                i++;
            }
            else if (span[i] == '<' && i + 3 < span.Length
                && (span[i + 1] is 'i' or 'I')
                && (span[i + 2] is 'm' or 'M')
                && (span[i + 3] is 'g' or 'G')
                && (i + 4 == span.Length || char.IsWhiteSpace(span[i + 4])))
            {
                if (++count >= 2) return true;
                i += 3;
            }
        }
        return false;
    }

    public MarkdownBlock Build(in BlockRuleState state, ImmutableArray<MarkdownBlock> children, string? rawContent, bool isOpen, SourceRange range) =>
        new ComponentBlock(BlockName, ComponentAttributes.Empty, []) { Range = range };
}

internal sealed class VexTocBlockView : BlockView
{
    private static readonly Action<PointerEvent> StopPointerDown = static e => e.StopPropagation();
    private readonly Func<MarkdownView?> _viewProvider;
    private readonly Action<VexTocBlockView>? _onAttach;
    private readonly Action<VexTocBlockView>? _onDetach;
    private List<OutlineItem> _entries = [];

    public VexTocBlockView(Func<MarkdownView?> viewProvider, Action<VexTocBlockView>? onAttach = null, Action<VexTocBlockView>? onDetach = null)
    {
        _viewProvider = viewProvider;
        _onAttach = onAttach;
        _onDetach = onDetach;
    }

    protected override void OnAttachedToTree()
    {
        base.OnAttachedToTree();
        _onAttach?.Invoke(this);
        RefreshOutline();
    }

    protected override void OnDetachedFromTree()
    {
        _onDetach?.Invoke(this);
        base.OnDetachedFromTree();
    }

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var changed = RefreshEntries();
        if (contextChanged || previous is null || changed)
        {
            InvalidateStructure();
        }
    }

    public void RefreshOutline()
    {
        if (RefreshEntries())
        {
            InvalidateStructure();
        }
    }

    private bool RefreshEntries()
    {
        var entries = _viewProvider()?.GetOutline() ?? [];
        if (EntriesEqual(_entries, entries)) return false;
        _entries = [.. entries];
        return true;
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var border = MarkdownStyle.ToCss(style.TableBorderColor);
        var foreground = MarkdownStyle.ToCss(style.ForegroundColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var fontSize = style.FontSize;
        if (_entries.Count == 0)
        {
            return new Div
            {
                Style = "display:block;width:100%;",
                Children =
                [
                    new Text("[TOC]")
                    {
                        Style = FormattableString.Invariant($"font-size:{fontSize:F1}px;color:{muted};"),
                    },
                ],
            };
        }
        var rows = new List<Node>(_entries.Count);
        foreach (var entry in _entries)
        {
            var target = entry.Target;
            var level = Math.Clamp(entry.Level, 1, 3);
            rows.Add(new Div
            {
                Role = Role.Button,
                AriaLabel = entry.Text,
                Style = FormattableString.Invariant(
                    $"display:flex;align-items:center;gap:8px;width:100%;border:none;background:transparent;cursor:pointer;padding:4px 8px 4px {8 + (level - 1) * 18}px;border-radius:5px;"),
                OnPointerDown = StopPointerDown,
                OnClick = e =>
                {
                    e.StopPropagation();
                    _viewProvider()?.ScrollToPoint(target);
                },
                Children =
                [
                    new Text(entry.Text)
                    {
                        Style = FormattableString.Invariant(
                            $"font-size:{fontSize * (level == 1 ? 0.95 : 0.88):F1}px;font-weight:{(level == 1 ? 600 : 400)};color:{foreground};"),
                    },
                    new Div
                    {
                        Style = $"display:block;flex:1;min-width:12px;border-bottom:1px dotted {border};",
                    },
                ],
            });
        }
        return new Div
        {
            Style = FormattableString.Invariant(
                $"display:flex;flex-direction:column;width:100%;border:1px solid {border};border-radius:6px;padding:6px 4px;margin-bottom:{fontSize * 0.9:F1}px;"),
            Children = new NodeList(rows),
        };
    }

    private static bool EntriesEqual(List<OutlineItem> left, IReadOnlyList<OutlineItem> right)
    {
        if (left.Count != right.Count) return false;
        for (var i = 0; i < left.Count; i++)
        {
            if (left[i].Level != right[i].Level
                || !string.Equals(left[i].Text, right[i].Text, StringComparison.Ordinal)
                || left[i].Target != right[i].Target)
            {
                return false;
            }
        }
        return true;
    }
}

internal sealed partial class ImageStripBlockRule : IBlockSyntaxRule
{
    public const string BlockName = "vex-imagestrip";

    [GeneratedRegex(@"!\[(?<alt>[^\]]*)\]\((?<src>[^)\s]+)(?:\s+""[^""]*"")?\)|<img\s+(?<attrs>[^>]*?)\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImageTokenPattern();

    [GeneratedRegex(@"(?<name>src|alt)\s*=\s*(?:""(?<dq>[^""]*)""|'(?<sq>[^']*)'|(?<bare>[^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImgAttrPattern();

    public string OpeningCharacters => "!<";

    public bool CanInterruptParagraph => false;

    public bool TryOpen(ReadOnlySpan<char> line, out BlockRuleState state)
    {
        if (!CouldContainMultipleImages(line))
        {
            state = default;
            return false;
        }
        var text = line.ToString();
        if (!TryExtractImages(text, out var sources, out var alts))
        {
            state = default;
            return false;
        }
        var attrs = ImmutableArray.CreateBuilder<KeyValuePair<string, string>>(sources.Count * 2 + 1);
        attrs.Add(new("count", sources.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        for (var i = 0; i < sources.Count; i++)
        {
            attrs.Add(new($"src{i}", sources[i]));
            attrs.Add(new($"alt{i}", alts[i]));
        }
        state = new BlockRuleState
        {
            Kind = BlockRuleKind.SingleLine,
            Name = BlockName,
            Attributes = new ComponentAttributes(attrs.MoveToImmutable()),
            ConsumedLength = line.Length,
            CloseAfterLine = true,
            SawClose = true,
        };
        return true;
    }

    public BlockContinueResult TryContinue(ReadOnlySpan<char> line, ref BlockRuleState state) => BlockContinueResult.None;

    private static bool CouldContainMultipleImages(ReadOnlySpan<char> line)
    {
        var span = line.TrimStart();
        var startsWithMd = span.Length >= 2 && span[0] == '!' && span[1] == '[';
        var startsWithImg = span.Length >= 4 && span[0] == '<'
            && (span[1] is 'i' or 'I')
            && (span[2] is 'm' or 'M')
            && (span[3] is 'g' or 'G')
            && (span.Length == 4 || char.IsWhiteSpace(span[4]));
        if (!startsWithMd && !startsWithImg) return false;

        var count = 0;
        for (var i = 0; i < span.Length - 1; i++)
        {
            if (span[i] == '!' && span[i + 1] == '[')
            {
                if (++count >= 2) return true;
                i++;
            }
            else if (span[i] == '<' && i + 3 < span.Length
                && (span[i + 1] is 'i' or 'I')
                && (span[i + 2] is 'm' or 'M')
                && (span[i + 3] is 'g' or 'G')
                && (i + 4 == span.Length || char.IsWhiteSpace(span[i + 4])))
            {
                if (++count >= 2) return true;
                i += 3;
            }
        }
        return false;
    }

    public MarkdownBlock Build(in BlockRuleState state, ImmutableArray<MarkdownBlock> children, string? rawContent, bool isOpen, SourceRange range) =>
        new ComponentBlock(BlockName, state.Attributes, []) { Range = range };

    public static bool TryExtractImages(string line, out List<string> sources, out List<string> alts)
    {
        sources = [];
        alts = [];
        var matches = ImageTokenPattern().Matches(line);
        if (matches.Count < 2) return false;
        var pos = 0;
        foreach (Match match in matches)
        {
            if (match.Index > pos && !line.AsSpan(pos, match.Index - pos).IsWhiteSpace())
            {
                return false;
            }
            if (match.Groups["src"].Success)
            {
                sources.Add(match.Groups["src"].Value);
                alts.Add(match.Groups["alt"].Value);
            }
            else if (match.Groups["attrs"].Success)
            {
                var src = string.Empty;
                var alt = string.Empty;
                foreach (Match attr in ImgAttrPattern().Matches(match.Groups["attrs"].Value))
                {
                    var val = attr.Groups["dq"].Success ? attr.Groups["dq"].Value
                        : attr.Groups["sq"].Success ? attr.Groups["sq"].Value
                        : attr.Groups["bare"].Value;
                    if (attr.Groups["name"].Value.Equals("src", StringComparison.OrdinalIgnoreCase)) src = val;
                    else if (attr.Groups["name"].Value.Equals("alt", StringComparison.OrdinalIgnoreCase)) alt = val;
                }
                if (src.Length == 0) return false;
                sources.Add(src);
                alts.Add(alt);
            }
            pos = match.Index + match.Length;
        }
        if (pos < line.Length && !line.AsSpan(pos).IsWhiteSpace()) return false;
        return sources.Count >= 2;
    }

    public static (ImmutableArray<string> Sources, ImmutableArray<string> Alts) ReadFrom(ComponentBlock block)
    {
        if (!int.TryParse(block.Attributes["count"], out var count) || count <= 0)
        {
            return ([], []);
        }
        var sources = ImmutableArray.CreateBuilder<string>(count);
        var alts = ImmutableArray.CreateBuilder<string>(count);
        for (var i = 0; i < count; i++)
        {
            sources.Add(block.Attributes[$"src{i}"] ?? string.Empty);
            alts.Add(block.Attributes[$"alt{i}"] ?? string.Empty);
        }
        return (sources.MoveToImmutable(), alts.MoveToImmutable());
    }
}

internal sealed class VexImageStripBlockView(Func<bool>? allowMediaZoom = null) : BlockView
{
    private const float StripHeight = 240f;
    private const float Gap = 10f;
    private const float FallbackAspect = 3f / 2f;
    private static readonly Action<PointerEvent> StopPointerDown = static e => e.StopPropagation();

    private sealed class StripEntry : IDisposable
    {
        public required string Url { get; init; }
        public required string Alt { get; init; }
        public ImageLoadResult? Result { get; set; }
        public CancellationTokenSource? Cts { get; set; }
        public string? CachedMessage { get; set; }
        public Color CachedColor { get; set; }
        public float CachedWidth { get; set; }
        public TextLayout? CachedLayout { get; set; }

        public void Dispose()
        {
            Cts?.Cancel();
            Cts?.Dispose();
            Cts = null;
            Result?.Lease?.Dispose();
            Result = null;
            CachedLayout = null;
            CachedMessage = null;
        }
    }

    private readonly List<StripEntry> _entries = [];
    private ImmutableArray<string> _sources = [];
    private StripEntry? _viewerEntry;
    private ImageLease? _viewerLease;
    private bool _viewerLeasePassed;
    private bool _detached;

    protected override void OnAttachedToTree()
    {
        _detached = false;
        base.OnAttachedToTree();
    }

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var component = (ComponentBlock)block;
        var (sources, alts) = ImageStripBlockRule.ReadFrom(component);
        if (!contextChanged && SourcesEqual(_sources, sources)) return;
        RebuildEntries(context, sources, alts);
        InvalidateStructure();
    }

    private void RebuildEntries(RenderContext context, ImmutableArray<string> sources, ImmutableArray<string> alts)
    {
        ClearEntries();
        _sources = sources;
        var pipeline = context.Services.Images;
        for (var i = 0; i < sources.Length; i++)
        {
            var url = MarkdownServices.ResolveImageUrl(sources[i], context.ImageBaseUri);
            var entry = new StripEntry { Url = url, Alt = i < alts.Length ? alts[i] : string.Empty };
            _entries.Add(entry);
            StartLoad(pipeline, entry);
        }
    }

    private void StartLoad(ImagePipeline pipeline, StripEntry entry)
    {
        entry.Cts?.Cancel();
        entry.Cts?.Dispose();
        var cts = new CancellationTokenSource();
        entry.Cts = cts;
        var token = cts.Token;
        var root = Root;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await pipeline.LoadAsync(entry.Url, (int)StripHeight * 2, token).ConfigureAwait(false);
                if (token.IsCancellationRequested)
                {
                    result.Lease?.Dispose();
                    return;
                }
                PostToUi(Root ?? root, () =>
                {
                    if (_detached || token.IsCancellationRequested || !_entries.Contains(entry))
                    {
                        result.Lease?.Dispose();
                        return;
                    }
                    entry.Result?.Lease?.Dispose();
                    entry.Result = result;
                    InvalidateStructure();
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[VexImageStripBlockView.Load] {error.Message}", error);
            }
        }, CancellationToken.None);
    }

    private static void PostToUi(UIRoot? root, Action action)
    {
        if (root?.Host?.Dispatcher is { } dispatcher)
        {
            dispatcher.Post(action);
            return;
        }
        if (root?.Clock is { } clock)
        {
            clock.Schedule(TimeSpan.Zero, action);
            return;
        }
        action();
    }

    private void ClearEntries()
    {
        if (!_viewerLeasePassed)
        {
            _viewerLease?.Dispose();
        }
        _viewerLease = null;
        _viewerEntry = null;
        _viewerLeasePassed = false;
        foreach (var entry in _entries) entry.Dispose();
        _entries.Clear();
    }

    private static bool SourcesEqual(ImmutableArray<string> left, ImmutableArray<string> right)
    {
        if (left.Length != right.Length) return false;
        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal)) return false;
        }
        return true;
    }

    public override Node BuildNode()
    {
        var style = Context?.Style ?? MarkdownStyle.DefaultLight;
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var children = new NodeList(_entries.Count + 1);
        var pipeline = Context?.Services.Images;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            var aspect = entry.Result?.Lease?.Image is { Size: { Width: > 0, Height: > 0 } loaded }
                ? loaded.Width / loaded.Height
                : (pipeline is not null && pipeline.TryGetPixelSize(entry.Url, out var size) && size.Height > 0
                    ? size.Width / (float)size.Height
                    : FallbackAspect);
            var width = MathF.Max(120f, StripHeight * aspect);
            var surface = new DrawingSurface
            {
                Width = width,
                Height = StripHeight,
                Style = FormattableString.Invariant($"display:block;width:{width:F0}px;height:{StripHeight:F0}px;flex-shrink:0;border-radius:6px;border:1px solid {border};"),
                Measure = _ => new Size(width, StripHeight),
                Draw = ctx => DrawEntry(ctx.DrawingContext, entry, style, ctx.ContentBox),
            };
            children.Add(new global::AwAUI.UI.Button
            {
                AriaLabel = string.IsNullOrEmpty(entry.Alt) ? "Image" : entry.Alt,
                Style = "display:inline-flex;border:none;background:transparent;padding:0;cursor:pointer;flex-shrink:0;",
                OnPointerDown = StopPointerDown,
                OnClick = e =>
                {
                    e.StopPropagation();
                    OpenEntry(entry);
                },
                Children = [surface],
            });
        }
        if (_viewerEntry is { } viewing && _viewerLease is { } lease && pipeline is not null)
        {
            _viewerLeasePassed = true;
            children.Add(new ImageViewer
            {
                Pipeline = pipeline,
                Url = viewing.Url,
                Alt = viewing.Alt,
                InitialLease = lease,
                Style = style,
                OnClose = () =>
                {
                    _viewerEntry = null;
                    _viewerLease = null;
                    _viewerLeasePassed = false;
                    InvalidateStructure();
                },
            });
        }
        return new Div
        {
            Style = FormattableString.Invariant(
                $"display:flex;flex-direction:row;align-items:center;gap:{Gap:F0}px;width:100%;overflow-x:auto;padding:4px 0;margin-bottom:6px;"),
            Children = children,
        };
    }

    private void DrawEntry(DrawingContext dc, StripEntry entry, MarkdownStyle style, Rect box)
    {
        if (entry.Result?.Lease?.Image is { } image)
        {
            image.Draw(dc, box);
            return;
        }
        dc.FillRoundRect(new RoundRect(box, 6f), style.CodeBackgroundColor);
        var message = entry.Result?.Status switch
        {
            ImageLoadStatus.NeedsConsent => $"Load from {entry.Result.Host} (click)",
            ImageLoadStatus.Failed => "Failed · click to retry",
            ImageLoadStatus.Blocked => "Blocked",
            _ => "Loading image…",
        };
        if (Root?.TextEngine is { } engine)
        {
            var maxWidth = MathF.Max(16f, box.Width - 16f);
            if (entry.CachedLayout is null
                || !string.Equals(entry.CachedMessage, message, StringComparison.Ordinal)
                || entry.CachedColor != style.SecondaryForegroundColor
                || MathF.Abs(entry.CachedWidth - maxWidth) > 0.5f)
            {
                entry.CachedMessage = message;
                entry.CachedColor = style.SecondaryForegroundColor;
                entry.CachedWidth = maxWidth;
                entry.CachedLayout = engine.CreateLayout(message, new ParagraphStyle
                {
                    TextAlign = global::AwAUI.Text.TextAlign.Center,
                    TextStyle = new TextStyle { FontSize = 12f, Color = style.SecondaryForegroundColor },
                }, maxWidth);
            }
            var layout = entry.CachedLayout;
            layout.Paint(dc, new Point(box.X + 8f, box.Y + box.Height / 2f - layout.Height / 2f));
        }
    }

    private void OpenEntry(StripEntry entry)
    {
        var pipeline = Context?.Services.Images;
        if (pipeline is null) return;
        switch (entry.Result?.Status)
        {
            case ImageLoadStatus.NeedsConsent when !string.IsNullOrEmpty(entry.Result.Host):
                pipeline.Approve(entry.Result.Host);
                StartLoad(pipeline, entry);
                return;
            case ImageLoadStatus.Failed:
                pipeline.ForgetFailure(entry.Url);
                StartLoad(pipeline, entry);
                return;
            case ImageLoadStatus.Loaded:
                if (allowMediaZoom is not null && !allowMediaZoom()) return;
                var lease = pipeline.TryGetCached(entry.Url, (int)StripHeight * 2);
                if (lease is null) return;
                if (!_viewerLeasePassed)
                {
                    _viewerLease?.Dispose();
                }
                _viewerEntry = entry;
                _viewerLease = lease;
                _viewerLeasePassed = false;
                InvalidateStructure();
                return;
        }
    }

    protected override void OnDetachedFromTree()
    {
        _detached = true;
        ClearEntries();
        base.OnDetachedFromTree();
    }
}

internal sealed class LegacyInfoAlertRule : IBlockSyntaxRule
{
    public string OpeningCharacters => ">";

    public bool TryOpen(ReadOnlySpan<char> line, out BlockRuleState state)
    {
        if (line.Length < 8 || line[0] != '>')
        {
            state = default;
            return false;
        }
        var rest = line[1..].Trim();
        if (!rest.Equals("[!INFO]", StringComparison.OrdinalIgnoreCase))
        {
            state = default;
            return false;
        }
        state = new BlockRuleState
        {
            Kind = BlockRuleKind.RawBody,
            Name = "vex-info-alert",
            ConsumedLength = line.Length,
            CloseAfterLine = false,
            SawClose = true,
        };
        return true;
    }

    public BlockContinueResult TryContinue(ReadOnlySpan<char> line, ref BlockRuleState state)
    {
        var trimmed = line.TrimStart();
        if (trimmed.Length > 0 && trimmed[0] == '>')
        {
            return BlockContinueResult.Continue;
        }
        return BlockContinueResult.None;
    }

    public MarkdownBlock Build(in BlockRuleState state, ImmutableArray<MarkdownBlock> children, string? rawContent, bool isOpen, SourceRange range)
    {
        var lines = (rawContent ?? string.Empty).Split('\n');
        var body = new System.Text.StringBuilder();
        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.TrimEnd('\r').TrimStart();
            if (trimmed.StartsWith('>'))
            {
                trimmed = trimmed.Length > 1 && trimmed[1] == ' ' ? trimmed[2..] : trimmed[1..];
            }
            if (body.Length > 0) body.Append('\n');
            body.Append(trimmed);
        }
        var parsed = MarkdownParser.Parse(body.ToString());
        return new AlertBlock("NOTE", parsed) { Range = range };
    }
}
