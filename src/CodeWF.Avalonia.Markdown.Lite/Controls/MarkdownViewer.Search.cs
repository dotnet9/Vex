using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Media;
using global::Avalonia.Media.Immutable;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Search;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

public partial class MarkdownViewer
{
    public static readonly StyledProperty<IBrush?> SearchHighlightBrushProperty = AvaloniaProperty.Register<MarkdownViewer, IBrush?>(
        nameof(SearchHighlightBrush), new ImmutableSolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xD5, 0x4F)));
    public static readonly StyledProperty<IBrush?> SearchCurrentBrushProperty = AvaloniaProperty.Register<MarkdownViewer, IBrush?>(
        nameof(SearchCurrentBrush), new ImmutableSolidColorBrush(Color.FromArgb(0xAA, 0xFF, 0x98, 0x00)));
    public IBrush? SearchHighlightBrush { get => GetValue(SearchHighlightBrushProperty); set => SetValue(SearchHighlightBrushProperty, value); }
    public IBrush? SearchCurrentBrush { get => GetValue(SearchCurrentBrushProperty); set => SetValue(SearchCurrentBrushProperty, value); }
    public event EventHandler? SearchChanged;

    private string? _searchText;
    private bool _searchCaseSensitive;
    private bool _searchWholeWord;
    private bool _searchUseRegex;
    private readonly List<SearchMatch> _searchMatches = [];
    private int _searchCurrentIndex = -1;
    private readonly List<SearchRunEdit> _searchModified = [];
    private readonly HashSet<SelectableTextBlock> _searchPainted = [];
    private readonly HashSet<Control> _searchFormulaControls = [];
    private readonly Dictionary<SelectableTextBlock, string> _searchPlainBlocks = [];
    private bool _searchPaintQueued;
    public int MatchCount => _searchMatches.Count;
    public int CurrentMatchIndex => _searchCurrentIndex;

        public int Find(string searchText, bool caseSensitive = false, bool wholeWord = false) =>
        Find(searchText, caseSensitive, wholeWord, useRegex: false);

    public int Find(string searchText, bool caseSensitive, bool wholeWord, bool useRegex)
    {
        if (string.IsNullOrWhiteSpace(searchText)) { ClearSearch(); return 0; }
        _searchText = searchText; _searchCaseSensitive = caseSensitive; _searchWholeWord = wholeWord; _searchUseRegex = useRegex;
        LayoutUpdated -= OnSearchLayoutUpdated; LayoutUpdated += OnSearchLayoutUpdated;
        ReapplySearch(); SearchChanged?.Invoke(this, EventArgs.Empty);
        return MatchCount;
    }
    public bool FindNext() => MoveSearchMatch(1);
    public bool FindPrevious() => MoveSearchMatch(-1);
    public bool SelectSearchMatch(int index)
    {
        if (index < 0 || index >= MatchCount) return false;
        _searchCurrentIndex = index;
        ScrollToBlock(_searchMatches[index].BlockIndex);
        PaintRealizedSearch(); ApplyCurrentMatchBrush(); SearchChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
    public void ClearSearch()
    {
        LayoutUpdated -= OnSearchLayoutUpdated;
        RestoreSearchInlines(); _searchText = null; _searchMatches.Clear(); _searchCurrentIndex = -1;
        SearchChanged?.Invoke(this, EventArgs.Empty);
    }
    private void ReapplySearchIfActive()
    {
        if (_searchText is null) return;
        ReapplySearch(); SearchChanged?.Invoke(this, EventArgs.Empty);
    }
    private bool MoveSearchMatch(int direction)
    {
        if (MatchCount == 0) return false;
        _searchCurrentIndex = _searchCurrentIndex < 0 ? direction > 0 ? 0 : MatchCount - 1
            : (_searchCurrentIndex + direction + MatchCount) % MatchCount;
        ScrollToBlock(_searchMatches[_searchCurrentIndex].BlockIndex);
        PaintRealizedSearch(); ApplyCurrentMatchBrush(); SearchChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
    private void ReapplySearch()
    {
        RestoreSearchInlines(); _searchMatches.Clear(); _searchCurrentIndex = -1;
        if (_searchText is null) return;
        for (var i = 0; i < _renderedModel.Blocks.Count; i++)
            foreach (var match in MarkdownTextSearch.FindAll(
                _renderedModel.Blocks[i].PlainText, _searchText!,
                _searchCaseSensitive, _searchWholeWord, _searchUseRegex, out _, out _))
                _searchMatches.Add(new SearchMatch(i, match.Index, match.Length));
        PaintRealizedSearch();
    }
    private void OnSearchLayoutUpdated(object? sender, EventArgs e)
    {
        if (_searchPaintQueued || _searchText is null) return;
        _searchPaintQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _searchPaintQueued = false;
            if (_searchText is not null) PaintRealizedSearch();
        }, DispatcherPriority.Background);
    }
    private void PaintRealizedSearch()
    {
        if (_searchText is null) return;

        foreach (var text in _searchPainted.Where(text => TopLevel.GetTopLevel(text) is null).ToArray()) RestoreSearchInlines(text);
        foreach (var formula in _searchFormulaControls.Where(formula => TopLevel.GetTopLevel(formula) is null).ToArray()) RestoreFormulaSearch(formula);
        var current = _searchCurrentIndex >= 0 && _searchCurrentIndex < _searchMatches.Count
            ? _searchMatches[_searchCurrentIndex]
            : null;
        for (var i = 0; i < _renderedBlocks.Count; i++)
        {
            if (!IsBlockRealized(i)) continue;
            var matches = _searchMatches.Where(match => match.BlockIndex == i).ToArray();
            if (matches.Length == 0) continue;
            PaintBlockSearch(_renderedBlocks[i].Control, _renderedModel.Blocks[i].PlainText, matches, current);
        }
        ApplyCurrentMatchBrush();
    }

    private void PaintBlockSearch(Control root, string blockText, SearchMatch[] matches, SearchMatch? current)
    {
        var cursor = 0;
        foreach (var visual in EnumerateSearchVisuals(root))
        {
            switch (visual)
            {
                case MarkdownTextSegmentView segment when segment.PlainText.Length > 0:
                    if (LocateUnitText(blockText, segment.PlainText, ref cursor) is not { } range) break;
                    PaintSegmentSearch(segment, range.Start, range.Length, matches, current);
                    break;

                case SelectableTextBlock text when text.Tag as string != "CodeLineNumbers":
                    PaintSelectableSearch(text, blockText, matches, ref cursor);
                    break;

                case Control control when MarkdownFormulaState.GetText(control) is { Length: > 0 } formulaText:
                    if (blockText.IndexOf(formulaText, cursor, StringComparison.Ordinal) is { } formulaStart and >= 0)
                    {
                        cursor = formulaStart + formulaText.Length;
                        foreach (var match in matches.Where(match => Overlaps(match, formulaStart, formulaText.Length)))
                        {
                            match.FormulaControls.Add(control);
                            _searchFormulaControls.Add(control);
                        }
                    }
                    break;
            }
        }
    }

    private static IEnumerable<Control> EnumerateSearchVisuals(Control root)
    {
        if (root is MarkdownTextSegmentView) { yield return root; yield break; }
        yield return root;
        foreach (var child in root.GetVisualChildren())
        {
            if (child is not Control control) continue;
            if (child is MarkdownTextSegmentView) { yield return control; continue; }
            foreach (var descendant in EnumerateSearchVisuals(control)) yield return descendant;
        }
    }

    private static (int Start, int Length)? LocateUnitText(string blockText, string text, ref int cursor)
    {
        var search = Math.Clamp(cursor, 0, blockText.Length);
        var start = blockText.IndexOf(text, search, StringComparison.Ordinal);
        if (start < 0)
        {
            var trimmed = text.TrimEnd();
            if (trimmed.Length > 0 && trimmed.Length < text.Length)
            {
                start = blockText.IndexOf(trimmed, search, StringComparison.Ordinal);
                if (start >= 0) text = trimmed;
            }
        }
        if (start < 0) return null;
        cursor = start + text.Length;
        return (start, text.Length);
    }

    private void PaintSegmentSearch(
        MarkdownTextSegmentView segment, int rangeStart, int rangeLength, SearchMatch[] matches, SearchMatch? current)
    {
        if (segment is not IMarkdownSearchHighlightVisual visual) return;
        var entries = new List<(int Start, int Length, IBrush Brush)>();
        var rangeEnd = rangeStart + rangeLength;
        foreach (var match in matches)
        {
            var localStart = Math.Max(match.Offset, rangeStart) - rangeStart;
            var localEnd = Math.Min(match.Offset + match.Length, rangeEnd) - rangeStart;
            if (localEnd <= localStart) continue;
            entries.Add((localStart, localEnd - localStart,
                ReferenceEquals(match, current) ? SearchCurrentBrush! : SearchHighlightBrush!));
        }
        visual.ApplySearchHighlights(entries);
    }

    private void PaintSelectableSearch(SelectableTextBlock text, string blockText, SearchMatch[] matches, ref int cursor)
    {
        if (_searchPainted.Contains(text)) return;
        var located = MarkdownTextProjections.LocateRuns(text, blockText, cursor, out var newCursor);
        if (located.Count == 0) return;
        cursor = newCursor;
        var painted = false;
        foreach (var locatedRun in located)
        {
            var intersecting = matches.Where(match => Overlaps(match, locatedRun.GlobalStart, locatedRun.Length)).ToArray();
            if (locatedRun.FormulaControl is { } formula)
            {
                foreach (var match in intersecting)
                {
                    match.FormulaControls.Add(formula);
                    _searchFormulaControls.Add(formula);
                }
                continue;
            }

            if (intersecting.Length == 0) continue;
            var run = locatedRun.Run;
            if (run is null && locatedRun.Owner is not null && !_searchPlainBlocks.ContainsKey(locatedRun.Owner))
            {
                _searchPlainBlocks[locatedRun.Owner] = locatedRun.Owner.Text ?? string.Empty;
                locatedRun.Owner.Text = null;
                run = new Run(_searchPlainBlocks[locatedRun.Owner]);
                locatedRun.Owner.Inlines = new InlineCollection { run };
            }
            if (run is null) continue;
            PaintRun(locatedRun.Owner!, run, locatedRun.GlobalStart, intersecting);
            painted = true;
        }
        if (painted) _searchPainted.Add(text);
    }

    private static bool Overlaps(SearchMatch match, int start, int length) =>
        match.Offset < start + length && match.Offset + match.Length > start;
    private void PaintRun(SelectableTextBlock owner, Run source, int runStart, SearchMatch[] matches)
    {
        if (source.Text is not { Length: > 0 } text) return;
        var overlapping = matches.Where(match => Overlaps(match, runStart, text.Length)).ToArray();
        if (overlapping.Length == 0) return;
        var inserted = new List<Run>();
        var position = 0;
        foreach (var match in overlapping)
        {
            var start = Math.Max(0, match.Offset - runStart);
            var end = Math.Min(text.Length, match.Offset + match.Length - runStart);
            if (start > position) inserted.Add(CopyRun(source, text[position..start]));
            var marked = CopyRun(source, text[start..end]);
            inserted.Add(marked); match.Runs.Add(marked); position = end;
        }
        if (position < text.Length) inserted.Add(CopyRun(source, text[position..]));
        var inlines = owner.Inlines!;
        var collection = FindInlineCollection(inlines, source);
        var index = collection.IndexOf(source);
        source.Text = string.Empty;
        for (var n = 0; n < inserted.Count; n++) collection.Insert(index + 1 + n, inserted[n]);
        _searchModified.Add(new SearchRunEdit(owner, collection, source, text, inserted));
    }
    private static InlineCollection FindInlineCollection(InlineCollection inlines, Run target)
    {
        foreach (var inline in inlines)
        {
            if (inline == target) return inlines;
            if (inline is Span span && span.Inlines.Contains(target)) return FindInlineCollection(span.Inlines, target);
        }
        return inlines;
    }
    private static Run CopyRun(Run source, string text) => new(text)
    {
        FontFamily = source.FontFamily, FontSize = source.FontSize, FontStyle = source.FontStyle,
        FontWeight = source.FontWeight, FontStretch = source.FontStretch, Foreground = source.Foreground,
        Background = source.Background, BaselineAlignment = source.BaselineAlignment, TextDecorations = source.TextDecorations
    };
    private void ApplyCurrentMatchBrush()
    {
        foreach (var formula in _searchFormulaControls) MarkdownFormulaState.SetSearchBrush(formula, null);
        for (var i = 0; i < _searchMatches.Count; i++)
        {
            foreach (var run in _searchMatches[i].Runs) run.Background = i == _searchCurrentIndex ? SearchCurrentBrush : SearchHighlightBrush;
            foreach (var formula in _searchMatches[i].FormulaControls) MarkdownFormulaState.SetSearchBrush(formula, SearchHighlightBrush);
        }
        if (_searchCurrentIndex >= 0 && _searchCurrentIndex < _searchMatches.Count)
        {
            foreach (var formula in _searchMatches[_searchCurrentIndex].FormulaControls)
                MarkdownFormulaState.SetSearchBrush(formula, SearchCurrentBrush);
        }
    }
    private void RestoreSearchInlines(SelectableTextBlock? owner = null)
    {
        foreach (var edit in _searchModified.Where(edit => owner is null || edit.Owner == owner).ToArray())
        {
            foreach (var run in edit.Inserted) edit.Collection.Remove(run);
            edit.Source.Text = edit.OriginalText;
            foreach (var match in _searchMatches) match.Runs.RemoveAll(edit.Inserted.Contains);
            _searchModified.Remove(edit);
        }
        foreach (var (text, plain) in _searchPlainBlocks.Where(pair => owner is null || pair.Key == owner).ToArray())
        {
            text.Inlines = null; text.Text = plain; _searchPlainBlocks.Remove(text);
        }
        RestoreFormulaSearch(owner);
        if (owner is null)
        {
            
            foreach (var block in _renderedBlocks)
            {
                if (block.Control is IMarkdownSearchHighlightVisual selfHighlight) selfHighlight.ApplySearchHighlights([]);
                else if (block.Control.GetVisualDescendants().OfType<IMarkdownSearchHighlightVisual>().FirstOrDefault() is { } childHighlight) childHighlight.ApplySearchHighlights([]);
            }
        }
        if (owner is null) _searchPainted.Clear(); else _searchPainted.Remove(owner);
    }
    private void RestoreFormulaSearch(Control? owner = null)
    {
        foreach (var formula in _searchFormulaControls.Where(formula => owner is null || formula == owner).ToArray())
        {
            MarkdownFormulaState.SetSearchBrush(formula, null);
            foreach (var match in _searchMatches) match.FormulaControls.Remove(formula);
            _searchFormulaControls.Remove(formula);
        }
    }
    private sealed record SearchRunEdit(SelectableTextBlock Owner, InlineCollection Collection, Run Source, string OriginalText, List<Run> Inserted);
    private sealed record SearchMatch(int BlockIndex, int Offset, int Length)
    {
        public List<Run> Runs { get; } = [];
        public HashSet<Control> FormulaControls { get; } = [];
    }

    internal int RenderedBlockCountForTest => _renderedModel.Blocks.Count;
    internal bool IsBlockRealizedForTest(int index) => IsBlockRealized(index);
    internal string? GetBlockPlainTextForTest(int index) =>
        index >= 0 && index < _renderedModel.Blocks.Count ? _renderedModel.Blocks[index].PlainText : null;
}
