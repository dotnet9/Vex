using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.AwAUI.Themes;
using StreamMark.Core.Model;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI;

/// <summary>
/// 渲染单个 Markdown 文档（非虚拟化，高度随内容增长）。
/// 支持静态 <see cref="Markdown"/> 文本、增量 <see cref="Document"/> 与流式 <see cref="Stream"/>，
/// 以及选区、查找、目录/锚点/源码同步导航、阅读锚点、全文无闪烁刷新 <see cref="RefreshMarkdown"/>、交互式任务复选框与右键菜单。
/// </summary>
public class MarkdownView : Component, ISelectionHost
{
    private readonly State<int> _listVersion = new(0);
    private readonly State<Node?> _activeOverlay = new((Node?)null);
    private readonly State<Point?> _contextMenuPos = new((Point?)null);
    private readonly Ref<Element> _hostRef = new();
    private readonly DocumentPresenter _presenter;
    private readonly SelectionController _selectionController;
    private readonly BlockStateStore _state = new();

    private StreamingDocument? _subscribed;
    private StreamingDocument? _ownDocument;
    private RenderContext? _context;
    private SearchModel? _search;
    private int _snapshotPostPending;
    private bool _attached;
    private bool _building;
    private bool _refreshing;
    private long _refreshVersion;
    private ReadingAnchor? _pendingAnchor;
    private int _anchorAttempts;

    private string? _lastMarkdown;
    private StreamingDocument? _lastDocument;
    private MarkdownStream? _lastStream;
    private MarkdownServices? _lastServices;
    private MarkdownStyle? _lastStyle;
    private string? _lastImageBaseUri;
    private Size? _lastImageMaxSize;
    private bool _lastTaskInteraction;

    public MarkdownView()
    {
        _presenter = new DocumentPresenter(() =>
        {
            if (!_building) _listVersion.Value = _listVersion.Peek() + 1;
        });
        _selectionController = new SelectionController(this);
    }

    public string? Markdown { get; set; }
    public StreamingDocument? Document { get; set; }
    public MarkdownStream? Stream { get; set; }
    public MarkdownServices? Services { get; set; }
    public MarkdownStyle? Style { get; set; }
    public StreamMarkTheme? Theme { get; set; }
    public string? ImageBaseUri { get; set; }
    public Size? ImageMaxSize { get; set; }
    public bool IsTaskInteractionEnabled { get; set; }
    public string? Class { get; set; }
    public string? InlineStyle { get; set; }

    /// <summary>组件挂载后回传存活实例（便于宿主调用 <see cref="Search"/>、<see cref="RefreshMarkdown"/>、<see cref="ScrollToPoint"/> 等命令式方法）。</summary>
    public Action<MarkdownView>? OnReady { get; set; }

    public Action<LinkClickedEventArgs>? OnLinkClicked { get; set; }
    public Action<LinkHoveredEventArgs>? OnLinkHovered { get; set; }
    public Action<ImageClickedEventArgs>? OnImageClicked { get; set; }
    public Action<ComponentClickedEventArgs>? OnComponentClicked { get; set; }
    public Action<TaskToggleRequestedEventArgs>? OnTaskToggleRequested { get; set; }

    /// <summary>图表源码编辑回写：返回 true 表示宿主已接受修改。</summary>
    public Func<StreamMark.Core.Model.CodeBlock, string, bool>? OnDiagramSourceEdit { get; set; }
    public Action? OnFindRequested { get; set; }

    public event EventHandler<LinkClickedEventArgs>? LinkClicked;
    public event EventHandler<LinkHoveredEventArgs>? LinkHovered;
    public event EventHandler<ImageClickedEventArgs>? ImageClicked;
    public event EventHandler<ComponentClickedEventArgs>? ComponentClicked;
    public event EventHandler<TaskToggleRequestedEventArgs>? TaskToggleRequested;
    public event EventHandler? FindRequested;

    public SelectionModel Selection { get; } = new();
    public SelectionController SelectionController => _selectionController;
    public SearchModel Search => _search ??= new SearchModel(this);
    public DocumentSnapshot? Snapshot => _presenter.Applied;
    public int DocumentId { get; private set; }

    public bool IsCurrent(TaskToggleRequestedEventArgs request) =>
        request.DocumentId == DocumentId && _presenter.Applied is { } snapshot && snapshot.Version == request.Version;

    private StreamingDocument? EffectiveDocument => Stream?.Document ?? Document ?? _ownDocument;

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

    protected override bool PropsEqual(Component other) =>
        other is MarkdownView o
        && string.Equals(Markdown, o.Markdown, StringComparison.Ordinal)
        && ReferenceEquals(Document, o.Document)
        && ReferenceEquals(Stream, o.Stream)
        && ReferenceEquals(Services, o.Services)
        && ReferenceEquals(Style, o.Style)
        && ReferenceEquals(Theme, o.Theme)
        && string.Equals(ImageBaseUri, o.ImageBaseUri, StringComparison.Ordinal)
        && ImageMaxSize == o.ImageMaxSize
        && IsTaskInteractionEnabled == o.IsTaskInteractionEnabled
        && string.Equals(Class, o.Class, StringComparison.Ordinal)
        && string.Equals(InlineStyle, o.InlineStyle, StringComparison.Ordinal);

    protected override void AdoptProps(Component other)
    {
        var o = (MarkdownView)other;
        Markdown = o.Markdown;
        Document = o.Document;
        Stream = o.Stream;
        Services = o.Services;
        Style = o.Style;
        Theme = o.Theme;
        ImageBaseUri = o.ImageBaseUri;
        ImageMaxSize = o.ImageMaxSize;
        IsTaskInteractionEnabled = o.IsTaskInteractionEnabled;
        Class = o.Class;
        InlineStyle = o.InlineStyle;
        OnReady = o.OnReady;
        OnLinkClicked = o.OnLinkClicked;
        OnLinkHovered = o.OnLinkHovered;
        OnImageClicked = o.OnImageClicked;
        OnComponentClicked = o.OnComponentClicked;
        OnTaskToggleRequested = o.OnTaskToggleRequested;
        OnFindRequested = o.OnFindRequested;
    }

    protected override void OnMount()
    {
        _attached = true;
        SyncPropsAndApply(initial: true);
        OnReady?.Invoke(this);
    }

    protected override void OnUnmount()
    {
        _attached = false;
        Subscribe(null);
        if (Root is not null) Root.LayoutCompleted -= OnLayoutCompletedForAnchor;
        _state.Clear();
    }

    public void RefreshMarkdown(string? markdown)
    {
        if (Stream is not null || Document is not null)
        {
            throw new InvalidOperationException("RefreshMarkdown only applies when the text comes from the Markdown property, not from Document or Stream.");
        }
        _refreshing = true;
        try
        {
            Markdown = markdown;
            _lastMarkdown = markdown;
            OnSourceChanged();
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void SyncPropsAndApply(bool initial)
    {
        var services = EffectiveServices;
        var style = EffectiveStyle;
        var baseUri = EffectiveImageBaseUri;
        var maxSize = EffectiveImageMaxSize;

        var sourceChanged = initial
            || !ReferenceEquals(_lastStream, Stream)
            || !ReferenceEquals(_lastDocument, Document)
            || (Stream is null && Document is null && _lastMarkdown != Markdown);
        var servicesChanged = initial || !ReferenceEquals(_lastServices, services);
        var contextInputsChanged = initial
            || !ReferenceEquals(_lastStyle, style)
            || _lastImageBaseUri != baseUri
            || _lastImageMaxSize != maxSize
            || _lastTaskInteraction != IsTaskInteractionEnabled;

        _lastStream = Stream;
        _lastDocument = Document;
        _lastMarkdown = Markdown;
        _lastServices = services;
        _lastStyle = style;
        _lastImageBaseUri = baseUri;
        _lastImageMaxSize = maxSize;
        _lastTaskInteraction = IsTaskInteractionEnabled;

        if (sourceChanged)
        {
            OnSourceChanged();
        }
        else if (servicesChanged)
        {
            OnServicesChanged();
        }
        else if (contextInputsChanged)
        {
            _context = null;
            ApplyLatest();
        }
    }

    private void OnSourceChanged()
    {
        if (_refreshing && _ownDocument is not null && _presenter.Applied is not null && Stream is null && Document is null)
        {
            _ownDocument.Load(Markdown ?? "");
            _refreshVersion = _ownDocument.Version;
            ApplyLatest();
            return;
        }
        _refreshVersion = 0;
        _pendingAnchor = null;
        DocumentId++;
        if (Stream is null && Document is null)
        {
            _ownDocument ??= new StreamingDocument(EffectiveServices.Profile);
            _ownDocument.LoadNow(Markdown ?? "");
        }
        else
        {
            _ownDocument = null;
        }
        Subscribe(EffectiveDocument);
        _context = null;
        _presenter.Clear();
        _state.Clear();
        Selection.Clear();
        ApplyLatest();
    }

    private void OnServicesChanged()
    {
        var profile = EffectiveServices.Profile;
        if (_ownDocument is not null && Stream is null && Document is null && !ReferenceEquals(_ownDocument.Profile, profile))
        {
            _ownDocument = new StreamingDocument(profile);
            _ownDocument.LoadNow(Markdown ?? "");
            _refreshVersion = 0;
            Subscribe(_ownDocument);
            _presenter.Clear();
            _state.Clear();
            Selection.Clear();
        }
        _context = null;
        ApplyLatest();
    }

    private void Subscribe(StreamingDocument? document)
    {
        var target = _attached ? document : null;
        if (ReferenceEquals(target, _subscribed)) return;
        if (_subscribed is not null) _subscribed.SnapshotReady -= OnSnapshotReady;
        _subscribed = target;
        if (target is not null) target.SnapshotReady += OnSnapshotReady;
    }

    private Action? _applySnapshotAction;

    private void OnSnapshotReady(DocumentSnapshot snapshot)
    {
        if (Interlocked.Exchange(ref _snapshotPostPending, 1) == 0)
        {
            _applySnapshotAction ??= () =>
            {
                Volatile.Write(ref _snapshotPostPending, 0);
                ApplyLatest();
            };
            StreamUiDispatch.Post(Root, _applySnapshotAction);
        }
    }

    public void ApplyLatest()
    {
        if (EffectiveDocument is not { } document) return;
        _context ??= CreateContext();
        Stream?.SetFrameSource(Root);
        var snapshot = document.Latest;
        if (_refreshVersion != 0)
        {
            if (snapshot.Version < _refreshVersion) return;
            _refreshVersion = 0;
            ApplyEdited(snapshot, _context);
            return;
        }
        _presenter.Apply(snapshot, _context);
    }

    private void ApplyEdited(DocumentSnapshot snapshot, RenderContext context)
    {
        var anchor = CaptureAnchor();
        var edit = SnapshotEdit.Compute(_presenter.Applied, snapshot);
        _state.Remap(edit.MapKey);
        RemapSelection(edit);
        _presenter.ApplyEdit(edit, context);
        if (anchor is not null && RemapAnchor(edit, anchor) is { } moved && Root is not null)
        {
            if (_pendingAnchor is null) Root.LayoutCompleted += OnLayoutCompletedForAnchor;
            _pendingAnchor = moved;
            _anchorAttempts = 0;
        }
    }

    private void RemapSelection(SnapshotEdit edit)
    {
        if (Selection.Anchor is not { } anchor || Selection.Active is not { } active) return;
        var plugins = EffectiveServices.Registry;
        var mappedAnchor = SelectionRemap.Map(edit, anchor, plugins);
        var mappedActive = SelectionRemap.Map(edit, active, plugins);
        if (anchor == active) Selection.Set(mappedAnchor, mappedAnchor);
        else if (mappedAnchor == mappedActive) Selection.Clear();
        else Selection.Set(mappedAnchor, mappedActive);
    }

    private static ReadingAnchor? RemapAnchor(SnapshotEdit edit, ReadingAnchor anchor)
    {
        if (edit.FindMove(anchor.BlockKey) is not { } move) return anchor;
        if (move.Fate != BlockFate.Deleted) return anchor with { BlockKey = move.New!.Key };
        var fallback = move.New ?? (edit.Next.Count > 0 ? edit.Next[^1] : null);
        return fallback is null ? null : anchor with { BlockKey = fallback.Key, Segment = 0, Offset = 0 };
    }

    private void OnLayoutCompletedForAnchor(UIRoot root)
    {
        if (_pendingAnchor is { } anchor)
        {
            if (RestoreAnchor(anchor) == AnchorRestoreStatus.LayoutPending && ++_anchorAttempts < 5) return;
            _pendingAnchor = null;
        }
        root.LayoutCompleted -= OnLayoutCompletedForAnchor;
    }

    private RenderContext CreateContext()
    {
        var services = EffectiveServices;
        if (_ownDocument is null && EffectiveDocument is { } hosted)
        {
            services.CheckProfile(hosted);
        }
        return new RenderContext(EffectiveStyle, services, Selection, 0, Stream?.State, _state, EffectiveImageBaseUri)
        {
            ImageMaxSize = EffectiveImageMaxSize,
            TaskToggle = IsTaskInteractionEnabled ? RequestTaskToggle : null,
            OnLinkClicked = HandleLinkClicked,
            OnLinkHovered = e => { OnLinkHovered?.Invoke(e); LinkHovered?.Invoke(this, e); },
            OnImageClicked = e => { OnImageClicked?.Invoke(e); ImageClicked?.Invoke(this, e); },
            OnComponentClicked = e => { OnComponentClicked?.Invoke(e); ComponentClicked?.Invoke(this, e); },
            SetOverlay = node => _activeOverlay.Value = node,
            OutlineProvider = () => _presenter.Applied is { } snapshot
                ? DocumentNavigation.Outline(snapshot, 0, services.Registry)
                : [],
            OnTocEntryClicked = point => ScrollToPoint(point),
            OnFootnoteBacklink = offset => ScrollToSourceOffset(offset),
            OnDiagramSourceEdit = (code, source) => OnDiagramSourceEdit?.Invoke(code, source) ?? false,
        };
    }

    private void HandleLinkClicked(LinkClickedEventArgs e)
    {
        if (e.Url.StartsWith('#') && _presenter.Applied is { } snapshot
            && DocumentNavigation.ResolveAnchor(snapshot, 0, e.Url, EffectiveServices.Registry) is { } target)
        {
            ScrollToPoint(target);
            e.Handled = true;
            return;
        }
        OnLinkClicked?.Invoke(e);
        LinkClicked?.Invoke(this, e);
    }

    private bool RequestTaskToggle(ListItemBlock item)
    {
        if (item.Task is not { } isChecked || item.TaskMarker.Length == 0 || _presenter.Applied is not { IsComplete: true } snapshot)
        {
            return false;
        }
        if (OnTaskToggleRequested is null && TaskToggleRequested is null) return false;
        var args = new TaskToggleRequestedEventArgs(DocumentId, snapshot.Version, item.TaskMarker, isChecked);
        OnTaskToggleRequested?.Invoke(args);
        TaskToggleRequested?.Invoke(this, args);
        return true;
    }

    public List<OutlineItem> GetOutline() =>
        _presenter.Applied is { } snapshot ? DocumentNavigation.Outline(snapshot, 0, EffectiveServices.Registry) : [];

    public bool ScrollToPoint(TextPoint point)
    {
        var key = new SegmentKey(point.Entry, point.BlockKey, point.Segment);
        foreach (var view in _presenter.Views)
        {
            if (view.TopKey != point.BlockKey) continue;
            var sc = _hostRef.Current?.GetScrollContainer();
            if (sc is null || sc.Element is not { } scEl) return true;
            var vpTop = scEl.GetBoundingClientRect().Top;
            var segment = view.Segments().FirstOrDefault(s => s.Key == key);
            float targetClientY;
            if (segment?.Element is { } segEl)
            {
                var charRect = segment.GetCharacterBounds(point.Offset);
                targetClientY = segEl.GetBoundingClientRect().Top + charRect.Top - 80f;
            }
            else if (view.HostElement is { } vEl)
            {
                targetClientY = vEl.GetBoundingClientRect().Top - 40f;
            }
            else
            {
                return false;
            }
            var delta = targetClientY - vpTop;
            sc.JumpTo(sc.OffsetX, Math.Max(0, sc.OffsetY + delta));
            return true;
        }
        return false;
    }

    public bool ScrollToBlock(int blockKey) => ScrollToPoint(new TextPoint(0, blockKey, 0, 0));

    /// <summary>清空内存图片缓存并重新拉取全部远程图片（外部改图/远端更新后调用）。</summary>
    public void RefreshRemoteImages()
    {
        foreach (var selectable in ((ISelectionHost)this).RealizedSegments())
        {
            if (selectable is TextSegmentView segment) segment.RefreshRemoteImages();
        }
        EffectiveImagePipeline?.Memory.Clear();
    }

    private StreamMark.AwAUI.Images.ImagePipeline? EffectiveImagePipeline => _presenter.Context?.Services.Images;

    public SourceNavigationResult ScrollToSourceOffset(int offset)
    {
        if (_presenter.Applied is not { Count: > 0 } snapshot) return new SourceNavigationResult(SourceNavigationStatus.NoDocument);
        if (DocumentNavigation.ResolveSourceOffset(snapshot, 0, offset, EffectiveServices.Registry) is not { } target)
        {
            return new SourceNavigationResult(SourceNavigationStatus.OutOfRange);
        }
        if (_hostRef.Current is not { BoundingRect.Height: > 0 } || !_presenter.Views.Any(v => v.TopKey == target.Point.BlockKey))
        {
            return new SourceNavigationResult(SourceNavigationStatus.LayoutPending, target);
        }
        ScrollToPoint(target.Point);
        return new SourceNavigationResult(SourceNavigationStatus.Navigated, target);
    }

    public SourceRange? GetSourceRange(TextPoint point) =>
        _presenter.Applied is { } snapshot ? DocumentNavigation.SourceRangeOf(snapshot, point, EffectiveServices.Registry) : null;

    public int? FirstVisibleSourceOffset()
    {
        if (_presenter.Applied is not { } snapshot) return null;
        if (_hostRef.Current?.GetScrollContainer() is not { Element: { } scEl }) return null;
        var top = scEl.GetBoundingClientRect().Top;
        foreach (var view in _presenter.Views)
        {
            if (view.HostElement is not { } vEl) continue;
            var vRect = vEl.GetBoundingClientRect();
            if (vRect.Bottom <= top) continue;
            foreach (var segment in view.Segments())
            {
                if (segment.Element is not { } sEl) continue;
                var sRect = sEl.GetBoundingClientRect();
                if (sRect.Bottom <= top) continue;
                var offset = segment.HitTest(new Point(0, MathF.Max(0, top - sRect.Top)));
                var point = new TextPoint(0, view.TopKey, segment.Key.Segment, offset);
                return DocumentNavigation.SourceRangeOf(snapshot, point, EffectiveServices.Registry) is { } range
                    ? range.Start
                    : null;
            }
            return null;
        }
        return null;
    }

    public event Action? ViewportScrolled;

    private bool _viewportHooked;

    private void HookViewport()
    {
        if (_viewportHooked) return;
        if (_hostRef.Current?.GetScrollContainer() is not { } sc) return;
        _viewportHooked = true;
        sc.Scrolled += _ => ViewportScrolled?.Invoke();
    }

    public SourceRange? GetSelectionSourceRange()
    {
        if (Selection.Range is not { } range || _presenter.Applied is not { } snapshot
            || DocumentNavigation.SourceRangeOf(snapshot, range.Start, EffectiveServices.Registry) is not { } first
            || DocumentNavigation.SourceRangeOf(snapshot, range.End, EffectiveServices.Registry) is not { } last)
        {
            return null;
        }
        return new SourceRange(first.Start, Math.Max(first.End, last.End) - first.Start);
    }

    public ReadingAnchor? CaptureAnchor()
    {
        if (_presenter.Applied is null || _hostRef.Current?.GetScrollContainer() is not { Element: { } scEl }) return null;
        var top = scEl.GetBoundingClientRect().Top;
        foreach (var view in _presenter.Views)
        {
            if (view.HostElement is not { } vEl) continue;
            var vRect = vEl.GetBoundingClientRect();
            if (vRect.Bottom <= top) continue;
            foreach (var segment in view.Segments())
            {
                if (segment.Element is not { } sEl) continue;
                var sRect = sEl.GetBoundingClientRect();
                if (sRect.Bottom <= top) continue;
                var offset = segment.HitTest(new Point(0, MathF.Max(0, top - sRect.Top)));
                var charRect = segment.GetCharacterBounds(offset);
                return new ReadingAnchor(DocumentId, view.TopKey, segment.Key.Segment, offset, top - (sRect.Top + charRect.Top));
            }
            return new ReadingAnchor(DocumentId, view.TopKey, -1, 0, top - vRect.Top);
        }
        return null;
    }

    public AnchorRestoreStatus RestoreAnchor(ReadingAnchor anchor)
    {
        if (anchor.DocumentId != DocumentId) return AnchorRestoreStatus.WrongDocument;
        var views = _presenter.Views;
        if (_presenter.Applied is not { Count: > 0 } || views.Count == 0) return AnchorRestoreStatus.NoDocument;
        if (_hostRef.Current?.GetScrollContainer() is not { Element: { } scEl } sc) return AnchorRestoreStatus.NoViewport;
        if (_hostRef.Current is not { BoundingRect.Height: > 0 }) return AnchorRestoreStatus.LayoutPending;

        var vpTop = scEl.GetBoundingClientRect().Top;
        var exact = views.FirstOrDefault(v => v.TopKey == anchor.BlockKey);
        var view = exact ?? views.FirstOrDefault(v => v.TopKey >= anchor.BlockKey) ?? views[^1];
        if (view.HostElement is not { } vEl) return AnchorRestoreStatus.LayoutPending;

        var key = new SegmentKey(0, anchor.BlockKey, anchor.Segment);
        double targetClientY;
        if (exact is not null && anchor.Segment >= 0 && view.Segments().FirstOrDefault(s => s.Key == key) is { Element: { } sEl } segment)
        {
            targetClientY = sEl.GetBoundingClientRect().Top + segment.GetCharacterBounds(anchor.Offset).Top + anchor.Displacement;
        }
        else
        {
            targetClientY = vEl.GetBoundingClientRect().Top + (exact is null ? 0 : anchor.Displacement);
        }
        sc.JumpTo(sc.OffsetX, Math.Max(0, sc.OffsetY + (targetClientY - vpTop)));
        return exact is null ? AnchorRestoreStatus.Approximate : AnchorRestoreStatus.Restored;
    }

    protected override Node Build()
    {
        _ = _listVersion.Value;
        var overlay = _activeOverlay.Value;
        var menuPos = _contextMenuPos.Value;
        Root?.RequestAfterLayout(HookViewport);

        if (_attached)
        {
            _building = true;
            BlockView.SuppressStateWriteDepth++;
            try
            {
                SyncPropsAndApply(initial: false);
            }
            finally
            {
                BlockView.SuppressStateWriteDepth--;
                _building = false;
            }
        }

        var style = EffectiveStyle;
        var spacing = style.BlockSpacing;
        var views = _presenter.Views;
        var children = new NodeList(views.Count + 2);
        for (var i = 0; i < views.Count; i++)
        {
            children.Add(new BlockViewHost { Key = views[i].ViewId, View = views[i], Generation = views[i].StructureGeneration });
        }
        if (overlay is not null) children.Add(overlay);
        if (menuPos is { } mp && EffectiveServices.ContextMenu)
        {
            children.Add(MarkdownContextMenu.BuildOverlay(
                mp,
                EffectiveServices,
                style,
                _selectionController,
                close: () => _contextMenuPos.Value = null,
                onFind: () => { OnFindRequested?.Invoke(); FindRequested?.Invoke(this, EventArgs.Empty); }));
        }

        var combinedStyle = FormattableString.Invariant($"display:flex;flex-direction:column;gap:{spacing:F1}px;width:100%;min-width:0;outline:none;user-select:none;")
            + (InlineStyle ?? "");

        return new Div
        {
            Ref = _hostRef,
            Class = Class,
            TabIndex = 0,
            Style = combinedStyle,
            OnPointerDown = _selectionController.HandlePointerDown,
            OnPointerMove = _selectionController.HandlePointerMove,
            OnPointerUp = _selectionController.HandlePointerUp,
            OnKeyDown = _selectionController.HandleKeyDown,
            Children = children,
        };
    }

    Element? ISelectionHost.HostElement => _hostRef.Current;
    UIRoot? ISelectionHost.Root => Root;
    IEnumerable<ISelectableSegment> ISelectionHost.RealizedSegments() => _presenter.Views.SelectMany(v => v.Segments());
    IEnumerable<ISelectableSegment> ISelectionHost.RealizedSegmentsNearY(float clientY) => RealizedSegmentsNearY(clientY);

    private IEnumerable<ISelectableSegment> RealizedSegmentsNearY(float clientY)
    {
        var views = _presenter.Views;
        if (views.Count <= 8)
        {
            for (var i = 0; i < views.Count; i++)
            {
                foreach (var seg in views[i].Segments()) yield return seg;
            }
            yield break;
        }

        // Binary-search top-level blocks by monotonic Y bounds (O(log B) instead of O(N))
        var lo = 0;
        var hi = views.Count - 1;
        while (lo < hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            var el = views[mid].HostElement;
            if (el is null)
            {
                // Fallback if layout isn't mounted on mid
                for (var i = 0; i < views.Count; i++)
                {
                    foreach (var seg in views[i].Segments()) yield return seg;
                }
                yield break;
            }
            var rect = el.GetBoundingClientRect();
            if (clientY <= rect.Bottom) hi = mid;
            else lo = mid + 1;
        }

        var start = Math.Max(0, lo - 1);
        var end = Math.Min(views.Count - 1, lo + 1);
        var yielded = false;
        for (var i = start; i <= end; i++)
        {
            foreach (var seg in views[i].Segments())
            {
                yielded = true;
                yield return seg;
            }
        }
        if (!yielded)
        {
            for (var i = 0; i < views.Count; i++)
            {
                foreach (var seg in views[i].Segments()) yield return seg;
            }
        }
    }
    int ISelectionHost.EntryCount => 1;
    PluginRegistry? ISelectionHost.Plugins => EffectiveServices.Registry;
    DocumentSnapshot? ISelectionHost.GetSnapshot(int entry) => entry == 0 ? _presenter.Applied : null;
    string ISelectionHost.GetSource(int entry, int start, int length) => EffectiveDocument?.GetText(start, length) ?? "";
    void ISelectionHost.ScrollToPoint(TextPoint point) => ScrollToPoint(point);
    void ISelectionHost.OnContextMenuRequested(Point clientPoint)
    {
        if (EffectiveServices.ContextMenu) _contextMenuPos.Value = clientPoint;
    }
}
