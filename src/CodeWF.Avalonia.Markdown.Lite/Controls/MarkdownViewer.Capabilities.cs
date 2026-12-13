using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

public partial class MarkdownViewer
{
        public static readonly StyledProperty<bool> IsTaskEditingEnabledProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(IsTaskEditingEnabled), true);
    public bool IsTaskEditingEnabled { get => GetValue(IsTaskEditingEnabledProperty); set => SetValue(IsTaskEditingEnabledProperty, value); }
    
    private readonly MarkdownRenderScheduler _scheduler;
    private MarkdownRenderMode _lastRenderMode = MarkdownRenderMode.Full;
    private TimeSpan _lastParseDuration;
    private int _taskMarkerOffset = -1;

        public bool IsBlockRealized(int blockIndex) =>
        _virtualizingHost is null || _virtualizingHost.GetRealizedItem(blockIndex) is not null;

        public int RealizedBlockCount => _virtualizingHost?.RealizedItemCount ?? _renderedBlocks.Count;

        public readonly record struct MarkdownReadingPosition(int BlockIndex, double BlockRatio, double DocumentRatio);

        public ScrollViewer? ScrollHost { get; set; }

        public event EventHandler<MarkdownTaskWriteResult>? TaskWriteBackRequested;

        public MarkdownRenderMode LastRenderMode => _lastRenderMode;

        public TimeSpan LastParseDuration => _lastParseDuration;

        public MarkdownDocumentModel CurrentModel => _renderedModel;

        public MarkdownReadingPosition? SaveReadingPosition()
    {
        if (_renderedBlocks.Count == 0 || _documentHost is null)
        {
            return null;
        }

        var host = ResolveScrollHost();
        if (host is null)
        {
            return new MarkdownReadingPosition(0, 0, 0);
        }

        var offset = host.Offset.Y;
        var viewportHeight = Math.Max(1, host.Viewport.Height);
        var documentHeight = Math.Max(viewportHeight, host.Extent.Height);
        
        var probeOffset = host.TranslatePoint(new Point(0, viewportHeight / 2), _documentHost)?.Y ?? offset + viewportHeight / 2;
        var startIndex = 0;
        if (_virtualizingHost is { } virtualizingHost)
        {
            var panelOriginY = virtualizingHost.TranslatePoint(new Point(0, 0), _documentHost)?.Y ?? 0;
            startIndex = Math.Max(0, virtualizingHost.FindMeasuredItemAtOffset(probeOffset - panelOriginY));
        }

        for (var i = startIndex; i < _renderedBlocks.Count; i++)
        {
            
            
            if (_virtualizingHost is not null && !_virtualizingHost.IsItemMeasured(i))
            {
                continue;
            }

            var control = _renderedBlocks[i].Control;
            if (control.TranslatePoint(new Point(0, 0), _documentHost) is not { } origin)
            {
                continue;
            }

            
            var top = origin.Y;
            var height = Math.Max(1, control.Bounds.Height);
            if (probeOffset > top + height)
            {
                continue;
            }

            
            var ratioInBlock = (probeOffset - top) / height;
            var documentRatio = Math.Clamp((offset + viewportHeight / 2) / documentHeight, 0d, 1d);
            return new MarkdownReadingPosition(i, ratioInBlock, documentRatio);
        }

        var lastIndex = _renderedBlocks.Count - 1;
        return new MarkdownReadingPosition(lastIndex, 1, Math.Clamp((offset + viewportHeight / 2) / documentHeight, 0d, 1d));
    }

        public bool RestoreReadingPosition(MarkdownReadingPosition? position)
    {
        if (position is not { } value || _renderedBlocks.Count == 0 || _documentHost is null)
        {
            return false;
        }

        var host = ResolveScrollHost();
        if (host is null || host.Extent.Height <= 0)
        {
            return false;
        }

        var index = Math.Clamp(value.BlockIndex, 0, _renderedBlocks.Count - 1);
        
        _virtualizingHost?.PinItem(index);
        _virtualizingHost?.RealizeItem(index);
        
        
        for (var pass = 0; pass < 4; pass++)
        {
            host.UpdateLayout();
            var viewportHeight = Math.Max(1, host.Viewport.Height);
            var point = _renderedBlocks[index].Control.TranslatePoint(
                new Point(0, _renderedBlocks[index].Control.Bounds.Height * value.BlockRatio), host);
            if (point is null) return false;
            var target = Math.Clamp(host.Offset.Y + point.Value.Y - viewportHeight / 2,
                0, Math.Max(0, host.Extent.Height - viewportHeight));
            if (Math.Abs(target - host.Offset.Y) < .5) return true;
            host.Offset = new Vector(host.Offset.X, target);
        }
        host.UpdateLayout();
        return true;
    }

        public void RefreshRemoteImages()
    {
        MarkdownViewer.s_imageCacheInvalidator?.Invoke();
        if (!TryRefreshRemoteImageBlocks())
        {
            QueueRenderDocument(MarkdownRenderMode.Full);
        }
    }

        public int ConsumePendingTaskWriteBackOffset()
    {
        var offset = _taskMarkerOffset;
        _taskMarkerOffset = -1;
        return offset;
    }

        public IReadOnlyList<MarkdownOutlineItem> GetOutline() =>
        _documentHost is null ? [] : MarkdownOutlineExtractor.Extract(_renderedModel);

        public bool ScrollToBlock(int blockIndex)
    {
        if (_documentHost is null || blockIndex < 0 || blockIndex >= _renderedBlocks.Count)
        {
            return false;
        }

        var host = ResolveScrollHost();
        if (host is null)
        {
            return false;
        }

        var index = Math.Clamp(blockIndex, 0, _renderedBlocks.Count - 1);
        _virtualizingHost?.PinItem(index);
        _virtualizingHost?.RealizeItem(index);
        for (var pass = 0; pass < 4; pass++)
        {
            host.UpdateLayout();
            if (_renderedBlocks[index].Control.TranslatePoint(new Point(0, 0), host) is not { } point)
            {
                return false;
            }

            var target = Math.Clamp(
                host.Offset.Y + point.Y,
                0, Math.Max(0, host.Extent.Height - host.Viewport.Height));
            if (Math.Abs(target - host.Offset.Y) < .5)
            {
                return true;
            }

            host.Offset = new Vector(host.Offset.X, target);
        }

        host.UpdateLayout();
        return true;
    }

        public double GetSourceLineFallbackRatio(int sourceLine)
    {
        var model = CurrentModel;
        if (model.Blocks.Count == 0)
        {
            return 0d;
        }

        var offset = GetSourceLineOffset(Markdown ?? string.Empty, sourceLine);
        var blocks = model.Blocks;
        
        var low = 0;
        var high = blocks.Count - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (blocks[mid].SourceSpan.Start <= offset) low = mid;
            else high = mid - 1;
        }
        var block = blocks[low];
        var spanLength = Math.Max(1, block.SourceSpan.Length);
        var intra = Math.Clamp((offset - block.SourceSpan.Start) / (double)spanLength, 0d, 1d);
        return (low + intra) / blocks.Count;
    }

        public bool ScrollToSourceOffset(int sourceOffset)
    {
        var rendered = FindRenderedBlockBySourceOffset(sourceOffset);
        if (rendered is null)
        {
            return false;
        }

        return ScrollToBlock(_renderedBlocks.IndexOf(rendered));
    }

    private MarkdownDocumentModel ParseMarkdownWithTiming(string text)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var model = MarkdownParser.Parse(text, _documentPipeline);
        _lastParseDuration = System.Diagnostics.Stopwatch.GetElapsedTime(start);
        return model;
    }

        private void ScheduleRender(MarkdownRenderMode mode)
    {
        if (_documentHost is null)
        {
            return;
        }

        var text = Markdown ?? string.Empty;
        if (mode == MarkdownRenderMode.Full)
        {
            RenderDocumentFull(text);
            return;
        }

        if (string.Equals(text, _renderedMarkdown, StringComparison.Ordinal))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(text) || _renderedBlocks.Count == 0)
        {
            RenderDocumentFull(text);
            return;
        }

        _scheduler.Queue(text);
    }

    private void OnSchedulerParseCompleted(object? sender, MarkdownParseResult result)
    {
        if (_documentHost is null)
        {
            return;
        }

        if (!string.Equals(result.Snapshot.Text, Markdown ?? string.Empty, StringComparison.Ordinal))
        {
            
            return;
        }

        _lastParseDuration = result.Duration;
        StoreBlockHeightsBeforeReplacing(result.Snapshot.Text);
        var dirtySpan = result.DirtySpanValid ? result.DirtySpan : (MarkdownTextSpan?)null;
        if (!result.IsFirstParse && TryRenderIncremental(result.Snapshot.Text, result.Model, dirtySpan))
        {
            return;
        }

        RenderDocumentFull(result.Snapshot.Text, result.Model);
    }

    private void OnSchedulerParseFailed(object? sender, Exception exception)
    {
        
        System.Diagnostics.Debug.WriteLine($"Markdown parse failed: {exception}");
    }

        private int _streamingGeneration = -1;

    private void OnStreamingSourceChanged(Streaming.MarkdownStreamingDocument? oldValue, Streaming.MarkdownStreamingDocument? newValue)
    {
        if (ReferenceEquals(oldValue, newValue))
        {
            return;
        }

        if (oldValue is not null)
        {
            oldValue.SnapshotReady -= OnStreamingSnapshotReady;
        }

        if (newValue is null)
        {
            return;
        }

        _streamingGeneration = -1;
        newValue.SnapshotReady += OnStreamingSnapshotReady;
        if (newValue.Latest.Source.Length > 0)
        {
            OnStreamingSnapshotReady(newValue, newValue.Latest);
        }
        else
        {
            RenderDocumentFull(string.Empty);
        }
    }

    private void OnStreamingSnapshotReady(object? sender, Streaming.MarkdownStreamingSnapshot snapshot)
    {
        if (_documentHost is null)
        {
            return;
        }

        
        var streamingSource = StreamingSource;
        if (streamingSource is null || !ReferenceEquals(sender, streamingSource))
        {
            return;
        }

        var latest = streamingSource.Latest;
        if (latest.Generation != snapshot.Generation || latest.Version != snapshot.Version)
        {
            return;
        }

        _lastParseDuration = snapshot.ParseDuration;
        var text = snapshot.Model.Source;
        if (snapshot.Generation != _streamingGeneration)
        {
            if (snapshot.IsComplete) _streamingGeneration = snapshot.Generation;
            RenderDocumentFull(text, snapshot.Model);
            _streamingGeneration = snapshot.Generation;
            return;
        }

        StoreBlockHeightsBeforeReplacing(text);
        if (!TryRenderIncremental(text, snapshot.Model, null))
        {
            RenderDocumentFull(text, snapshot.Model);
        }
    }

        public readonly record struct MarkdownBlockHit(int BlockIndex, MarkdownBlockKind Kind, int SourceStart, int SourceLine);

        public bool TryGetBlockAt(Point point, out MarkdownBlockHit hit)
    {
        hit = default;
        if (_documentHost is null)
        {
            return false;
        }

        if (_virtualizingHost is { } panel && this.TranslatePoint(point, panel) is { } panelPoint)
        {
            var center = panel.FindItemAtOffset(Math.Max(0, panelPoint.Y));
            var first = Math.Max(0, center - 3);
            var last = Math.Min(_renderedBlocks.Count - 1, center + 3);
            for (var i = first; i <= last; i++)
            {
                if (HitIsRenderedBlock(i, point, ref hit))
                {
                    return true;
                }
            }

            return false;
        }

        for (var i = 0; i < _renderedBlocks.Count; i++)
        {
            if (HitIsRenderedBlock(i, point, ref hit))
            {
                return true;
            }
        }

        return false;
    }

    private bool HitIsRenderedBlock(int index, Point point, ref MarkdownBlockHit hit)
    {
        if (index < 0 || index >= _renderedBlocks.Count)
        {
            return false;
        }

        var rendered = _renderedBlocks[index];
        if (rendered.Control.TranslatePoint(new Point(0, 0), this) is not { } origin
            || !new Rect(origin, rendered.Control.Bounds.Size).Contains(point))
        {
            return false;
        }

        var modelBlock = index < _renderedModel.Blocks.Count ? _renderedModel.Blocks[index] : null;
        hit = new MarkdownBlockHit(
            index,
            modelBlock?.Kind ?? rendered.Kind,
            rendered.Start,
            GetSourceLineOfOffset(Markdown ?? string.Empty, rendered.Start));
        return true;
    }

        private string? _lineStartText;
    private int[]? _lineStartIndex;

    private int GetSourceLineOfOffset(string text, int offset)
    {
        if (!ReferenceEquals(_lineStartText, text))
        {
            _lineStartText = text;
            var starts = new List<int>(1 + text.Length / 40) { 0 };
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    starts.Add(i + 1);
                }
            }

            _lineStartIndex = starts.ToArray();
        }

        var lineStarts = _lineStartIndex!;
        var limit = Math.Clamp(offset, 0, text.Length);
        var low = 0;
        var high = lineStarts.Length - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (lineStarts[mid] <= limit)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low + 1;
    }

    private ScrollViewer? ResolveScrollHost()
    {
        if (ScrollHost is not null)
        {
            return ScrollHost;
        }

        return this.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
    }

    private bool TryGetSourceOffsetBoundsNow(int sourceOffset, out Rect bounds)
    {
        bounds = default;
        if (_documentHost is null || _renderedBlocks.Count == 0)
        {
            return false;
        }

        var renderedBlock = FindRenderedBlockBySourceOffset(sourceOffset);
        if (renderedBlock is null)
        {
            return false;
        }

        
        
        var blockIndex = _renderedBlocks.IndexOf(renderedBlock);
        _virtualizingHost?.PinItem(blockIndex);
        _virtualizingHost?.RealizeItem(blockIndex);
        UpdateLayout();

        if (renderedBlock.Control.TranslatePoint(new Point(0, 0), this) is not { } topLeft)
        {
            return false;
        }

        bounds = new Rect(topLeft, renderedBlock.Control.Bounds.Size);
        return true;
    }

    private void OnTaskMarkerClick(CheckBox checkBox, bool isChecked)
    {
        if (!IsTaskEditingEnabled) return;
        if (checkBox.Tag is not int markerStart)
        {
            return;
        }

        var result = MarkdownTaskListWriter.SetTaskState(Markdown, markerStart, isChecked);
        if (result is null)
        {
            return;
        }

        _taskMarkerOffset = markerStart;
        TaskWriteBackRequested?.Invoke(this, result);
    }

    private void AttachTaskMarkerInteraction(CheckBox checkBox, int markerStart)
    {
        checkBox.Tag = markerStart;
        
        checkBox.Bind(IsEnabledProperty, this.GetObservable(IsTaskEditingEnabledProperty));
        checkBox.IsHitTestVisible = true;
        checkBox.Click += OnTaskMarkerClickHandler;
        _currentBlockDisposables.Add(new TaskMarkerBinding(this, checkBox));
    }

    private void OnTaskMarkerClickHandler(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox checkBox)
        {
            OnTaskMarkerClick(checkBox, checkBox.IsChecked == true);
        }
    }

    private static bool IsTaskMarkerInteractive(bool isTask, bool allowInteractiveTasks)
    {
        return isTask && allowInteractiveTasks;
    }

    bool Rendering.IMarkdownRenderContext.TaskMarkersInteractive => true;

    void Rendering.IMarkdownRenderContext.AttachTaskMarkerInteraction(CheckBox checkBox, int markerStart) =>
        AttachTaskMarkerInteraction(checkBox, markerStart);

    private bool TryRefreshRemoteImageBlocks()
    {
        if (_documentHost is null || _renderedBlocks.Count == 0)
        {
            return false;
        }

        for (var i = 0; i < _renderedBlocks.Count; i++)
        {
            var block = _renderedBlocks[i];
            if (!block.HasRemoteImage)
            {
                continue;
            }

            if (i >= _renderedModel.Blocks.Count)
            {
                return false;
            }

            var modelBlock = _renderedModel.Blocks[i];
            var syntaxStart = Math.Max(modelBlock.SyntaxBlock.Span.Start, 0);
            _currentBlockOrigin = Math.Max(modelBlock.SourceSpan.Start - syntaxStart, 0);
            var control = ConvertBlock(modelBlock.SyntaxBlock, _renderedMarkdown);
            if (control is null)
            {
                return false;
            }

            var blockDisposables = ExtractCurrentBlockDisposables(_currentBlockDisposables.Count);
            var replacement = RenderedBlock.FromModel(
                modelBlock,
                control,
                blockDisposables,
                ContainsRemoteImage(modelBlock),
                TryGetTaskMarkerOffset(_renderedMarkdown, modelBlock));
            block.Cleanup();
            ReplaceBlockControl(i, control);
            _renderedBlocks[i] = replacement;
        }

        ResetSelectionState();
        RefreshSelectionBlocks();
        InvalidateDocumentLayout();
        return true;
    }

    private static int TryGetTaskMarkerOffset(string? markdown, MarkdownDocumentBlock modelBlock)
    {
        return MarkdownTaskListWriter.TryLocateTaskMarker(
            markdown,
            modelBlock.SourceSpan.Start,
            modelBlock.SourceSpan.End,
            out var markerStart,
            out _)
            ? markerStart
            : -1;
    }

        internal static bool ContainsRemoteImage(MarkdownDocumentBlock block)
    {
        var source = block.SourceText;
        if (source.Length == 0 || !source.Contains("![", StringComparison.Ordinal))
        {
            return false;
        }

        return source.Contains("http://", StringComparison.OrdinalIgnoreCase)
               || source.Contains("https://", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class TaskMarkerBinding : IDisposable
    {
        private readonly MarkdownViewer _viewer;
        private readonly CheckBox _checkBox;

        public TaskMarkerBinding(MarkdownViewer viewer, CheckBox checkBox)
        {
            _viewer = viewer;
            _checkBox = checkBox;
        }

        public void Dispose()
        {
            _checkBox.Click -= _viewer.OnTaskMarkerClickHandler;
            _checkBox.Tag = null;
        }
    }
}
