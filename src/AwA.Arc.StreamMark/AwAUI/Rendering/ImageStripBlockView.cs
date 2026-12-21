using System.Collections.Immutable;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Graphics.Text;
using AwAUI.Text;
using StreamMark.AwAUI.Extensions;
using AwAUI.UI;
using StreamMark.AwAUI.Images;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Rendering;

/// <summary>图片条带：≥2 张图的段落横向滚动展示，点击放大 / 授权 / 重试。</summary>
public sealed class ImageStripBlockView : BlockView
{
    internal const float StripHeight = 240f;
    private const float Gap = 10f;
    private const float FallbackAspect = 3f / 2f;

    private readonly List<ImageSlot> _slots = [];
    private ImmutableArray<string> _sources = [];
    private ImmutableArray<string> _alts = [];
    private string? _resolvedBase;

    protected override void OnUpdate(RenderContext context, MarkdownBlock? previous, MarkdownBlock block, int topKey, ref int segment, bool contextChanged)
    {
        var strip = (ImageStripBlock)block;
        if (!contextChanged && previous is ImageStripBlock old && SourcesEqual(old.Sources, strip.Sources)) return;
        _resolvedBase = context.ImageBaseUri;
        RebuildSlots(context, strip);
        InvalidateStructure();
    }

    private void RebuildSlots(RenderContext context, ImageStripBlock strip)
    {
        foreach (var slot in _slots)
        {
            slot.Dispose();
        }
        _slots.Clear();
        _sources = strip.Sources;
        _alts = strip.Alts;
        var pipeline = context.Services.Images;
        foreach (var raw in strip.Sources)
        {
            var url = StreamMark.AwAUI.Extensions.MarkdownServices.ResolveImageUrl(raw, context.ImageBaseUri);
            var slot = new ImageSlot(() => InvalidateMeasure(), () => Root);
            slot.Ensure(pipeline, url, (int)StripHeight * 2);
            _slots.Add(slot);
        }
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
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        var children = new NodeList(_slots.Count);
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var alt = i < _alts.Length ? _alts[i] : string.Empty;
            var index = i;
            var aspect = slot.PixelSize is { } size && size.Width > 0
                ? size.Width / (float)size.Height
                : FallbackAspect;
            var width = MathF.Max(120f, StripHeight * aspect);
            var surface = new DrawingSurface
            {
                Width = width,
                Height = StripHeight,
                Style = FormattableString.Invariant($"display:block;width:{width:F0}px;height:{StripHeight:F0}px;flex-shrink:0;border-radius:6px;border:1px solid {border};"),
                Measure = ctx => new Size(width, StripHeight),
                Draw = ctx => DrawSlot(ctx.DrawingContext, slot, alt, style, ctx.ContentBox),
            };
            children.Add(new Button
            {
                AriaLabel = string.IsNullOrEmpty(alt) ? "Image" : alt,
                Style = "display:inline-flex;border:none;background:transparent;padding:0;cursor:pointer;flex-shrink:0;",
                OnClick = e =>
                {
                    e.StopPropagation();
                    OpenSlot(index, slot, alt);
                },
                Children = [surface],
            });
        }
        return new Div
        {
            Style = FormattableString.Invariant(
                $"display:flex;flex-direction:row;align-items:center;gap:{Gap:F0}px;width:100%;overflow-x:auto;padding:4px 0;margin-bottom:6px;"),
            Children = children,
        };
    }

    private void DrawSlot(DrawingContext dc, ImageSlot slot, string alt, MarkdownStyle style, Rect box)
    {
        if (slot.Image is { } image)
        {
            image.Draw(dc, box);
            return;
        }
        var muted = MarkdownStyle.ToCss(style.SecondaryForegroundColor);
        dc.FillRoundRect(new RoundRect(box, 6f), style.CodeBackgroundColor);
        var message = slot.Status switch
        {
            ImageLoadStatus.NeedsConsent => $"Load from {slot.Host} (click)",
            ImageLoadStatus.Failed => "Failed · click to retry",
            ImageLoadStatus.Blocked => "Blocked",
            _ => "Loading image…",
        };
        var engine = Root?.TextEngine;
        if (engine is not null)
        {
            var layout = engine.CreateLayout(message, new ParagraphStyle
            {
                TextAlign = global::AwAUI.Text.TextAlign.Center,
                TextStyle = new TextStyle { FontSize = 12f, Color = style.SecondaryForegroundColor },
            }, box.Width - 16f);
            layout.Paint(dc, new Point(box.X + 8f, box.Y + box.Height / 2f - layout.Height / 2f));
        }
    }

    private void OpenSlot(int index, ImageSlot slot, string alt)
    {
        switch (slot.Status)
        {
            case ImageLoadStatus.NeedsConsent:
                slot.Approve();
                return;
            case ImageLoadStatus.Failed:
                slot.Retry();
                return;
            case ImageLoadStatus.Loaded:
                Context?.OnImageClicked?.Invoke(new ImageClickedEventArgs(slot.Url, alt));
                if (slot.AcquireLease() is { } lease && Context is not null)
                {
                    Context.SetOverlay?.Invoke(new ImageViewer
                    {
                        Pipeline = slot.Pipeline!,
                        Url = slot.Url,
                        Alt = alt,
                        InitialLease = lease,
                        Style = Context.Style,
                    });
                }
                return;
        }
    }

    protected override void OnDetachedFromTree()
    {
        foreach (var slot in _slots)
        {
            slot.Dispose();
        }
        _slots.Clear();
        base.OnDetachedFromTree();
    }
}
