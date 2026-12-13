using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;



namespace CodeWF.Avalonia.Markdown.Controls;

public class WindowedStackPanel : Panel
{
    private sealed class ItemEntry
    {
        public ItemEntry(Control control, bool pinned, bool pinnedByKind)
        {
            Control = control;
            Pinned = pinned;
            PinnedByKind = pinnedByKind;
        }

        public Control Control { get; }

                public bool Pinned { get; set; }

                public bool PinnedByKind { get; }

        public bool ShouldAlwaysRealize => Pinned || PinnedByKind;

        public bool Realized { get; set; } = true;

        public bool Measured { get; set; }

                public double MeasuredWidth { get; set; } = double.NaN;

                public int MeasuredStyle { get; set; }

                public bool Prefilled { get; set; }

                public bool InWindow { get; set; } = true;

        public double Size { get; set; }
    }

    private readonly List<ItemEntry> _entries = [];

        private sealed class DecoratorEntry
    {
        public DecoratorEntry(int band, Control control, bool above)
        {
            Band = band;
            Control = control;
            Above = above;
        }

                public int Band { get; }

        public Control Control { get; }

                public bool Above { get; }

                public double Height { get; set; }
    }

    private readonly List<DecoratorEntry> _decorators = [];
    private double[] _decoratorHeights = [];
    private ScrollViewer? _subscribedScrollHost;
    private double _lastWidth = double.NaN;
    private double[] _sizeBuffer = [];
    private bool[] _pinnedBuffer = [];
    private bool[] _realizedBuffer = [];
    private bool[] _inWindowBuffer = [];
    private bool[] _candidateBuffer = [];
    private double[] _itemTops = [];
    private List<int> _pinnedIndices = [];
    private bool _layoutIndexDirty = true;
    private double _anchorOffsetY = double.NaN;
    private double _anchorTop;
    private int _anchorIndex;
    private double _lastOffsetY = double.NaN;
    private bool _scrollDown = true;

    public static readonly StyledProperty<bool> EnableVirtualizationProperty =
        AvaloniaProperty.Register<WindowedStackPanel, bool>(nameof(EnableVirtualization), true);

        public static readonly StyledProperty<int> VirtualizationThresholdProperty =
        AvaloniaProperty.Register<WindowedStackPanel, int>(nameof(VirtualizationThreshold), 40);

        public static readonly StyledProperty<double> OverscanViewportsProperty =
        AvaloniaProperty.Register<WindowedStackPanel, double>(nameof(OverscanViewports), 2d);

        public static readonly StyledProperty<ScrollViewer?> ScrollHostProperty =
        AvaloniaProperty.Register<WindowedStackPanel, ScrollViewer?>(nameof(ScrollHost));

        public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<WindowedStackPanel, double>(nameof(Spacing));

        public static readonly StyledProperty<double> EstimatedItemHeightProperty =
        AvaloniaProperty.Register<WindowedStackPanel, double>(nameof(EstimatedItemHeight), 24d);

        public static readonly StyledProperty<double> KeepAliveBudgetProperty =
        AvaloniaProperty.Register<WindowedStackPanel, double>(nameof(KeepAliveBudget), 0d);

        public static readonly StyledProperty<double> KeepAliveMinItemHeightProperty =
        AvaloniaProperty.Register<WindowedStackPanel, double>(nameof(KeepAliveMinItemHeight), 0d);

        public static readonly StyledProperty<int> KeepAliveUnknownCountProperty =
        AvaloniaProperty.Register<WindowedStackPanel, int>(nameof(KeepAliveUnknownCount), 0);

        public Func<int, bool>? KeepAliveCandidateResolver { get; set; }

        public Func<int, double, double>? EstimateHeightResolver { get; set; }

    private double _estimateWidth = double.NaN;

        public int HeightStyleStamp { get; set; }

    public bool EnableVirtualization
    {
        get => GetValue(EnableVirtualizationProperty);
        set => SetValue(EnableVirtualizationProperty, value);
    }

    public int VirtualizationThreshold
    {
        get => GetValue(VirtualizationThresholdProperty);
        set => SetValue(VirtualizationThresholdProperty, value);
    }

    public double OverscanViewports
    {
        get => GetValue(OverscanViewportsProperty);
        set => SetValue(OverscanViewportsProperty, value);
    }

    public ScrollViewer? ScrollHost
    {
        get => GetValue(ScrollHostProperty);
        set => SetValue(ScrollHostProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public double EstimatedItemHeight
    {
        get => GetValue(EstimatedItemHeightProperty);
        set => SetValue(EstimatedItemHeightProperty, value);
    }

    public double KeepAliveBudget
    {
        get => GetValue(KeepAliveBudgetProperty);
        set => SetValue(KeepAliveBudgetProperty, value);
    }

    public double KeepAliveMinItemHeight
    {
        get => GetValue(KeepAliveMinItemHeightProperty);
        set => SetValue(KeepAliveMinItemHeightProperty, value);
    }

    public int KeepAliveUnknownCount
    {
        get => GetValue(KeepAliveUnknownCountProperty);
        set => SetValue(KeepAliveUnknownCountProperty, value);
    }

        public int ItemCount => _entries.Count;

        public event Action? RealizedSetChanged;

    private bool _realizationToggled;

        public bool IsVirtualizing => EnableVirtualization && _entries.Count >= Math.Max(1, VirtualizationThreshold);

        public int RealizedItemCount => Children.Count;

        public int AnchorCompensationCount { get; private set; }

    internal int LayoutIndexBuildCount { get; private set; }

    internal bool IsItemPinned(int index) =>
        index >= 0 && index < _entries.Count && _entries[index].Pinned;

        public int PinnedItemCount => _pinnedIndices.Count;

    static WindowedStackPanel()
    {
        AffectsMeasure<WindowedStackPanel>(
            EnableVirtualizationProperty,
            VirtualizationThresholdProperty,
            OverscanViewportsProperty,
            EstimatedItemHeightProperty,
            KeepAliveBudgetProperty,
            KeepAliveMinItemHeightProperty,
            KeepAliveUnknownCountProperty,
            SpacingProperty);
        AffectsArrange<WindowedStackPanel>(SpacingProperty);
    }

    public void AddItem(Control control, bool pinned = false, bool pinnedByKind = false) =>
        InsertItem(_entries.Count, control, pinned, pinnedByKind);

    public void InsertItem(int index, Control control, bool pinned = false, bool pinnedByKind = false)
    {
        var entry = new ItemEntry(control, pinned, pinnedByKind);
        index = Math.Clamp(index, 0, _entries.Count);
        _entries.Insert(index, entry);
        for (var i = 0; i < _pinnedIndices.Count; i++)
        {
            if (_pinnedIndices[i] >= index)
            {
                _pinnedIndices[i]++;
            }
        }
        if (entry.Pinned)
        {
            _pinnedIndices.Add(index);
        }
        Children.Insert(RealizedIndexBefore(index), control);
        entry.Realized = true;
        _layoutIndexDirty = true;
        InvalidateMeasure();
    }

        public bool InsertItemBefore(Control anchor, Control control, bool pinned = false, bool pinnedByKind = false)
    {
        var index = _entries.FindIndex(entry => ReferenceEquals(entry.Control, anchor));
        if (index < 0)
        {
            return false;
        }

        InsertItem(index, control, pinned, pinnedByKind);
        return true;
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return;
        }

        var entry = _entries[index];
        for (var i = _pinnedIndices.Count - 1; i >= 0; i--)
        {
            if (_pinnedIndices[i] == index)
            {
                _pinnedIndices.RemoveAt(i);
            }
            else if (_pinnedIndices[i] > index)
            {
                _pinnedIndices[i]--;
            }
        }
        if (entry.Realized)
        {
            Children.Remove(entry.Control);
            entry.Realized = false;
        }

        _entries.RemoveAt(index);
        _layoutIndexDirty = true;
        InvalidateMeasure();
    }

    public void ClearItems()
    {
        _anchorOffsetY = double.NaN;
        _anchorIndex = 0;
        _entries.Clear();
        _pinnedIndices.Clear();
        _heightHints.Clear();
        Children.Clear();
        _decorators.Clear();
        _layoutIndexDirty = true;
        InvalidateMeasure();
    }

        public Control? GetRealizedItem(int index) =>
        index >= 0 && index < _entries.Count && _entries[index].Realized ? _entries[index].Control : null;

        public bool RealizeItem(int index)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return false;
        }

        var entry = _entries[index];
        if (entry.Realized)
        {
            return true;
        }

        entry.Realized = true;
        _realizationToggled = true;
        Children.Insert(RealizedIndexBefore(index), entry.Control);
        InvalidateMeasure();
        return true;
    }

        public void PinItem(int index, bool pinned = true)
    {
        if (index < 0 || index >= _entries.Count || _entries[index].Pinned == pinned)
        {
            return;
        }

        _entries[index].Pinned = pinned;
        if (pinned)
        {
            _pinnedIndices.Add(index);
        }
        else
        {
            _pinnedIndices.Remove(index);
        }
        InvalidateMeasure();
    }

        public void ReleaseItem(int index) => PinItem(index, false);

        public void DetachAllPinned()
    {
        if (_pinnedIndices.Count == 0)
        {
            return;
        }

        foreach (var index in _pinnedIndices)
        {
            _entries[index].Pinned = false;
        }
        _pinnedIndices.Clear();
        InvalidateMeasure();
    }

    internal void ReleasePinnedItemsExcept(int first, int second)
    {
        var changed = false;
        for (var i = _pinnedIndices.Count - 1; i >= 0; i--)
        {
            var index = _pinnedIndices[i];
            if (index == first || index == second)
            {
                continue;
            }

            _entries[index].Pinned = false;
            _pinnedIndices.RemoveAt(i);
            changed = true;
        }
        if (changed)
        {
            InvalidateMeasure();
        }
    }

        public bool TryGetItemTop(int index, out double top)
    {
        if (index < 0 || index >= _entries.Count)
        {
            top = 0;
            return false;
        }

        EnsureLayoutIndex();
        top = _itemTops[index];
        return true;
    }

    internal int FindItemAtOffset(double offset)
    {
        EnsureLayoutIndex();
        if (_entries.Count == 0)
        {
            return -1;
        }

        var low = 0;
        var high = _entries.Count - 1;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_itemTops[mid] + BandSize(mid) >= offset)
            {
                high = mid;
            }
            else
            {
                low = mid + 1;
            }
        }
        return low;
    }

    internal int FindItemStartIndexAtOffset(double offset)
    {
        EnsureLayoutIndex();
        if (_entries.Count == 0)
        {
            return -1;
        }

        var low = 0;
        var high = _entries.Count - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (_itemTops[mid] <= offset)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }
        return low;
    }

    internal int FindMeasuredItemAtOffset(double offset)
    {
        for (var index = FindItemAtOffset(offset); index >= 0 && index < _entries.Count; index++)
        {
            if (_entries[index].Measured)
            {
                return index;
            }
        }
        return -1;
    }

    private void EnsureLayoutIndex()
    {
        if (!_layoutIndexDirty)
        {
            return;
        }

        if (_itemTops.Length != _entries.Count)
        {
            _itemTops = new double[_entries.Count];
        }

        var top = 0d;
        for (var i = 0; i < _entries.Count; i++)
        {
            _itemTops[i] = top;
            top += BandSize(i) + Spacing;
        }
        _layoutIndexDirty = false;
        LayoutIndexBuildCount++;
    }

        public double GetItemHeight(int index) =>
        index >= 0 && index < _entries.Count ? BandSize(index) : 0d;

        public bool IsItemMeasured(int index) =>
        index >= 0 && index < _entries.Count && _entries[index].Measured;

        private double MeasuredAverageHeight
    {
        get
        {
            var measured = 0;
            var total = 0d;
            foreach (var entry in _entries)
            {
                if (!entry.Measured)
                {
                    continue;
                }
                measured++;
                total += entry.Size;
            }
            return measured > 0 && total > 0 ? total / measured : EstimatedItemHeight;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        PrepareAnchor();
        CollectDecorators();
        
        RefreshEstimateFallback();
        var virtualizing = IsVirtualizing;
        
        var width = double.IsFinite(availableSize.Width) || !virtualizing ? availableSize.Width : _lastWidth;
        if (virtualizing && !double.IsFinite(width))
        {
            width = 0;
        }

        if (width > 1)
        {
            _estimateWidth = width;
        }

        ApplyHeightHints(width);

        
        
        
        List<int>? missed = null;
        double y = 0;
        var maxWidth = 0d;
        while (true)
        {
            var (windowTop, windowBottom) = ResolveVisibleWindow(virtualizing, availableSize);
            var isVisibleWindow = !double.IsNegativeInfinity(windowTop) && !double.IsPositiveInfinity(windowBottom);

            
            
            
            var sizes = FillSizeBuffer();
            var pinned = FillPinnedBuffer();
            var realized = FillRealizedBuffer();
            var inWindow = FillInWindowBuffer();
            var windowRealization = WindowedRealization.Resolve(sizes, pinned, Spacing, windowTop, windowBottom);
            if (missed is not null)
            {
                foreach (var index in missed)
                {
                    windowRealization[index] = true;
                }
            }

            var keepAlive = WindowedRealization.ResolveInPlace(
                sizes,
                pinned,
                realized,
                windowRealization,
                isVisibleWindow,
                KeepAliveBudget,
                KeepAliveMinItemHeight,
                KeepAliveUnknownCount,
                FillCandidateBuffer(),
                _scrollDown);

            y = 0;
            maxWidth = 0;
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                var realize = windowRealization[i] || keepAlive[i];
                entry.InWindow = windowRealization[i];
                SetRealized(entry, realize);

                if (entry.Realized)
                {
                    var previousMeasuredSize = entry.Measured ? entry.Size : -1d;
                    
                    
                    var comparable = entry.Measured && !entry.Prefilled && entry.MeasuredWidth > 1;
                    entry.Control.Measure(new Size(width, double.PositiveInfinity));
                    var desired = entry.Control.DesiredSize;
                    entry.Size = desired.Height;
                    entry.Measured = true;
                    entry.MeasuredWidth = width;
                    entry.MeasuredStyle = HeightStyleStamp;
                    entry.Prefilled = false;
                    
                    
                    
                    if (comparable && Math.Abs(previousMeasuredSize - desired.Height) > 0.5)
                    {
                        OscillatingEntry?.Invoke(this, (i, previousMeasuredSize, desired.Height,
                            entry.Control.GetType().Name, entry.Control.Classes.ToString() ?? string.Empty));
                    }
                    maxWidth = Math.Max(maxWidth, desired.Width);
                }

                maxWidth = Math.Max(maxWidth, MeasureDecorators(i, width));
                y += ResolveSize(i, entry) + _decoratorHeights[i] + Spacing;
            }

            if (_entries.Count > 0)
            {
                y -= Spacing;
            }

            if (!virtualizing)
            {
                break;
            }

            missed = CollectMissedViewportEntries(availableSize);
            if (missed.Count == 0)
            {
                break;
            }
        }

        if (double.IsFinite(width)) _lastWidth = width;
        var size = new Size(maxWidth, Math.Max(0, y));
        _layoutIndexDirty = true;
        CompensateAnchor(size.Height);
        
        
        if (_realizationToggled)
        {
            _realizationToggled = false;
            RealizedSetChanged?.Invoke();
        }
        return size;
    }

        private List<int> CollectMissedViewportEntries(Size availableSize)
    {
        var missed = new List<int>();
        var host = _subscribedScrollHost ?? ScrollHost;
        if (host is null)
        {
            return missed;
        }

        var viewportHeight = host.Viewport.Height;
        if (!double.IsFinite(viewportHeight) || viewportHeight <= 0)
        {
            viewportHeight = double.IsFinite(availableSize.Height) && availableSize.Height > 0
                ? availableSize.Height
                : 720;
        }

        var margin = Math.Max(0, OverscanViewports) * viewportHeight;
        var windowTop = host.Offset.Y - margin;
        var windowBottom = host.Offset.Y + viewportHeight + margin;
        double y = 0;
        for (var i = 0; i < _entries.Count; i++)
        {
            var band = ResolveSize(i, _entries[i]) + _decoratorHeights[i];
            if (!_entries[i].Realized && y + band >= windowTop && y <= windowBottom)
            {
                missed.Add(i);
            }

            y += band + Spacing;
        }

        return missed;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double y = 0;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            
            
            var cursor = y;
            cursor = ArrangeDecorators(i, cursor, finalSize.Width, true);
            if (entry.Realized)
            {
                var height = entry.Measured ? entry.Size : entry.Control.DesiredSize.Height;
                entry.Control.Arrange(new Rect(0, cursor, finalSize.Width, Math.Max(0, height)));
                cursor += height;
            }

            ArrangeDecorators(i, cursor, finalSize.Width, false);
            y += ResolveSize(i, entry) + _decoratorHeights[i] + Spacing;
        }

        return finalSize;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SubscribeScrollHost();
        _anchorOffsetY = double.NaN;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeScrollHost();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScrollHostProperty)
        {
            SubscribeScrollHost();
        }
        else if (change.Property == SpacingProperty || change.Property == EstimatedItemHeightProperty)
        {
            RefreshEstimateFallback();
            _layoutIndexDirty = true;
        }
    }

    private void SubscribeScrollHost()
    {
        var host = ScrollHost ?? this.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
        if (ReferenceEquals(host, _subscribedScrollHost))
        {
            return;
        }

        UnsubscribeScrollHost();
        _subscribedScrollHost = host;
        if (host is not null)
        {
            host.ScrollChanged += OnScrollHostChanged;
        }
    }

    private void UnsubscribeScrollHost()
    {
        if (_subscribedScrollHost is not null)
        {
            _subscribedScrollHost.ScrollChanged -= OnScrollHostChanged;
            _subscribedScrollHost = null;
        }
    }

        private void OnScrollHostChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (!IsVirtualizing)
        {
            return;
        }

        
        if (sender is ScrollViewer host)
        {
            var offsetY = host.Offset.Y;
            if (double.IsFinite(_lastOffsetY) && Math.Abs(offsetY - _lastOffsetY) > 0.5)
            {
                _scrollDown = offsetY > _lastOffsetY;
            }

            _lastOffsetY = offsetY;
        }

        InvalidateMeasure();
    }

    private double[] FillSizeBuffer()
    {
        if (_sizeBuffer.Length != _entries.Count)
        {
            _sizeBuffer = new double[_entries.Count];
        }

        for (var i = 0; i < _entries.Count; i++)
        {
            _sizeBuffer[i] = BandSize(i);
        }

        return _sizeBuffer;
    }

    private bool[] FillPinnedBuffer()
    {
        if (_pinnedBuffer.Length != _entries.Count)
        {
            _pinnedBuffer = new bool[_entries.Count];
        }

        for (var i = 0; i < _entries.Count; i++)
        {
            _pinnedBuffer[i] = _entries[i].ShouldAlwaysRealize;
        }

        return _pinnedBuffer;
    }

    private bool[] FillRealizedBuffer()
    {
        if (_realizedBuffer.Length != _entries.Count)
        {
            _realizedBuffer = new bool[_entries.Count];
        }

        for (var i = 0; i < _entries.Count; i++)
        {
            _realizedBuffer[i] = _entries[i].Realized;
        }

        return _realizedBuffer;
    }

    private bool[] FillInWindowBuffer()
    {
        if (_inWindowBuffer.Length != _entries.Count)
        {
            _inWindowBuffer = new bool[_entries.Count];
        }

        for (var i = 0; i < _entries.Count; i++)
        {
            _inWindowBuffer[i] = _entries[i].InWindow;
        }

        return _inWindowBuffer;
    }

        private bool[]? FillCandidateBuffer()
    {
        if (KeepAliveCandidateResolver is not { } resolver)
        {
            return null;
        }

        if (_candidateBuffer.Length != _entries.Count)
        {
            _candidateBuffer = new bool[_entries.Count];
        }

        for (var i = 0; i < _entries.Count; i++)
        {
            _candidateBuffer[i] = resolver(i);
        }

        return _candidateBuffer;
    }

    private (double Top, double Bottom) ResolveVisibleWindow(bool virtualizing, Size availableSize)
    {
        if (!virtualizing)
        {
            return (double.NegativeInfinity, double.PositiveInfinity);
        }

        var host = _subscribedScrollHost ?? ScrollHost;
        if (host is null)
        {
            return (double.NegativeInfinity, double.PositiveInfinity);
        }

        var viewportHeight = host.Viewport.Height;
        if (!double.IsFinite(viewportHeight) || viewportHeight <= 0)
        {
            viewportHeight = double.IsFinite(availableSize.Height) && availableSize.Height > 0
                ? availableSize.Height
                : 720;
        }

        return WindowedRealization.ResolveWindow(host.Offset.Y, viewportHeight, OverscanViewports);
    }

        private void CompensateAnchor(double extentHeight)
    {
        var host = _subscribedScrollHost ?? ScrollHost;
        if (host is null)
        {
            _anchorOffsetY = double.NaN;
            return;
        }

        var offsetY = host.Offset.Y;
        if (!double.IsFinite(_anchorOffsetY))
        {
            _anchorTop = FindAnchorTop();
            _anchorOffsetY = offsetY;
            return;
        }

        if (Math.Abs(_anchorOffsetY - offsetY) >= 0.5)
        {
            
            _anchorOffsetY = offsetY;
            _anchorTop = FindAnchorTop();
            return;
        }

        var shift = FindAnchorTop() - _anchorTop;
        if (Math.Abs(shift) < 0.5)
        {
            return;
        }

        var maxOffset = Math.Max(0, extentHeight - host.Viewport.Height);
        var target = Math.Clamp(offsetY + shift, 0, maxOffset);
        _anchorTop += target - offsetY;
        _anchorOffsetY = target;
        if (Math.Abs(target - offsetY) < 0.5)
        {
            return;
        }

        host.Offset = new Vector(host.Offset.X, target);
        AnchorCompensationCount++;
    }

        private void PrepareAnchor()
    {
        var host = _subscribedScrollHost ?? ScrollHost;
        if (host is null) return;
        if (double.IsFinite(_anchorOffsetY) && Math.Abs(_anchorOffsetY - host.Offset.Y) < .5) return;
        _anchorOffsetY = host.Offset.Y;
        var offset = Math.Max(0, host.Offset.Y - Margin.Top);
        _anchorIndex = Math.Max(0, FindItemStartIndexAtOffset(offset));
        _anchorTop = FindAnchorTop();
    }

    private double FindAnchorTop() =>
        _anchorIndex > 0 && TryGetItemTop(_anchorIndex, out var top) ? top : 0d;

    private void SetRealized(ItemEntry entry, bool realized)
    {
        if (entry.Realized == realized)
        {
            return;
        }

        _realizationToggled = true;
        if (realized)
        {
            entry.Realized = true;
            Children.Insert(RealizedIndexBefore(_entries.IndexOf(entry)), entry.Control);
        }
        else
        {
            
            
            Children.Remove(entry.Control);
            entry.Realized = false;
        }
    }

        private int RealizedIndexBefore(int entryIndex)
    {
        for (var i = entryIndex; i < _entries.Count; i++)
        {
            if (!_entries[i].Realized)
            {
                continue;
            }

            var at = Children.IndexOf(_entries[i].Control);
            if (at >= 0)
            {
                return at;
            }
        }

        return Children.Count;
    }

        private const double HeightCacheWidthBucketSize = 240d;
    private const int HeightCacheMaxEntries = 50_000;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(ulong Hash, int Style, int WidthBucket), double> s_heightCache = new();

        private readonly List<(ItemEntry Entry, ulong Hash, int Style)> _heightHints = [];

    public static void CacheItemHeight(ulong hash, int styleStamp, double measuredWidth, double height)
    {
        if (height <= 1 || !(measuredWidth > 1))
        {
            return;
        }

        if (s_heightCache.Count >= HeightCacheMaxEntries)
        {
            
            ClearItemHeightCache();
        }

        s_heightCache[(hash, styleStamp, HeightCacheWidthBucket(measuredWidth))] = height;
    }

        public static void ClearItemHeightCache() => s_heightCache.Clear();

        public void SetItemHeightHint(int index, ulong hash, int styleStamp)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return;
        }

        _heightHints.Add((_entries[index], hash, styleStamp));
    }

        public bool TryGetMeasuredItemHeight(int index, out double height, out double measuredWidth, out int styleStamp)
    {
        height = 0d;
        measuredWidth = double.NaN;
        styleStamp = 0;
        if (index < 0 || index >= _entries.Count)
        {
            return false;
        }

        var entry = _entries[index];
        if (!entry.Measured || entry.Prefilled || entry.MeasuredWidth <= 1)
        {
            return false;
        }

        height = BandSize(index);
        measuredWidth = entry.MeasuredWidth;
        styleStamp = entry.MeasuredStyle;
        return true;
    }

    private static int HeightCacheWidthBucket(double width) =>
        (int)Math.Clamp(width / HeightCacheWidthBucketSize, 0, 20);

    private void ApplyHeightHints(double width)
    {
        if (_heightHints.Count == 0 || !(width > 1))
        {
            return;
        }

        var bucket = HeightCacheWidthBucket(width);
        foreach (var (entry, hash, style) in _heightHints)
        {
            if (!entry.Measured && s_heightCache.TryGetValue((hash, style, bucket), out var height) && height > 1)
            {
                entry.Size = height;
                entry.Measured = true;
                entry.Prefilled = true;
                _layoutIndexDirty = true;
            }
        }

        _heightHints.Clear();
    }

        public static event Action<WindowedStackPanel, (int Index, double Old, double New, string TypeName, string Classes)>? OscillatingEntry;

        private double _estimateFallbackHeight = 24d;

    private void RefreshEstimateFallback() => _estimateFallbackHeight = MeasuredAverageHeight;

    private double ResolveSize(int index, ItemEntry entry) =>
        entry.Measured ? entry.Size : ResolveEstimate(index);

        private double ResolveEstimate(int index)
    {
        if (EstimateHeightResolver?.Invoke(index, _estimateWidth) is { } estimate
            && double.IsFinite(estimate) && estimate > 0)
        {
            return estimate;
        }

        return Math.Max(0, _estimateFallbackHeight);
    }

        private double BandSize(int index) =>
        ResolveSize(index, _entries[index]) + DecoratorHeight(index);

    private double DecoratorHeight(int band) =>
        band >= 0 && band < _decoratorHeights.Length ? _decoratorHeights[band] : 0d;

        private void CollectDecorators()
    {
        _decorators.Clear();
        if (_decoratorHeights.Length != _entries.Count)
        {
            _decoratorHeights = new double[_entries.Count];
        }
        else
        {
            Array.Clear(_decoratorHeights);
        }
        _layoutIndexDirty = true;

        if (_entries.Count == 0)
        {
            return;
        }

        var band = 0;
        foreach (var child in Children)
        {
            while (band < _entries.Count && !_entries[band].Realized)
            {
                band++;
            }

            if (band < _entries.Count && ReferenceEquals(_entries[band].Control, child))
            {
                band++;
                continue;
            }

            _decorators.Add(new DecoratorEntry(
                band < _entries.Count ? band : _entries.Count - 1,
                child,
                band < _entries.Count));
        }
    }

        private double MeasureDecorators(int band, double width)
    {
        if (_decorators.Count == 0)
        {
            return 0d;
        }

        var height = 0d;
        var maxWidth = 0d;
        foreach (var decorator in _decorators)
        {
            if (decorator.Band != band)
            {
                continue;
            }

            decorator.Control.Measure(new Size(width, double.PositiveInfinity));
            decorator.Height = decorator.Control.DesiredSize.Height;
            height += decorator.Height;
            maxWidth = Math.Max(maxWidth, decorator.Control.DesiredSize.Width);
        }

        _decoratorHeights[band] = height;
        return maxWidth;
    }

        private double ArrangeDecorators(int band, double cursor, double width, bool above)
    {
        foreach (var decorator in _decorators)
        {
            if (decorator.Band != band || decorator.Above != above)
            {
                continue;
            }

            decorator.Control.Arrange(new Rect(0, cursor, width, Math.Max(0, decorator.Height)));
            cursor += decorator.Height;
        }

        return cursor;
    }
}
