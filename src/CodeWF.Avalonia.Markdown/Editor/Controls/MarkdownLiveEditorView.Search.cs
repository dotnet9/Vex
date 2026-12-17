using System.Text;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Editor.Services;
using CodeWF.Avalonia.Markdown.Search;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public partial class MarkdownLiveEditorView
{
    public static readonly StyledProperty<IBrush?> SearchHighlightBrushProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, IBrush?>(
            nameof(SearchHighlightBrush), new ImmutableSolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xD5, 0x4F)));
    public static readonly StyledProperty<IBrush?> SearchCurrentBrushProperty =
        AvaloniaProperty.Register<MarkdownLiveEditorView, IBrush?>(
            nameof(SearchCurrentBrush), new ImmutableSolidColorBrush(Color.FromArgb(0xAA, 0xFF, 0x98, 0x00)));

    public IBrush? SearchHighlightBrush
    {
        get => GetValue(SearchHighlightBrushProperty);
        set => SetValue(SearchHighlightBrushProperty, value);
    }
    public IBrush? SearchCurrentBrush
    {
        get => GetValue(SearchCurrentBrushProperty);
        set => SetValue(SearchCurrentBrushProperty, value);
    }

    public event EventHandler<MarkdownLiveEditorSearchResultEventArgs>? SearchResultProduced;

    private List<MarkdownTextSearchMatch>? _searchMatches;
    private int _searchCurrentIndex = -1;
    private bool _searchPaintQueued;
    private Dictionary<int, List<(int Start, int Length, IBrush Brush)>>? _searchEntriesByBlock;

    public int MatchCount => _searchMatches?.Count ?? 0;
    public int CurrentMatchIndex => _searchCurrentIndex;

    public int CurrentMatchLine
    {
        get
        {
            if (_searchMatches is null || _searchCurrentIndex < 0 || _searchCurrentIndex >= _searchMatches.Count) return 0;
            return _textBuffer.GetLineColumn(_searchMatches[_searchCurrentIndex].Index).Line;
        }
    }

    private void InitializeSearch()
    {
        MarkdownChanged += (_, _) => OnSearchTextChanged();
        LayoutUpdated += (_, _) => QueueSearchRepaint();
    }

    public void Search(MarkdownEditorSearchCommand command)
    {
        if (string.IsNullOrEmpty(command.SearchText))
        {
            ClearSearch();
            ReportSearch(_localizer.Get(MarkdownEditorText.EnterSearchTextFirst), 0, 0);
            return;
        }

        var matches = EvaluateSearch(command, out var failure, out var failureDetail);
        if (failure is not null)
        {
            ClearSearch();
            var messageKey = failure == MarkdownTextSearchFailure.TimedOut
                ? MarkdownEditorText.SearchTimedOutFormat
                : MarkdownEditorText.SearchInvalidRegexFormat;
            ReportSearch(_localizer.Format(messageKey, failureDetail ?? string.Empty), 0, 0);
            return;
        }

        switch (command.Action)
        {
            case MarkdownEditorSearchAction.Count:
                SearchCount(command, matches);
                break;
            case MarkdownEditorSearchAction.FindNext:
                SearchMove(command, matches, forward: true);
                break;
            case MarkdownEditorSearchAction.FindPrevious:
                SearchMove(command, matches, forward: false);
                break;
            case MarkdownEditorSearchAction.ReplaceNext:
                SearchReplaceNext(command, matches);
                break;
            case MarkdownEditorSearchAction.ReplaceAll:
                SearchReplaceAll(command, matches);
                break;
        }
    }

    public void ClearSearch()
    {
        _searchMatches = null;
        _searchCurrentIndex = -1;
        _searchEntriesByBlock = null;
        foreach (var view in RealizedTextBlocks) view.ClearSearchHighlights();
    }

    private List<MarkdownTextSearchMatch> EvaluateSearch(
        MarkdownEditorSearchCommand command,
        out MarkdownTextSearchFailure? failure,
        out string? failureDetail)
    {
        return MarkdownTextSearch.FindAll(
            Text,
            command.SearchText,
            command.IsMatchCase,
            command.IsWholeWord,
            command.IsRegex,
            out failure,
            out failureDetail);
    }

    private void SearchCount(MarkdownEditorSearchCommand command, List<MarkdownTextSearchMatch> matches)
    {
        if (matches.Count == 0)
        {
            SetSearchMatches(matches, -1);
            ReportSearch(_localizer.Format(MarkdownEditorText.SearchNoMatchFormat, command.SearchText), 0, 0);
            return;
        }

        var index = NextSearchMatchIndex(matches, Selection.Start, out _);
        SetSearchMatches(matches, index);
        ReportSearch(
            _localizer.Format(MarkdownEditorText.SearchMatchCountFormat, matches.Count, command.SearchText),
            index + 1,
            matches.Count);
    }

    private void SearchMove(MarkdownEditorSearchCommand command, List<MarkdownTextSearchMatch> matches, bool forward)
    {
        var current = ResolveCurrentSearchIndex(matches);
        var index = forward
            ? NextSearchMatchIndex(matches, ForwardSearchStart(matches, current), out var wrapped)
            : PreviousSearchMatchIndex(matches, BackwardSearchStart(matches, current), out wrapped);
        if (index < 0)
        {
            SetSearchMatches(matches, -1);
            ReportSearch(_localizer.Format(MarkdownEditorText.SearchNoMatchFormat, command.SearchText), 0, 0);
            return;
        }

        SetSearchMatches(matches, index);
        RevealSearchMatch(matches[index]);
        var line = _textBuffer.GetLineColumn(matches[index].Index).Line;
        var messageKey = wrapped
            ? MarkdownEditorText.SearchFoundWrappedOnLineFormat
            : MarkdownEditorText.SearchFoundOnLineFormat;
        ReportSearch(
            _localizer.Format(messageKey, command.SearchText, line, index + 1, matches.Count),
            index + 1,
            matches.Count);
    }

    private int ForwardSearchStart(List<MarkdownTextSearchMatch> matches, int current) =>
        current >= 0 ? matches[current].Index + matches[current].Length : Selection.Start + Selection.Length;

    private int BackwardSearchStart(List<MarkdownTextSearchMatch> matches, int current) =>
        current >= 0 ? matches[current].Index : Selection.Start;

    private void SearchReplaceNext(MarkdownEditorSearchCommand command, List<MarkdownTextSearchMatch> matches)
    {
        var currentIndex = ResolveCurrentSearchIndex(matches);
        if (currentIndex < 0)
        {
            SearchMove(command, matches, forward: true);
            return;
        }

        if (!TryGetSearchReplacement(command, matches[currentIndex], out var replacement)) return;
        var match = matches[currentIndex];
        ApplySearchReplacement(match.Index, match.Length, replacement);
        RefreshSearchAfterReplace(command, match.Index + replacement.Length, replacedOne: true);
    }

    private int ResolveCurrentSearchIndex(List<MarkdownTextSearchMatch> matches)
    {
        if (_searchMatches is null || _searchCurrentIndex < 0
            || _searchCurrentIndex >= matches.Count || _searchMatches.Count != matches.Count)
        {
            return -1;
        }

        var previous = _searchMatches[_searchCurrentIndex];
        var current = matches[_searchCurrentIndex];
        return previous.Index == current.Index && previous.Length == current.Length
            ? _searchCurrentIndex
            : -1;
    }

    private void SearchReplaceAll(MarkdownEditorSearchCommand command, List<MarkdownTextSearchMatch> matches)
    {
        if (matches.Count == 0)
        {
            SetSearchMatches(matches, -1);
            ReportSearch(_localizer.Format(MarkdownEditorText.SearchNoMatchFormat, command.SearchText), 0, 0);
            return;
        }

        var text = Text;
        var replacements = new List<string>(matches.Count);
        foreach (var match in matches)
        {
            if (!TryGetSearchReplacement(command, match, out var replacement)) return;
            replacements.Add(replacement);
        }

        var builder = new StringBuilder(text.Length);
        var offset = 0;
        for (var i = 0; i < matches.Count; i++)
        {
            builder.Append(text, offset, matches[i].Index - offset);
            builder.Append(replacements[i]);
            offset = matches[i].Index + matches[i].Length;
        }
        builder.Append(text, offset, text.Length - offset);
        var replacedCount = matches.Count;

        ApplySearchReplacement(-1, -1, builder.ToString());
        RefreshSearchAfterReplace(command, 0, replacedOne: false);
        ReportSearch(_localizer.Format(MarkdownEditorText.SearchReplacedAllFormat, replacedCount), 0, MatchCount);
    }

    private void ApplySearchReplacement(int start, int length, string replacement)
    {
        var before = CaptureSnapshot();
        var text = start >= 0 ? Text.Remove(start, length).Insert(start, replacement) : replacement;
        _undo.Add(new SnapshotEntry(before));
        TrimUndo();
        _redo.Clear();
        _lastUndoPush = Environment.TickCount64;
        _undoSeparate = true;
        _restoringHistory = true;
        try { SetText(text); }
        finally { _restoringHistory = false; }
        RaiseChanged();
    }

    private void RefreshSearchAfterReplace(MarkdownEditorSearchCommand command, int caretOffset, bool replacedOne)
    {
        var matches = EvaluateSearch(command, out _, out _);
        if (replacedOne && matches.Count > 0)
        {
            var index = NextSearchMatchIndex(matches, caretOffset, out _);
            SetSearchMatches(matches, index);
            RevealSearchMatch(matches[index]);
            ReportSearch(
                _localizer.Format(MarkdownEditorText.SearchFoundOnLineFormat,
                    command.SearchText, _textBuffer.GetLineColumn(matches[index].Index).Line, index + 1, matches.Count),
                index + 1,
                matches.Count);
            return;
        }

        SetSearchMatches(matches, -1);
    }

    private bool TryGetSearchReplacement(
        MarkdownEditorSearchCommand command,
        MarkdownTextSearchMatch match,
        out string replacementText)
    {
        replacementText = command.ReplacementText;
        if (!command.IsRegex || match.RegexMatch is null) return true;
        try
        {
            replacementText = match.RegexMatch.Result(command.ReplacementText);
            return true;
        }
        catch (ArgumentException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownLiveEditorView] {exception}", exception);
            ReportSearch(_localizer.Format(MarkdownEditorText.SearchInvalidRegexFormat, exception.Message), 0, 0);
            return false;
        }
    }

    private void SetSearchMatches(List<MarkdownTextSearchMatch> matches, int currentIndex)
    {
        _searchMatches = matches;
        _searchCurrentIndex = matches.Count == 0 ? -1 : Math.Clamp(currentIndex, -1, matches.Count - 1);
        RebuildSearchEntryMap();
        ApplySearchHighlightsToRealizedBlocks();
    }

    private void OnSearchTextChanged()
    {
        if (_searchMatches is null || _searchMatches.Count == 0) return;
        _searchMatches = null;
        _searchCurrentIndex = -1;
        _searchEntriesByBlock = null;
        ApplySearchHighlightsToRealizedBlocks();
    }

    private void QueueSearchRepaint()
    {
        if (_searchMatches is null) return;
        if (_searchPaintQueued) return;
        _searchPaintQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _searchPaintQueued = false;
            if (_searchMatches is not null) ApplySearchHighlightsToRealizedBlocks();
        }, DispatcherPriority.Background);
    }

    private void ApplySearchHighlightsToRealizedBlocks()
    {
        foreach (var view in RealizedTextBlocks)
        {
            var index = _models.IndexOf(view.Model);
            if (index < 0) continue;
            var entries = _searchEntriesByBlock is not null && _searchEntriesByBlock.TryGetValue(index, out var list)
                ? list
                : null;
            if (entries is { Count: > 0 }) view.ApplySearchHighlights(entries);
            else view.ClearSearchHighlights();
        }
    }

    private void RebuildSearchEntryMap()
    {
        _searchEntriesByBlock = null;
        var matches = _searchMatches;
        if (matches is null || matches.Count == 0) return;
        var map = new Dictionary<int, List<(int Start, int Length, IBrush Brush)>>();
        var blockIndex = 0;
        for (var m = 0; m < matches.Count; m++)
        {
            var match = matches[m];
            while (blockIndex + 1 < _models.Count && GetContentStart(blockIndex + 1) <= match.Index) blockIndex++;
            if (blockIndex >= _models.Count) break;
            var contentStart = GetContentStart(blockIndex);
            var contentEnd = contentStart + GetModelText(_models[blockIndex]).Length;
            if (match.Index < contentStart || match.Index + match.Length > contentEnd) continue;
            var brush = m == _searchCurrentIndex ? SearchCurrentBrush : SearchHighlightBrush;
            if (brush is null) continue;
            if (!map.TryGetValue(blockIndex, out var list))
            {
                list = [];
                map[blockIndex] = list;
            }
            list.Add((match.Index - contentStart, match.Length, brush));
        }
        _searchEntriesByBlock = map;
    }

    private int SearchBlockIndexFor(int offset)
    {
        var index = 0;
        for (var i = 0; i < _models.Count; i++)
        {
            if (GetContentStart(i) > offset) break;
            index = i;
        }
        return index;
    }

    private void RevealSearchMatch(MarkdownTextSearchMatch match)
    {
        var blockIndex = SearchBlockIndexFor(match.Index);
        RevealBlock(blockIndex);
        Dispatcher.UIThread.Post(() => ScrollSearchMatchIntoView(blockIndex, match), DispatcherPriority.Loaded);
    }

    private void ScrollSearchMatchIntoView(int blockIndex, MarkdownTextSearchMatch match)
    {
        if (_blockHost.ScrollHost is not { } scroll) return;
        var offsetInBlock = match.Index - GetContentStart(blockIndex);
        for (var pass = 0; pass < 3; pass++)
        {
            var block = blockIndex >= 0 && blockIndex < _blockViews.Count ? FindBlockView(_blockViews[blockIndex]) : null;
            if (block is null) return;
            scroll.UpdateLayout();
            if (block.GetTextBounds(offsetInBlock) is not { } rect) return;
            if (block.TranslatePoint(rect.TopLeft, scroll) is not { } origin) return;
            if (origin.Y >= 0 && origin.Y + rect.Height <= scroll.Bounds.Height) return;
            var target = scroll.Offset.Y + origin.Y - scroll.Bounds.Height / 2;
            scroll.Offset = new global::Avalonia.Vector(scroll.Offset.X, Math.Max(0, target));
        }
    }

    private void ReportSearch(string message, int currentIndex, int totalCount) =>
        SearchResultProduced?.Invoke(this, new MarkdownLiveEditorSearchResultEventArgs(message, currentIndex, totalCount));

    private static int NextSearchMatchIndex(List<MarkdownTextSearchMatch> matches, int startOffset, out bool wrapped)
    {
        wrapped = false;
        if (matches.Count == 0) return -1;
        var start = Math.Max(0, startOffset);
        for (var index = 0; index < matches.Count; index++)
        {
            if (matches[index].Index >= start) return index;
        }
        wrapped = true;
        return 0;
    }

    private static int PreviousSearchMatchIndex(List<MarkdownTextSearchMatch> matches, int startOffset, out bool wrapped)
    {
        wrapped = false;
        if (matches.Count == 0) return -1;
        var start = Math.Max(0, startOffset);
        for (var index = matches.Count - 1; index >= 0; index--)
        {
            if (matches[index].Index < start) return index;
        }
        wrapped = true;
        return matches.Count - 1;
    }
}

public sealed class MarkdownLiveEditorSearchResultEventArgs(string message, int currentIndex, int totalCount) : EventArgs
{
    public string Message { get; } = message;
    public int CurrentIndex { get; } = currentIndex;
    public int TotalCount { get; } = totalCount;
}
