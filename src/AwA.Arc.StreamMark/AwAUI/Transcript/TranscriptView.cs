using System.Collections.ObjectModel;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.AwAUI.Themes;

namespace StreamMark.AwAUI.Transcript;

/// <summary>
/// 长会话视图：滚动容器 + <see cref="TranscriptPanel"/> 虚拟化面板。
/// 向 <see cref="Entries"/> 添加 <see cref="MarkdownEntry"/> / <see cref="ContentEntry"/> 即可。
/// </summary>
public class TranscriptView : Component
{
    private readonly State<int> _version = new(0);
    private readonly State<Node?> _overlay = new((Node?)null);
    private readonly State<Point?> _contextMenuPos = new((Point?)null);
    private readonly Ref<Element> _scrollRef = new();
    private readonly ScrollController _scrollController = new();
    private bool _building;

    public TranscriptView()
    {
        Panel = new TranscriptPanel();
        Panel.SetEntries(Entries);
        Panel.Changed += () =>
        {
            if (!_building) _version.Value = _version.Peek() + 1;
        };
        Panel.SetOverlay = n => _overlay.Value = n;
        Panel.ContextMenuRequested = p =>
        {
            if (EffectiveServices.ContextMenu) _contextMenuPos.Value = p;
        };
        Panel.LinkClicked += (s, e) => { OnLinkClicked?.Invoke(e); LinkClicked?.Invoke(this, e); };
    }

    public ObservableCollection<TranscriptEntry> Entries { get; } = [];
    public TranscriptPanel Panel { get; }

    public IReadOnlyList<TranscriptEntry>? ItemsSource { get; set; }
    public MarkdownServices? Services { get; set; }
    public MarkdownStyle? Style { get; set; }
    public StreamMarkTheme? Theme { get; set; }
    public string? ImageBaseUri { get; set; }
    public Size? ImageMaxSize { get; set; }
    public string? Class { get; set; }
    public string? InlineStyle { get; set; }
    public Action<TranscriptView>? OnReady { get; set; }
    public Action<LinkClickedEventArgs>? OnLinkClicked { get; set; }
    public Action? OnFindRequested { get; set; }

    public event EventHandler<LinkClickedEventArgs>? LinkClicked;
    public event EventHandler? FindRequested;

    public SelectionModel Selection => Panel.Selection;
    public SelectionController SelectionController => Panel.SelectionController;
    public SearchModel Search => Panel.Search;
    public List<OutlineItem> GetOutline() => Panel.GetOutline();
    public void ScrollToPoint(TextPoint point) => Panel.ScrollToPoint(point);
    public bool IsPinnedToBottom => Panel.IsPinnedToBottom;
    public void ScrollToEnd() => Panel.ScrollToEnd();

    public double MaxContentWidth
    {
        get => Panel.MaxContentWidth;
        set => Panel.MaxContentWidth = value;
    }

    public double EntrySpacing
    {
        get => Panel.EntrySpacing;
        set => Panel.EntrySpacing = value;
    }

    private MarkdownServices EffectiveServices =>
        Services ?? (TryUse<MarkdownServices>(out var ctx) ? ctx : MarkdownServices.Default);

    private string? EffectiveImageBaseUri =>
        ImageBaseUri ?? (TryUse<MarkdownImageBaseUri>(out var ctx) ? ctx.Value : null);

    private Size? EffectiveImageMaxSize =>
        ImageMaxSize ?? (TryUse<MarkdownImageMaxSize>(out var ctx) ? ctx.Value : null);

    private MarkdownStyle EffectiveStyle =>
        Style
        ?? Theme?.ToMarkdownStyle()
        ?? (TryUse<MarkdownStyle>(out var ctx) ? ctx
            : TryUse<StreamMarkTheme>(out var themeCtx) ? themeCtx.ToMarkdownStyle()
            : MarkdownStyle.DefaultLight);

    protected override bool PropsEqual(Component other) => false;

    protected override void AdoptProps(Component other)
    {
        var o = (TranscriptView)other;
        ItemsSource = o.ItemsSource;
        Services = o.Services;
        Style = o.Style;
        Theme = o.Theme;
        ImageBaseUri = o.ImageBaseUri;
        ImageMaxSize = o.ImageMaxSize;
        MaxContentWidth = o.MaxContentWidth;
        EntrySpacing = o.EntrySpacing;
        Class = o.Class;
        InlineStyle = o.InlineStyle;
        OnReady = o.OnReady;
        OnLinkClicked = o.OnLinkClicked;
        OnFindRequested = o.OnFindRequested;
    }

    protected override void OnMount()
    {
        Panel.Attach(Root, _scrollRef.Current, _scrollController);
        OnReady?.Invoke(this);
    }

    protected override void OnUnmount() => Panel.Detach();

    protected override Node Build()
    {
        _ = _version.Value;
        var overlay = _overlay.Value;
        var menuPos = _contextMenuPos.Value;

        _building = true;
        BlockView.SuppressStateWriteDepth++;
        try
        {
            if (ItemsSource is not null) Panel.SetEntries(ItemsSource);
            else Panel.SetEntries(Entries);

            var services = EffectiveServices;
            var style = EffectiveStyle;
            Panel.Configure(services, style, EffectiveImageBaseUri, EffectiveImageMaxSize);

            var children = new NodeList(3) { Panel.BuildViewportContent() };
            if (overlay is not null) children.Add(overlay);
            if (menuPos is { } mp && services.ContextMenu)
            {
                children.Add(MarkdownContextMenu.BuildOverlay(
                    mp,
                    services,
                    style,
                    Panel.SelectionController,
                    close: () => _contextMenuPos.Value = null,
                    onFind: () => { OnFindRequested?.Invoke(); FindRequested?.Invoke(this, EventArgs.Empty); }));
            }

            return new Div
            {
                Ref = _scrollRef,
                Class = Class,
                TabIndex = 0,
                ScrollController = _scrollController,
                Style = "display:block;width:100%;height:100%;overflow-y:auto;overflow-x:hidden;outline:none;user-select:none;" + (InlineStyle ?? ""),
                OnPointerDown = Panel.SelectionController.HandlePointerDown,
                OnPointerMove = Panel.SelectionController.HandlePointerMove,
                OnPointerUp = Panel.SelectionController.HandlePointerUp,
                OnKeyDown = Panel.SelectionController.HandleKeyDown,
                Children = children,
            };
        }
        finally
        {
            BlockView.SuppressStateWriteDepth--;
            _building = false;
        }
    }
}
