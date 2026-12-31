using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.Controls;
using AwAUI.Graphics;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal sealed class VexDiagramBlockView(Func<CodeBlock, string, bool>? onSourceEdit, bool showActions = true) : BlockView
{
    private const double HeaderHeight = 34;
    private const double Padding = 14;
    private const double MaxDiagramHeight = 6000;
    private const string ShowCodeState = "vex.diagram.code";

    private static readonly Action<PointerEvent> StopPointerDown = static e => e.StopPropagation();

    private readonly bool _showActions = showActions;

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

    private DiagramResult? _diagram;
    private string? _error;
    private bool _showCode;
    private bool _editingSource;
    private string _sourceDraft = string.Empty;
    private bool _copied;
    private bool _fullscreen;
    private IDisposable? _copiedTimer;
    private string _titleText = "mermaid";
    private string _codeText = string.Empty;
    private DiagramRenderKey _renderKey;
    private bool _hasRenderKey;
    private ulong _renderGeneration;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var code = (CodeBlock)block;
        _ = KeyFor(context, topKey, ref segment);
        var showCode = context.State.Get(topKey, ShowCodeState, false);
        var titleText = code.Language ?? "mermaid";
        var structureChanged = contextChanged || previous is null
            || showCode != _showCode
            || !string.Equals(titleText, _titleText, StringComparison.Ordinal)
            || !string.Equals(code.Code, _codeText, StringComparison.Ordinal);

        _showCode = showCode;
        _titleText = titleText;
        _codeText = code.Code;

        var env = ResolveEnvironment(context.Style);
        var renderer = context.Services.FindDiagramRenderer(code.Language);
        var key = new DiagramRenderKey(
            renderer,
            code.Language,
            env.IsDark,
            env.Foreground,
            env.Background,
            env.Accent,
            env.FontFamily,
            env.FontSize,
            code.Code);
        if (!_hasRenderKey || key != _renderKey)
        {
            _renderKey = key;
            _hasRenderKey = true;
            if (renderer is not null)
            {
                _diagram = null;
                _error = null;
                var language = code.Language ?? string.Empty;
                var source = code.Code;
                var gen = ++_renderGeneration;
                RunInBackground(
                    gen,
                    ct => renderer.RenderAsync(language, source, env, ct),
                    result =>
                    {
                        if (gen != _renderGeneration || key != _renderKey) return;
                        _diagram = result;
                        _error = result is null ? "Diagram could not be rendered." : null;
                        InvalidateStructure();
                    },
                    ex =>
                    {
                        if (gen != _renderGeneration || key != _renderKey) return;
                        _diagram = null;
                        _error = ex.Message;
                        InvalidateStructure();
                    });
            }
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

    private async Task CopyAsync()
    {
        try
        {
            if (Root?.Input.Clipboard is not { } clipboard) return;
            await clipboard.SetTextAsync(_codeText);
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
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[VexDiagramBlockView.Copy] {error.Message}", error);
        }
    }

    private void ToggleShowCode()
    {
        _showCode = !_showCode;
        if (!_showCode) _editingSource = false;
        Context?.State.Set(TopKey, ShowCodeState, _showCode);
        InvalidateStructure();
    }

    private void ToggleSourceEdit()
    {
        if (Block is not CodeBlock) return;
        if (!_editingSource)
        {
            _sourceDraft = _codeText;
            _showCode = true;
            _editingSource = true;
            Context?.State.Set(TopKey, ShowCodeState, _showCode);
            InvalidateStructure();
            return;
        }
        ApplySourceEdit();
    }

    private void ApplySourceEdit()
    {
        if (Block is CodeBlock code && onSourceEdit?.Invoke(code, _sourceDraft) == true)
        {
            _editingSource = false;
            _showCode = false;
            Context?.State.Set(TopKey, ShowCodeState, _showCode);
        }
        InvalidateStructure();
    }

    private void CancelSourceEdit()
    {
        _editingSource = false;
        InvalidateStructure();
    }

    private void OpenFullscreen()
    {
        if (_diagram is null) return;
        _fullscreen = true;
        InvalidateStructure();
    }

    private void CloseFullscreen()
    {
        _fullscreen = false;
        InvalidateStructure();
    }

    protected override void OnDetachedFromTree()
    {
        base.OnDetachedFromTree();
        _copiedTimer?.Dispose();
        _copiedTimer = null;
        _diagram = null;
        _hasRenderKey = false;
    }

    public override Node BuildNode()
    {
        if (Context is null || Block is not CodeBlock) return new Div();
        var style = Context.Style;
        var bg = MarkdownStyle.ToCss(style.CodeBackgroundColor);
        var border = MarkdownStyle.ToCss(style.CodeBorderColor);
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var fg = MarkdownStyle.ToCss(style.ForegroundColor);

        var buttons = new NodeList(4);
        if (_showActions)
        {
            if (_diagram is not null)
            {
                buttons.Add(BuildActionButton("Fullscreen", "⛶", muted, OpenFullscreen));
            }
            buttons.Add(BuildActionButton(_showCode ? "Show diagram" : "Show source", _showCode ? "◈" : "</>", muted, ToggleShowCode));
            buttons.Add(BuildActionButton(_copied ? "Copied" : "Copy", _copied ? "✓" : "⧉", muted, () => _ = CopyAsync()));
            if (_diagram is not null && onSourceEdit is not null)
            {
                buttons.Add(BuildActionButton(_editingSource ? "Apply source" : "Edit source", _editingSource ? "✓" : "✎", muted, ToggleSourceEdit));
            }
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
                    if (h > (float)MaxDiagramHeight)
                    {
                        scale *= (float)MaxDiagramHeight / h;
                        h = (float)MaxDiagramHeight;
                    }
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
            var codeContent = new NodeList(3);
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
                    TextChanged = value => _sourceDraft = value ?? string.Empty,
                    AcceptsReturn = true,
                    Style = "display:block;width:100%;margin:10px 14px 4px 14px;font-family:monospace;",
                });
                codeContent.Add(new Div
                {
                    Style = "display:flex;justify-content:flex-end;gap:6px;padding:0 14px 12px 14px;",
                    Children =
                    [
                        BuildActionButton("Apply source", "✓", muted, ApplySourceEdit),
                        BuildActionButton("Cancel editing", "✕", muted, CancelSourceEdit),
                    ],
                });
            }
            else
            {
                codeContent.Add(new Div
                {
                    Style = "display:block;width:100%;overflow-x:auto;padding:10px 14px 12px 14px;",
                    Children =
                    [
                        new Text(_codeText)
                        {
                            Style = FormattableString.Invariant($"font-family:monospace;font-size:{style.CodeFontSize:F1}px;line-height:{style.CodeLineHeight:F1}px;color:{fg};white-space:pre;"),
                        },
                    ],
                });
            }
            body = new Div { Style = "display:flex;flex-direction:column;width:100%;", Children = codeContent };
        }

        var rootChildren = new NodeList(3)
        {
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
        };

        if (_fullscreen && _diagram is { } fullDiagram)
        {
            rootChildren.Add(new ImageViewer
            {
                Style = style,
                ContentSize = fullDiagram.Size,
                ContentBackground = style.CodeBackgroundColor,
                Caption = _titleText,
                DrawContent = (dc, dst) => fullDiagram.Draw(dc, dst),
                OnClose = CloseFullscreen,
            });
        }

        return new Div
        {
            Style = FormattableString.Invariant($"display:flex;flex-direction:column;width:100%;background:{bg};border:1px solid {border};border-radius:{style.CornerRadius:F0}px;overflow:hidden;"),
            Children = rootChildren,
        };
    }

    private static Node BuildActionButton(string label, string glyph, string color, Action onClick) => new Div
    {
        Role = Role.Button,
        AriaLabel = label,
        Style = FormattableString.Invariant($"display:inline-flex;align-items:center;justify-content:center;width:24px;height:24px;border-radius:4px;cursor:pointer;color:{color};font-size:12px;user-select:none;"),
        OnPointerDown = StopPointerDown,
        OnClick = e =>
        {
            e.StopPropagation();
            onClick();
        },
        Children = [new Text(glyph) { Style = $"color:{color};font-size:12px;" }],
    };

    public override IEnumerable<ISelectableSegment> Segments() => [];
}
