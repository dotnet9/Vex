using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;
using StreamMark.AwAUI.Images;

namespace StreamMark.AwAUI.Rendering;

/// <summary>
/// 全屏图片 / 图表查看器：支持 Portal 覆盖层预览、滚轮缩放、工具栏放大 / 缩小 / 100% 复位、拖动平移，
/// 以及点击背景、点击关闭按钮或按 <c>Esc</c> 关闭。不依赖宿主主题模板。
/// </summary>
public sealed class ImageViewer : Component
{
    private const double DefaultZoomStep = 1.25;

    private readonly State<ImageLease?> _fullLease = new((ImageLease?)null);
    private readonly State<double> _zoom = new(1.0);
    private readonly State<Point> _offset = new(default(Point));
    private readonly State<bool> _closed = new(false);

    private ImageLease? _previewLease;
    private CancellationTokenSource? _cts;
    private bool _dragging;
    private bool _moved;
    private Point _dragStart;
    private Point _dragOrigin;
    private bool _actualSize;
    private Size _lastViewport;
    private Rect _lastImageRect;

    /// <summary>直接预览的 <see cref="IMarkdownImage"/>（光栅位图或 SVG）。</summary>
    public IMarkdownImage? Image { get; set; }

    /// <summary>自定义可绘制内容的自然尺寸（用于图表等非位图预览）。</summary>
    public Size ContentSize { get; set; }

    /// <summary>自定义内容绘制委托（与 <see cref="ContentSize"/> 配合使用）。</summary>
    public Action<DrawingContext, Rect>? DrawContent { get; set; }

    /// <summary>内容卡片底色（在深色遮罩上显示主题色图表时提供对比度）。</summary>
    public Color? ContentBackground { get; set; }

    /// <summary>可选异步高清加载管线与地址。</summary>
    public ImagePipeline? Pipeline { get; set; }
    public string? Url { get; set; }
    public ImageLease? InitialLease { get; set; }

    /// <summary>底部说明文字（兼容 <see cref="Alt"/>）。</summary>
    public string? Caption { get; set; }

    /// <summary><see cref="Caption"/> 的别名，便于直接传入 Markdown 图片的 alt 文本。</summary>
    public string? Alt
    {
        get => Caption;
        set => Caption = value;
    }

    public MarkdownStyle? Style { get; set; }
    public double MinZoom { get; set; } = 0.25;
    public double MaxZoom { get; set; } = 8.0;
    public bool ShowToolbar { get; set; } = true;
    public int ZOrder { get; set; } = 900;

    public Action? OnClose { get; set; }
    public Action<ImageViewer>? OnReady { get; set; }

    /// <summary>查看器关闭时触发（只触发一次）。</summary>
    public event EventHandler? Closed;

    /// <summary>当前缩放倍率（1.0 表示按视口适配）。</summary>
    public double Zoom => _zoom.Peek();

    /// <summary>当前缩放百分比（如 100、125）。</summary>
    public int ZoomPercent => (int)Math.Round(_zoom.Peek() * 100.0);

    /// <summary>当前平移偏移（逻辑像素）。</summary>
    public Point Offset => _offset.Peek();

    /// <summary>是否已关闭。</summary>
    public bool IsClosed => _closed.Peek();

    /// <summary>放大。</summary>
    public void ZoomIn(double factor = DefaultZoomStep)
    {
        if (factor <= 0 || !double.IsFinite(factor)) return;
        SetZoom(_zoom.Peek() * factor);
    }

    /// <summary>缩小。</summary>
    public void ZoomOut(double factor = DefaultZoomStep)
    {
        if (factor <= 0 || !double.IsFinite(factor)) return;
        SetZoom(_zoom.Peek() / factor);
    }

    /// <summary>设置缩放倍率并夹紧到 [<see cref="MinZoom"/>, <see cref="MaxZoom"/>]。</summary>
    public void SetZoom(double zoom)
    {
        if (!double.IsFinite(zoom)) return;
        var min = Math.Max(0.05, MinZoom);
        var max = Math.Max(min, MaxZoom);
        var clamped = Math.Clamp(zoom, min, max);
        if (Math.Abs(clamped - _zoom.Peek()) > 1e-4)
        {
            _actualSize = false;
            _zoom.Value = clamped;
        }
    }

    /// <summary>重置缩放与平移到初始适配状态。</summary>
    public void ResetZoom()
    {
        _actualSize = false;
        _zoom.Value = 1.0;
        _offset.Value = default;
    }

    /// <summary>在适配视图与 100% 原始尺寸之间切换。</summary>
    public void ToggleActualSize()
    {
        var nat = ResolveNaturalSize();
        if (_actualSize || nat.Width <= 0 || nat.Height <= 0 || _lastViewport.Width <= 0 || _lastViewport.Height <= 0)
        {
            ResetZoom();
            return;
        }
        var fit = Math.Min(1.0, Math.Min(_lastViewport.Width / nat.Width, _lastViewport.Height / nat.Height));
        if (fit > 0.01 && fit < 0.999)
        {
            _actualSize = true;
            _offset.Value = default;
            _zoom.Value = Math.Clamp(1.0 / fit, Math.Max(0.05, MinZoom), Math.Max(1.0, MaxZoom));
        }
        else
        {
            ResetZoom();
        }
    }

    /// <summary>平移预览内容。</summary>
    public void Pan(float deltaX, float deltaY)
    {
        var current = _offset.Peek();
        _offset.Value = new Point(current.X + deltaX, current.Y + deltaY);
    }

    /// <summary>关闭查看器（幂等；<see cref="Closed"/> 与 <see cref="OnClose"/> 仅触发一次）。</summary>
    public void Close()
    {
        if (_closed.Peek())
        {
            return;
        }
        _closed.Value = true;
        Closed?.Invoke(this, EventArgs.Empty);
        OnClose?.Invoke();
    }

    /// <summary>创建全屏图片预览节点，便于传入 <see cref="RenderContext.SetOverlay"/>。</summary>
    public static Node Show(IMarkdownImage image, string? caption = null, MarkdownStyle? style = null, Action? onClose = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new ImageViewer
        {
            Image = image,
            Caption = caption,
            Style = style,
            OnClose = onClose,
        };
    }

    /// <summary>创建自定义可绘制内容（例如图表）的全屏预览节点。</summary>
    public static Node Show(
        Size contentSize,
        Action<DrawingContext, Rect> draw,
        Color? contentBackground = null,
        string? caption = null,
        MarkdownStyle? style = null,
        Action? onClose = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        return new ImageViewer
        {
            ContentSize = contentSize,
            DrawContent = draw,
            ContentBackground = contentBackground,
            Caption = caption,
            Style = style,
            OnClose = onClose,
        };
    }

    protected override bool PropsEqual(Component other) =>
        other is ImageViewer o
        && ReferenceEquals(Image, o.Image)
        && ContentSize == o.ContentSize
        && ReferenceEquals(DrawContent, o.DrawContent)
        && ContentBackground == o.ContentBackground
        && ReferenceEquals(Pipeline, o.Pipeline)
        && string.Equals(Url, o.Url, StringComparison.Ordinal)
        && ReferenceEquals(InitialLease, o.InitialLease)
        && string.Equals(Caption, o.Caption, StringComparison.Ordinal)
        && ReferenceEquals(Style, o.Style)
        && MinZoom.Equals(o.MinZoom)
        && MaxZoom.Equals(o.MaxZoom)
        && ShowToolbar == o.ShowToolbar
        && ZOrder == o.ZOrder;

    protected override void AdoptProps(Component other)
    {
        var o = (ImageViewer)other;
        Image = o.Image;
        ContentSize = o.ContentSize;
        DrawContent = o.DrawContent;
        ContentBackground = o.ContentBackground;
        Pipeline = o.Pipeline;
        Url = o.Url;
        InitialLease = o.InitialLease;
        Caption = o.Caption;
        Style = o.Style;
        MinZoom = o.MinZoom;
        MaxZoom = o.MaxZoom;
        ShowToolbar = o.ShowToolbar;
        ZOrder = o.ZOrder;
        OnClose = o.OnClose;
        OnReady = o.OnReady;
    }

    protected override void OnMount()
    {
        _previewLease = InitialLease;
        if (Pipeline is { } pipeline && !string.IsNullOrEmpty(Url))
        {
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            var root = Root;
            var url = Url;
            _ = Task.Run(async () =>
            {
                try
                {
                    var result = await pipeline.LoadAsync(url, 0, token).ConfigureAwait(false);
                    if (result.Status == ImageLoadStatus.Loaded && result.Lease is { } lease)
                    {
                        StreamUiDispatch.Post(root, () =>
                        {
                            if (token.IsCancellationRequested)
                            {
                                lease.Dispose();
                                return;
                            }
                            _fullLease.Value?.Dispose();
                            _fullLease.Value = lease;
                        });
                    }
                    else
                    {
                        result.Dispose();
                    }
                }
                catch (OperationCanceledException) { }
            }, token);
        }
        OnReady?.Invoke(this);
    }

    protected override void OnUnmount()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        if (_fullLease.Peek() is { } full)
        {
            full.Evict();
            full.Dispose();
        }
        _previewLease?.Dispose();
        _previewLease = null;
    }

    private IMarkdownImage? ResolveActiveImage() => Image ?? _fullLease.Value?.Image ?? _previewLease?.Image;

    private Size ResolveNaturalSize()
    {
        if (ResolveActiveImage() is { } img)
        {
            return img.Size;
        }
        return ContentSize;
    }

    private void HandleWheel(WheelEvent e)
    {
        e.PreventDefault();
        e.StopPropagation();
        if (e.DeltaY < 0)
        {
            ZoomIn(1.15);
        }
        else if (e.DeltaY > 0)
        {
            ZoomOut(1.15);
        }
    }

    private void HandleKeyDown(KeyEvent e)
    {
        switch (e.Key)
        {
            case "Escape":
                e.PreventDefault();
                e.StopPropagation();
                Close();
                break;
            case "+" or "=":
                e.PreventDefault();
                ZoomIn();
                break;
            case "-" or "_":
                e.PreventDefault();
                ZoomOut();
                break;
            case "0":
                e.PreventDefault();
                ResetZoom();
                break;
        }
    }

    protected override Node Build()
    {
        if (_closed.Value)
        {
            return new Fragment();
        }

        var activeImage = ResolveActiveImage();
        var zoom = _zoom.Value;
        var offset = _offset.Value;
        var zoomLabel = FormattableString.Invariant($"{(int)Math.Round(zoom * 100)}%");

        var toolbarButtons = new NodeList(5);
        if (ShowToolbar)
        {
            toolbarButtons.Add(MarkdownActionButton.Build(
                MarkdownIcons.ZoomOut,
                "Zoom out",
                Color.White,
                Color.FromRgba(255, 255, 255, 48),
                false,
                () => ZoomOut()));
            toolbarButtons.Add(MarkdownActionButton.Build(
                MarkdownIcons.Expand,
                "Reset zoom",
                Color.White,
                Color.FromRgba(255, 255, 255, 48),
                false,
                ResetZoom,
                zoomLabel));
            toolbarButtons.Add(MarkdownActionButton.Build(
                MarkdownIcons.ZoomIn,
                "Zoom in",
                Color.White,
                Color.FromRgba(255, 255, 255, 48),
                false,
                () => ZoomIn()));
        }
        toolbarButtons.Add(MarkdownActionButton.Build(
            MarkdownIcons.Close,
            "Close",
            Color.White,
            Color.FromRgba(255, 255, 255, 48),
            false,
            Close));

        var overlayChildren = new NodeList(3)
        {
            new Div
            {
                Style = "position:fixed;top:16px;right:16px;display:flex;align-items:center;gap:4px;padding:4px 6px;border-radius:8px;background:rgba(0,0,0,0.55);",
                OnClick = e => e.StopPropagation(),
                Children = toolbarButtons,
            },
            new DrawingSurface
            {
                Style = "width:100%;height:100%;max-width:90vw;max-height:85vh;cursor:grab;",
                AlwaysRepaint = true,
                OnWheel = HandleWheel,
                OnPointerDown = e =>
                {
                    if (e.Button != PointerButtons.Left) return;
                    e.StopPropagation();
                    _dragging = true;
                    _moved = false;
                    _dragStart = e.Position;
                    _dragOrigin = _offset.Peek();
                },
                OnPointerMove = e =>
                {
                    if (!_dragging) return;
                    var dx = e.Position.X - _dragStart.X;
                    var dy = e.Position.Y - _dragStart.Y;
                    if (MathF.Abs(dx) + MathF.Abs(dy) > 3f)
                    {
                        _moved = true;
                    }
                    _offset.Value = new Point(_dragOrigin.X + dx, _dragOrigin.Y + dy);
                },
                OnPointerUp = e =>
                {
                    if (!_dragging) return;
                    _dragging = false;
                    e.StopPropagation();
                },
                OnClick = e =>
                {
                    e.StopPropagation();
                    if (!_moved && !_lastImageRect.IsEmpty && !_lastImageRect.Contains(e.Position))
                    {
                        Close();
                    }
                },
                Draw = ctx =>
                {
                    var box = ctx.ContentBox;
                    _lastViewport = box.Size;
                    var nat = activeImage?.Size ?? ContentSize;
                    if (nat.Width <= 0 || nat.Height <= 0)
                    {
                        _lastImageRect = default;
                        return;
                    }
                    var fitScale = MathF.Min(1f, MathF.Min(box.Width / nat.Width, box.Height / nat.Height));
                    var effectiveScale = fitScale * (float)zoom;
                    var w = nat.Width * effectiveScale;
                    var h = nat.Height * effectiveScale;
                    var dst = new Rect(
                        box.X + (box.Width - w) * 0.5f + offset.X,
                        box.Y + (box.Height - h) * 0.5f + offset.Y,
                        w,
                        h);
                    _lastImageRect = dst;
                    if (ContentBackground is { } contentBg)
                    {
                        ctx.DrawingContext.FillRoundRect(new RoundRect(dst.Inflate(16f), 8f), contentBg);
                    }
                    if (activeImage is not null)
                    {
                        activeImage.Draw(ctx.DrawingContext, dst);
                    }
                    else
                    {
                        DrawContent?.Invoke(ctx.DrawingContext, dst);
                    }
                },
            },
        };

        if (!string.IsNullOrWhiteSpace(Caption))
        {
            overlayChildren.Add(new Text(Caption)
            {
                Style = "margin-top:12px;font-size:13px;color:rgba(255,255,255,0.88);text-align:center;",
            });
        }

        var backdrop = new Div
        {
            TabIndex = 0,
            Style = "position:fixed;inset:0;background:rgba(0,0,0,0.85);display:flex;flex-direction:column;align-items:center;justify-content:center;padding:32px;outline:none;",
            OnClick = _ => Close(),
            OnKeyDown = HandleKeyDown,
            OnWheel = HandleWheel,
            Children = overlayChildren,
        };
        backdrop.Attributes["data-slot"] = "streammark-image-viewer";
        backdrop.Attributes["data-zoom"] = zoomLabel;

        return new Portal
        {
            ZOrder = ZOrder,
            Children = [backdrop],
        };
    }
}
