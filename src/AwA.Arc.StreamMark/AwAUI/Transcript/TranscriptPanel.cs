using System.Collections.Specialized;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Rendering;
using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;
using StreamMark.Core.Streaming;

namespace StreamMark.AwAUI.Transcript;

/// <summary>
/// 虚拟化会话面板：把所有消息摊平成行（每个 Markdown 顶层块一行，超长代码块按 <see cref="LinesPerChunk"/> 行拆段，每个宿主内容一行），
/// 只实例化视口 ±<see cref="Overscan"/>px 范围内的行，自动记录实测高度、维护贴底跟随与跨消息选区/搜索/目录导航。
/// </summary>
public sealed class TranscriptPanel : ISelectionHost
{
    private const double Overscan = 600;
    internal const int LinesPerChunk = 80;

    private sealed class EntryState(TranscriptEntry entry)
    {
        public TranscriptEntry Entry { get; } = entry;
        public DocumentSnapshot? Applied;
        public RenderContext? Context;
        public readonly List<Row> Rows = [];
        public readonly BlockStateStore State = new();
    }

    private sealed class Row(EntryState owner)
    {
        private static long s_nextRowId;
        public long RowId { get; } = Interlocked.Increment(ref s_nextRowId);
        public EntryState Owner { get; } = owner;
        public MarkdownBlock? Block;
        public BlockView? BlockView;
        public ContentEntry? ContentEntry;
        public int Chunk;
        public int ChunkCount = 1;
        public double Height;
        public bool Measured;
        public double Top;
        public Element? HostElement;
    }

    private readonly List<EntryState> _entries = [];
    private readonly List<Row> _rows = [];
    private readonly SelectionController _selection;
    private SearchModel? _search;
    private INotifyCollectionChanged? _subscribedCollection;
    private IReadOnlyList<TranscriptEntry> _source = [];
    private bool _rowsDirty = true;
    private bool _topsDirty = true;
    private bool _pinned = true;
    private double _viewportY;
    private double _viewportHeight = 640;
    private double _totalHeight;
    private int _snapshotPostPending;
    private TextSegmentView? _tail;

    private ScrollController? _scroll;
    private Element? _hostElement;
    private UIRoot? _root;
    private MarkdownServices _services = MarkdownServices.Default;
    private MarkdownStyle _style = MarkdownStyle.DefaultLight;
    private string? _imageBaseUri;
    private Size? _imageMaxSize;

    internal event Action? Changed;
    internal Action<Node?>? SetOverlay;
    internal Action<Point>? ContextMenuRequested;
    public event EventHandler<LinkClickedEventArgs>? LinkClicked;

    public TranscriptPanel()
    {
        _selection = new SelectionController(this);
    }

    public SelectionModel Selection { get; } = new();
    public SelectionController SelectionController => _selection;
    public SearchModel Search => _search ??= new SearchModel(this);
    public bool IsPinnedToBottom => _pinned;
    public double MaxContentWidth { get; set; } = double.PositiveInfinity;
    public double EntrySpacing { get; set; } = 16;

    internal void Attach(UIRoot? root, Element? host, ScrollController? scroll)
    {
        _root = root;
        _hostElement = host;
        if (!ReferenceEquals(_scroll, scroll))
        {
            if (_scroll is not null) _scroll.Scrolled -= OnScrolled;
            _scroll = scroll;
            if (scroll is not null) scroll.Scrolled += OnScrolled;
        }
        if (root is not null) root.LayoutCompleted += OnLayoutCompleted;
    }

    internal void Detach()
    {
        if (_scroll is not null) _scroll.Scrolled -= OnScrolled;
        if (_root is not null) _root.LayoutCompleted -= OnLayoutCompleted;
        _scroll = null;
        _hostElement = null;
        _root = null;
    }

    internal void Configure(MarkdownServices services, MarkdownStyle style, string? imageBaseUri, Size? imageMaxSize)
    {
        var changed = !ReferenceEquals(_services, services) || !ReferenceEquals(_style, style)
            || _imageBaseUri != imageBaseUri || _imageMaxSize != imageMaxSize;
        _services = services;
        _style = style;
        _imageBaseUri = imageBaseUri;
        _imageMaxSize = imageMaxSize;
        if (changed)
        {
            foreach (var entry in _entries) entry.Context = null;
            _rowsDirty = true;
            Changed?.Invoke();
        }
    }

    public void SetEntries(IReadOnlyList<TranscriptEntry> entries)
    {
        if (ReferenceEquals(_source, entries)) return;
        if (_subscribedCollection is not null) _subscribedCollection.CollectionChanged -= OnCollectionChanged;
        UnsubscribeAll();
        _source = entries;
        _subscribedCollection = entries as INotifyCollectionChanged;
        if (_subscribedCollection is not null) _subscribedCollection.CollectionChanged += OnCollectionChanged;
        RebuildEntries();
    }

    private void RebuildEntries()
    {
        UnsubscribeAll();
        _entries.Clear();
        for (var i = 0; i < _source.Count; i++)
        {
            var state = new EntryState(_source[i]);
            SubscribeEntry(state);
            _entries.Add(state);
        }
        _rowsDirty = true;
        _topsDirty = true;
        Changed?.Invoke();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add when e.NewItems is not null:
            {
                var idx = e.NewStartingIndex < 0 ? _entries.Count : e.NewStartingIndex;
                for (var i = 0; i < e.NewItems.Count; i++)
                {
                    if (e.NewItems[i] is TranscriptEntry entry)
                    {
                        var state = new EntryState(entry);
                        SubscribeEntry(state);
                        _entries.Insert(idx + i, state);
                    }
                }
                break;
            }
            case NotifyCollectionChangedAction.Remove when e.OldItems is not null && e.OldStartingIndex >= 0:
            {
                for (var i = 0; i < e.OldItems.Count && e.OldStartingIndex < _entries.Count; i++)
                {
                    UnsubscribeEntry(_entries[e.OldStartingIndex]);
                    _entries.RemoveAt(e.OldStartingIndex);
                }
                break;
            }
            default:
                RebuildEntries();
                return;
        }
        _rowsDirty = true;
        _topsDirty = true;
        Changed?.Invoke();
    }

    private void SubscribeEntry(EntryState state)
    {
        if (state.Entry is MarkdownEntry md) md.Document.SnapshotReady += OnSnapshotReady;
    }

    private void UnsubscribeEntry(EntryState state)
    {
        if (state.Entry is MarkdownEntry md) md.Document.SnapshotReady -= OnSnapshotReady;
        state.State.Clear();
    }

    private void UnsubscribeAll()
    {
        foreach (var e in _entries) UnsubscribeEntry(e);
    }

    private void OnSnapshotReady(DocumentSnapshot _)
    {
        if (Interlocked.Exchange(ref _snapshotPostPending, 1) == 0)
        {
            StreamUiDispatch.Post(_root, () =>
            {
                Volatile.Write(ref _snapshotPostPending, 0);
                _rowsDirty = true;
                Changed?.Invoke();
            });
        }
    }

    private int _lastBuiltFirst = int.MinValue;
    private int _lastBuiltLast = int.MinValue;
    private bool _lastBuiltPinned = true;

    private void OnScrolled(ScrollEvent e)
    {
        _viewportY = e.Offset.Y;
        if (_scroll is not null && _scroll.ViewportSize.Height > 0)
        {
            _viewportHeight = _scroll.ViewportSize.Height;
            var maxScroll = Math.Max(0, _scroll.ContentSize.Height - _scroll.ViewportSize.Height);
            _pinned = maxScroll <= 4 || e.Offset.Y >= maxScroll - 24;
        }
        // Only trigger a full TranscriptView rebuild when the virtualized row window, pin state, or dirty state changes.
        if (_rowsDirty || _topsDirty || _pinned != _lastBuiltPinned)
        {
            Changed?.Invoke();
            return;
        }
        var minY = Math.Max(0, _viewportY - Overscan);
        var maxY = _viewportY + _viewportHeight + Overscan;
        ComputeVisibleRange(minY, maxY, out var first, out var last);
        if (first != _lastBuiltFirst || last != _lastBuiltLast)
        {
            Changed?.Invoke();
        }
    }

    private void ComputeVisibleRange(double minY, double maxY, out int first, out int last)
    {
        first = -1;
        last = -1;
        var count = _rows.Count;
        if (count == 0) return;

        // Binary search for the first row whose bottom >= minY
        int lo = 0, hi = count - 1, start = count;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            var row = _rows[mid];
            if (row.Top + row.Height >= minY)
            {
                start = mid;
                hi = mid - 1;
            }
            else
            {
                lo = mid + 1;
            }
        }
        for (var i = start; i < count; i++)
        {
            if (_rows[i].Top > maxY) break;
            if (first < 0) first = i;
            last = i;
        }
    }

    private void OnLayoutCompleted(UIRoot root)
    {
        var anyHeightChanged = false;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row.HostElement is { BoundingRect.Height: > 0 } el)
            {
                var h = (double)el.BoundingRect.Height;
                if (!row.Measured || Math.Abs(row.Height - h) > 0.5)
                {
                    row.Height = h;
                    row.Measured = true;
                    anyHeightChanged = true;
                }
            }
        }
        if (anyHeightChanged)
        {
            _topsDirty = true;
            EnsureTops();
        }
        if (_pinned && _scroll is not null)
        {
            var maxY = Math.Max(0, _scroll.ContentSize.Height - _scroll.ViewportSize.Height);
            if (maxY > _scroll.OffsetY + 1)
            {
                _scroll.JumpTo(_scroll.OffsetX, maxY);
            }
        }
    }

    public void ScrollToEnd()
    {
        _pinned = true;
        EnsureRows();
        EnsureTops();
        if (_scroll is not null)
        {
            var maxY = Math.Max(0, _totalHeight - _viewportHeight);
            _scroll.JumpTo(_scroll.OffsetX, maxY);
        }
        Changed?.Invoke();
    }

    public void ScrollToPoint(TextPoint point)
    {
        if (point.Entry < 0 || point.Entry >= _entries.Count) return;
        var state = _entries[point.Entry];
        if (state.Entry is MarkdownEntry { IsParsed: false } deferred) deferred.EnsureParsed();
        _rowsDirty = true;
        EnsureRows();
        EnsureTops();
        var row = state.Rows.FirstOrDefault(r => r.Block?.Key == point.BlockKey);
        if (row is null) return;
        _pinned = false;
        var y = Math.Max(0, row.Top - _viewportHeight * 0.3);
        _viewportY = y;
        _scroll?.JumpTo(_scroll.OffsetX, y);
        Changed?.Invoke();
    }

    public void ScrollToBlock(int entry, int blockKey) => ScrollToPoint(new TextPoint(entry, blockKey, 0, 0));

    public List<OutlineItem> GetOutline()
    {
        var items = new List<OutlineItem>();
        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Entry is MarkdownEntry { IsParsed: true } md)
            {
                items.AddRange(DocumentNavigation.Outline(md.Document.Latest, i, _services.Registry));
            }
        }
        return items;
    }

    internal bool MightContainForSearch(int entryIndex, string query, StringComparison comparison)
    {
        if (entryIndex < 0 || entryIndex >= _entries.Count) return false;
        var entry = _entries[entryIndex].Entry;
        if (entry is not MarkdownEntry md) return false;
        if (!md.IsParsed && md.DeferredText is { } raw)
        {
            return SearchModel.RawMarkdownMightContain(raw.AsSpan(), query.AsSpan(), comparison);
        }
        return true;
    }

    private RenderContext GetOrCreateContext(EntryState state, int entryIndex)
    {
        if (state.Context is not null && state.Context.Entry == entryIndex) return state.Context;
        var streaming = state.Entry is MarkdownEntry md ? md.State : null;
        if (state.Entry is MarkdownEntry m && m.Stream is { } stream) stream.SetFrameSource(_root);
        state.Context = new RenderContext(_style, _services, Selection, entryIndex, streaming, state.State, _imageBaseUri)
        {
            ImageMaxSize = _imageMaxSize,
            OnLinkClicked = e => HandleLinkClicked(entryIndex, e),
            OnCodeExpandedChanged = _ => { _rowsDirty = true; Changed?.Invoke(); },
            SetOverlay = node => SetOverlay?.Invoke(node),
        };
        return state.Context;
    }

    private void HandleLinkClicked(int entryIndex, LinkClickedEventArgs e)
    {
        if (e.Url.StartsWith('#') && entryIndex >= 0 && entryIndex < _entries.Count
            && _entries[entryIndex].Applied is { } snapshot
            && DocumentNavigation.ResolveAnchor(snapshot, entryIndex, e.Url, _services.Registry) is { } target)
        {
            ScrollToPoint(target);
            e.Handled = true;
            return;
        }
        LinkClicked?.Invoke(this, e);
    }

    private void EnsureRows()
    {
        if (!_rowsDirty) return;
        _rowsDirty = false;
        _rows.Clear();

        for (var i = 0; i < _entries.Count; i++)
        {
            var state = _entries[i];
            if (state.Entry is ContentEntry content)
            {
                if (state.Rows.Count == 0) state.Rows.Add(new Row(state) { ContentEntry = content, Height = 56 });
                _rows.Add(state.Rows[0]);
                continue;
            }
            if (state.Entry is not MarkdownEntry md) continue;
            if (!md.IsParsed)
            {
                var est = EstimateDeferredHeight(md.DeferredText ?? "");
                if (state.Rows.Count == 0) state.Rows.Add(new Row(state) { Height = est });
                else state.Rows[0].Height = est;
                _rows.Add(state.Rows[0]);
                continue;
            }

            var ctx = GetOrCreateContext(state, i);
            var snapshot = md.Document.Latest;
            state.Applied = snapshot;

            // 重建或复用本条目的行列表
            var nextRows = new List<Row>(snapshot.Count);
            var oldByKey = new Dictionary<(int Key, int Chunk), Row>();
            foreach (var r in state.Rows)
            {
                if (r.Block is not null) oldByKey[(r.Block.Key, r.Chunk)] = r;
            }

            for (var b = 0; b < snapshot.Count; b++)
            {
                var block = snapshot[b];
                var chunks = 1;
                if (block is CodeBlock code && _services.FindDiagramRenderer(code.Language) is null
                    && _services.Registry.FindFenceView(code) is null
                    && !CodeBlockView.ShouldCollapse(code, ctx, code.Key, out var lineCount)
                    && lineCount > LinesPerChunk)
                {
                    chunks = (lineCount + LinesPerChunk - 1) / LinesPerChunk;
                }

                for (var c = 0; c < chunks; c++)
                {
                    if (!oldByKey.TryGetValue((block.Key, c), out var row))
                    {
                        row = new Row(state) { Block = block, Chunk = c, ChunkCount = chunks, Height = EstimateBlockHeight(block, chunks) };
                    }
                    else
                    {
                        row.Block = block;
                        row.Chunk = c;
                        row.ChunkCount = chunks;
                        if (row.BlockView is not null)
                        {
                            if (!BlockViewFactory.CanReuse(row.BlockView, block, ctx))
                            {
                                row.BlockView = BlockViewFactory.Create(block, ctx);
                            }
                            if (row.BlockView is CodeBlockView cbv && chunks > 1)
                            {
                                cbv.SetChunk(c, chunks, LinesPerChunk);
                            }
                            var seg = 0;
                            row.BlockView.Update(ctx, block, block.Key, ref seg);
                        }
                    }
                    nextRows.Add(row);
                    _rows.Add(row);
                }
            }
            state.Rows.Clear();
            state.Rows.AddRange(nextRows);
        }
        _topsDirty = true;
    }

    private void EnsureTops()
    {
        if (!_topsDirty) return;
        _topsDirty = false;
        double y = 0;
        EntryState? prevOwner = null;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (i > 0) y += ReferenceEquals(row.Owner, prevOwner) ? _style.BlockSpacing : EntrySpacing;
            row.Top = y;
            y += row.Height;
            prevOwner = row.Owner;
        }
        _totalHeight = y;
    }

    private static double EstimateDeferredHeight(string text)
    {
        var lines = 1;
        for (var i = 0; i < text.Length; i++) if (text[i] == '\n') lines++;
        return Math.Clamp(Math.Max(lines * 22.0, text.Length / 65.0 * 22.0), 32, 4000);
    }

    private double EstimateBlockHeight(MarkdownBlock block, int chunks) => block switch
    {
        CodeBlock code => chunks > 1 ? LinesPerChunk * _style.CodeLineHeight : Math.Max(64, Math.Min(code.GetLineCount(), 40) * _style.CodeLineHeight + 48),
        TableBlock table => Math.Max(80, table.Rows.Length * 36 + 32),
        HeadingBlock => _style.FontSize * 2.2,
        ThematicBreakBlock => 17,
        _ => Math.Max(_style.LineHeight * 1.5, block.Range.Length / 70.0 * _style.LineHeight),
    };

    /// <summary>构建当前视口 ±Overscan 范围内的虚拟化行节点树。</summary>
    internal Node BuildViewportContent()
    {
        EnsureRows();
        EnsureTops();

        var minY = Math.Max(0, _viewportY - Overscan);
        var maxY = _viewportY + _viewportHeight + Overscan;

        // 视口内若遇到未解析的按需条目，同步解析并重新计算行表
        var parsedAny = false;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row.Top + row.Height < minY) continue;
            if (row.Top > maxY) break;
            if (row.Owner.Entry is MarkdownEntry { IsParsed: false } deferred)
            {
                deferred.EnsureParsed();
                parsedAny = true;
            }
        }
        if (parsedAny)
        {
            _rowsDirty = true;
            EnsureRows();
            EnsureTops();
        }

        // 查找可见区间 [first, last]
        ComputeVisibleRange(minY, maxY, out var first, out var last);
        _lastBuiltFirst = first;
        _lastBuiltLast = last;
        _lastBuiltPinned = _pinned;

        // 更新尾部光标标记
        UpdateTailSegment();

        var maxW = double.IsFinite(MaxContentWidth) ? FormattableString.Invariant($"max-width:{MaxContentWidth:F0}px;margin-left:auto;margin-right:auto;") : "";
        var nodes = new NodeList(first < 0 ? 1 : (last - first + 3));

        var topSpacer = first > 0 ? _rows[first].Top : 0;
        if (topSpacer > 0)
        {
            nodes.Add(new Div { Key = "spacer-top", Style = FormattableString.Invariant($"height:{topSpacer:F1}px;width:100%;flex-shrink:0;") });
        }

        if (first >= 0)
        {
            for (var i = first; i <= last; i++)
            {
                var row = _rows[i];
                var gapTop = i > first
                    ? (ReferenceEquals(row.Owner, _rows[i - 1].Owner) ? _style.BlockSpacing : EntrySpacing)
                    : 0;
                Node contentNode;
                if (row.ContentEntry is { } ce)
                {
                    contentNode = ce.ContentFactory();
                }
                else if (row.Block is { } block)
                {
                    var entryIdx = _entries.IndexOf(row.Owner);
                    var ctx = GetOrCreateContext(row.Owner, entryIdx);
                    if (row.BlockView is null)
                    {
                        row.BlockView = BlockViewFactory.Create(block, ctx);
                        if (row.BlockView is CodeBlockView cbv && row.ChunkCount > 1) cbv.SetChunk(row.Chunk, row.ChunkCount, LinesPerChunk);
                        var seg = 0;
                        row.BlockView.Update(ctx, block, block.Key, ref seg);
                    }
                    contentNode = new BlockViewHost { Key = row.BlockView.ViewId, View = row.BlockView, Generation = row.BlockView.StructureGeneration };
                }
                else
                {
                    continue;
                }

                var rowRef = new Ref<Element>();
                var capturedRow = row;
                nodes.Add(new Div
                {
                    Key = row.RowId,
                    Ref = rowRef,
                    Style = FormattableString.Invariant($"display:block;width:100%;margin-top:{gapTop:F1}px;{maxW}"),
                    Children = [contentNode],
                });
                // 延迟回填 HostElement 以在 LayoutCompleted 采样实测高度
                _root?.RequestAfterLayout(() => capturedRow.HostElement = rowRef.Current);
            }
        }

        var bottomSpacer = last >= 0 && last < _rows.Count - 1
            ? Math.Max(0, _totalHeight - (_rows[last].Top + _rows[last].Height))
            : 0;
        if (bottomSpacer > 0)
        {
            nodes.Add(new Div { Key = "spacer-bottom", Style = FormattableString.Invariant($"height:{bottomSpacer:F1}px;width:100%;flex-shrink:0;") });
        }

        return new Div
        {
            Style = "display:flex;flex-direction:column;width:100%;min-height:100%;",
            Children = nodes,
        };
    }

    private void UpdateTailSegment()
    {
        TextSegmentView? nextTail = null;
        if (_rows.Count > 0 && _rows[^1] is { Owner.Entry: MarkdownEntry { State: not null }, BlockView: { } bv })
        {
            nextTail = bv.LastSegment();
        }
        if (ReferenceEquals(nextTail, _tail)) return;
        if (_tail is not null) _tail.IsDocumentTail = false;
        _tail = nextTail;
        if (_tail is not null) _tail.IsDocumentTail = true;
    }

    Element? ISelectionHost.HostElement => _hostElement;
    UIRoot? ISelectionHost.Root => _root;
    int ISelectionHost.EntryCount => _entries.Count;
    PluginRegistry? ISelectionHost.Plugins => _services.Registry;

    IEnumerable<ISelectableSegment> ISelectionHost.RealizedSegments()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].BlockView is { } bv)
            {
                foreach (var seg in bv.Segments()) yield return seg;
            }
        }
    }

    DocumentSnapshot? ISelectionHost.GetSnapshot(int entry)
    {
        if (entry < 0 || entry >= _entries.Count) return null;
        if (_entries[entry].Entry is not MarkdownEntry md) return null;
        if (!md.IsParsed) md.EnsureParsed();
        return md.Document.Latest;
    }

    string ISelectionHost.GetSource(int entry, int start, int length)
    {
        if (entry < 0 || entry >= _entries.Count || _entries[entry].Entry is not MarkdownEntry md) return "";
        if (!md.IsParsed) md.EnsureParsed();
        return md.Document.GetText(start, length);
    }

    bool ISelectionHost.IsHostContent(Element? target)
    {
        if (target is null) return false;
        for (var i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            if (r.ContentEntry is not null && r.HostElement is not null && r.HostElement.IsInclusiveAncestorOf(target))
            {
                return true;
            }
        }
        return false;
    }

    void ISelectionHost.OnContextMenuRequested(Point clientPoint) => ContextMenuRequested?.Invoke(clientPoint);
}
