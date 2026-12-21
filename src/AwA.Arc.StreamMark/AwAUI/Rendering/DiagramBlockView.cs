using System.Runtime.CompilerServices;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;
using AwAUI.Controls;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 图表代码块（如 Mermaid）：代码块闭合后后台渲染；渲染完成前与失败时回退源码；
/// 头部支持图表 / 源码切换、复制、全屏查看与插件图表操作，结果按环境与代码 LRU 缓存。
/// </summary>
public sealed class DiagramBlockView : BlockView
{
    private const double HeaderHeight = 34;
    private const double Padding = 14;
    private const string ShowCodeState = "diagram.code";
    internal const double MaxDiagramHeight = 6000;

    private readonly record struct DiagramRenderKey(
        IDiagramRenderer? Renderer,
        string? Language,
        bool IsDark,
        Color Foreground,
        Color Background,
        Color Accent,
        string? FontFamily,
        double FontSize,
        string Code);

    private static readonly BlockResultCache<DiagramRenderKey, DiagramResult> DiagramCache = new(64);

    private readonly CodeTextView _code = new();
    private DiagramResult? _diagram;
    private string? _error;
    private bool _editingSource;
    private string _sourceDraft = "";
    private bool _showCode;
    private bool _copied;
    private IDisposable? _copiedTimer;
    private DiagramRenderKey _renderKey;
    private bool _hasRenderKey;
    private string _titleText = "diagram";
    private CancellationTokenSource? _cts;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var code = (CodeBlock)block;
        var segmentKey = KeyFor(context, topKey, ref segment);
        var shared = CodeBlockState.For(context, topKey, code.Language, segmentKey.Segment, Root);
        shared.Update(code.Code);
        _code.Set(context, segmentKey, shared, 0, int.MaxValue, wrap: false, showLineNumbers: false, firstLineNumber: 1);
        var showCode = context.State.Get(topKey, StateKey(ShowCodeState, segmentKey.Segment), false);
        var titleText = code.Language ?? "diagram";
        var structureChanged = contextChanged || previous is null || showCode != _showCode || !string.Equals(titleText, _titleText, StringComparison.Ordinal);
        _showCode = showCode;
        _titleText = titleText;

        var env = ResolveEnvironment(context.Style);
        var renderer = context.Services.FindDiagramRenderer(code.Language);
        var key = new DiagramRenderKey(renderer, code.Language, env.IsDark, env.Foreground, env.Background, env.Accent, env.FontFamily, env.FontSize, code.Code);
        if (!_hasRenderKey || key != _renderKey)
        {
            _renderKey = key;
            _hasRenderKey = true;
            StartRender(code, env, renderer);
            structureChanged = true;
        }
        if (structureChanged)
        {
            InvalidateStructure();
        }
    }

    private static DiagramRenderContext ResolveEnvironment(MarkdownStyle style)
    {
        var backdrop = style.IsDark ? Color.FromRgb(0x1E, 0x1E, 0x1E) : Color.White;
        var surface = DiagramRenderContext.Flatten(style.CodeBackgroundColor, backdrop);
        return new DiagramRenderContext(
            style.IsDark,
            DiagramRenderContext.Flatten(style.ForegroundColor, surface),
            surface,
            DiagramRenderContext.Flatten(style.LinkForegroundColor, surface),
            style.FontFamilies.Count > 0 ? style.FontFamilies[0] : null,
            style.FontSize);
    }

    private void StartRender(CodeBlock code, DiagramRenderContext renderContext, IDiagramRenderer? renderer)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        if (DiagramCache.TryGet(_renderKey, out var cached))
        {
            _diagram = cached;
            _error = null;
            return;
        }
        if (renderer is null) return;
        _diagram = null;
        _error = null;
        var key = _renderKey;
        var language = code.Language ?? "";
        var source = code.Code;
        var root = Root;
        _ = Task.Run(async () =>
        {
            DiagramResult? result = null;
            string? error = null;
            try
            {
                result = await renderer.RenderAsync(language, source, renderContext, token).ConfigureAwait(false);
                if (result is null) error = "Diagram could not be rendered.";
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { error = ex.Message; }
            StreamUiDispatch.Post(Root ?? root, () =>
            {
                if (token.IsCancellationRequested || key != _renderKey)
                {
                    result?.Dispose();
                    return;
                }
                if (result is not null)
                {
                    DiagramCache.Set(key, result);
                    _diagram = result;
                    _error = null;
                }
                else
                {
                    _diagram = null;
                    _error = error;
                }
                InvalidateStructure();
            });
        }, CancellationToken.None);
    }

    private async Task CopyAsync()
    {
        if (Root?.Input.Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(_code.Text);
        _copied = true;
        InvalidateStructure();
        _copiedTimer?.Dispose();
        _copiedTimer = Root.Clock?.Schedule(TimeSpan.FromSeconds(1.5), () =>
        {
            _copied = false;
            _copiedTimer = null;
            InvalidateStructure();
        });
    }

    private void OpenFullscreen()
    {
        if (Context is null || _diagram is not { } diagram) return;
        var style = Context.Style;
        var surface = new DrawingSurface
        {
            Style = "display:block;width:100%;height:72vh;",
            Measure = ctx =>
            {
                var nat = diagram.Size;
                var w = float.IsFinite(ctx.AvailableWidth) ? ctx.AvailableWidth : MathF.Max(320f, nat.Width);
                var h = float.IsFinite(ctx.AvailableHeight) && ctx.AvailableHeight > 0
                    ? ctx.AvailableHeight
                    : (nat.Width > 0 && nat.Height > 0 ? Math.Clamp(w * (nat.Height / nat.Width), 240f, 720f) : 420f);
                return new Size(w, h);
            },
            Draw = ctx =>
            {
                var nat = diagram.Size;
                if (nat.Width <= 0 || nat.Height <= 0) return;
                var pad = 16f;
                var availW = MathF.Max(1f, ctx.ContentBox.Width - pad * 2f);
                var availH = MathF.Max(1f, ctx.ContentBox.Height - pad * 2f);
                var scale = MathF.Min(availW / nat.Width, availH / nat.Height);
                var w = nat.Width * scale;
                var h = nat.Height * scale;
                var dst = new Rect(ctx.ContentBox.X + (ctx.ContentBox.Width - w) * 0.5f, ctx.ContentBox.Y + (ctx.ContentBox.Height - h) * 0.5f, w, h);
                diagram.Draw(ctx.DrawingContext, dst);
            },
        };
        Context.SetOverlay?.Invoke(BlockOverlay.CreateFullscreenContent(
            surface,
            style,
            onClose: () => Context.SetOverlay?.Invoke(null),
            title: _titleText));
    }

    protected override void OnDetachedFromTree()
    {
        base.OnDetachedFromTree();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _copiedTimer?.Dispose();
        _copiedTimer = null;
    }

    public override Node BuildNode()
    {
        if (Context is null || Block is not CodeBlock code) return new Div();
        var style = Context.Style;
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);

        var buttons = new NodeList(5);
        MarkdownActionButton.AddPluginActions(buttons, Context, BlockActionTargets.Diagram, code, this);
        if (_diagram is not null)
        {
            buttons.Add(MarkdownActionButton.Build(MarkdownIcons.Expand, "Fullscreen", style.SecondaryForegroundColor, style.HoverBackgroundColor, false, OpenFullscreen));
        }
        buttons.Add(MarkdownActionButton.Build(_showCode ? MarkdownIcons.Diagram : MarkdownIcons.Code, _showCode ? "Show diagram" : "Show source", style.SecondaryForegroundColor, style.HoverBackgroundColor, _showCode, () =>
        {
            _showCode = !_showCode;
            Context.State.Set(TopKey, StateKey(ShowCodeState, _code.Key.Segment), _showCode);
            InvalidateStructure();
        }));
        buttons.Add(MarkdownActionButton.Build(_copied ? MarkdownIcons.Check : MarkdownIcons.Copy, _copied ? "Copied" : "Copy", style.SecondaryForegroundColor, style.HoverBackgroundColor, false, () => _ = CopyAsync()));
        if (_diagram is not null)
        {
            buttons.Add(MarkdownActionButton.Build(_editingSource ? MarkdownIcons.Check : MarkdownIcons.Wrap, _editingSource ? "Apply source" : "Edit source", style.SecondaryForegroundColor, style.HoverBackgroundColor, _editingSource, ToggleSourceEdit));
        }

        Node body;
        if (!_showCode && _diagram is { } diagram)
        {
            body = new DrawingSurface
            {
                Class = "md-diagram",
                Style = "display:block;width:100%;",
                Measure = ctx =>
                {
                    var nat = diagram.Size;
                    if (nat.Width <= 0 || nat.Height <= 0) return new Size(ctx.AvailableWidth, 80f);
                    var maxW = float.IsFinite(ctx.AvailableWidth) ? MathF.Max(60f, ctx.AvailableWidth - (float)(Padding * 2)) : nat.Width;
                    var scale = nat.Width > maxW ? maxW / nat.Width : 1f;
                    var h = nat.Height * scale;
                    if (h > (float)MaxDiagramHeight) { scale *= (float)MaxDiagramHeight / h; h = (float)MaxDiagramHeight; }
                    return new Size(float.IsFinite(ctx.AvailableWidth) ? ctx.AvailableWidth : nat.Width + (float)(Padding * 2), h + (float)(Padding * 2));
                },
                Draw = ctx =>
                {
                    var nat = diagram.Size;
                    if (nat.Width <= 0 || nat.Height <= 0) return;
                    var innerW = MathF.Max(1f, ctx.ContentBox.Width - (float)(Padding * 2));
                    var innerH = MathF.Max(1f, ctx.ContentBox.Height - (float)(Padding * 2));
                    var scale = MathF.Min(1f, MathF.Min(innerW / nat.Width, innerH / nat.Height));
                    var w = nat.Width * scale;
                    var h = nat.Height * scale;
                    var dst = new Rect(ctx.ContentBox.X + (ctx.ContentBox.Width - w) * 0.5f, ctx.ContentBox.Y + (ctx.ContentBox.Height - h) * 0.5f, w, h);
                    diagram.Draw(ctx.DrawingContext, dst);
                },
            };
        }
        else
        {
            var codeContent = new NodeList(2);
            if (!string.IsNullOrEmpty(_error))
            {
                codeContent.Add(new Text(_error) { Class = "md-diagram-error", Style = "font-size:12px;color:#f85149;padding:8px 14px 0 14px;" });
            }
            if (_editingSource)
            {
                codeContent.Add(new TextBox
                {
                    Class = "md-diagram-source-editor",
                    Text = _sourceDraft,
                    TextChanged = value => _sourceDraft = value ?? "",
                    AcceptsReturn = true,
                    Style = "display:block;width:100%;margin:10px 14px 4px 14px;font-family:monospace;",
                });
                codeContent.Add(new Div
                {
                    Style = "display:flex;justify-content:flex-end;gap:6px;padding:0 14px 12px 14px;",
                    Children =
                    [
                        MarkdownActionButton.Build(MarkdownIcons.Check, "Apply source", style.SecondaryForegroundColor, style.HoverBackgroundColor, false, ApplySourceEdit),
                        MarkdownActionButton.Build(MarkdownIcons.Close, "Cancel editing", style.SecondaryForegroundColor, style.HoverBackgroundColor, false, CancelSourceEdit),
                    ],
                });
            }
            else
            {
                codeContent.Add(new Div
                {
                    Style = "display:block;width:100%;overflow-x:auto;padding:10px 14px 12px 14px;",
                    Children = [new CodeTextViewHost { View = _code }],
                });
            }
            body = new Div { Style = "display:flex;flex-direction:column;width:100%;", Children = codeContent };
        }

        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;width:100%;background:{bg};border:1px solid {border};border-radius:{style.CornerRadius:F0}px;overflow:hidden;"),
            Children =
            [
                new Div
                {
                    Style = FormattableString.Invariant($"display:flex;align-items:center;justify-content:space-between;height:{HeaderHeight:F0}px;padding:0 8px 0 14px;border-bottom:1px solid {border};"),
                    Children =
                    [
                        new Text(_titleText) { Style = FormattableString.Invariant($"font-size:{style.CodeFontSize * 0.92:F1}px;color:{muted};font-family:monospace;") },
                        new Div { Style = "display:flex;align-items:center;gap:2px;", Children = buttons },
                    ],
                },
                body,
            ],
        };
    }

    private void ToggleSourceEdit()
    {
        if (Block is not CodeBlock) return;
        if (!_editingSource)
        {
            _sourceDraft = _code.Text;
            _showCode = true;
            _editingSource = true;
        }
        else
        {
            ApplySourceEdit();
            return;
        }
        if (Context is not null)
        {
            Context.State.Set(TopKey, StateKey(ShowCodeState, _code.Key.Segment), _showCode);
        }
        InvalidateStructure();
    }

    private void ApplySourceEdit()
    {
        if (Block is CodeBlock code
            && Context?.OnDiagramSourceEdit?.Invoke(code, _sourceDraft) == true)
        {
            _editingSource = false;
            _showCode = false;
            Context.State.Set(TopKey, StateKey(ShowCodeState, _code.Key.Segment), _showCode);
        }
        InvalidateStructure();
    }

    private void CancelSourceEdit()
    {
        _editingSource = false;
        InvalidateStructure();
    }

    public override IEnumerable<ISelectableSegment> Segments() => [_code];
}
