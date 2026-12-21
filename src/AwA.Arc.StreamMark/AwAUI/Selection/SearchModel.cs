namespace StreamMark.AwAUI.Selection;

public sealed class SearchModel
{
    private readonly ISelectionHost _host;
    private readonly List<(TextPoint Start, TextPoint End)> _matches = [];

    internal SearchModel(ISelectionHost host) => _host = host;

    public string Query { get; private set; } = "";
    public bool MatchCase { get; private set; }
    public IReadOnlyList<(TextPoint Start, TextPoint End)> Matches => _matches;
    public int Count => _matches.Count;
    public int CurrentIndex { get; private set; } = -1;
    public event Action? Changed;

    public int Find(string query, bool matchCase = false)
    {
        Query = query;
        MatchCase = matchCase;
        _matches.Clear();
        if (!string.IsNullOrEmpty(query))
        {
            var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var transcript = _host as Transcript.TranscriptPanel;
            var segScratch = new List<BlockText.Segment>(8);
            for (var entry = 0; entry < _host.EntryCount; entry++)
            {
                if (transcript is not null && !transcript.MightContainForSearch(entry, query, comparison))
                {
                    continue;
                }
                if (_host.GetSnapshot(entry) is not { } snapshot)
                {
                    continue;
                }
                foreach (var block in snapshot.Blocks)
                {
                    segScratch.Clear();
                    BlockText.CollectInto(block, segScratch, _host.Plugins);
                    for (var s = 0; s < segScratch.Count; s++)
                    {
                        var text = segScratch[s].Content?.Text ?? segScratch[s].Raw ?? "";
                        for (var i = text.IndexOf(query, comparison); i >= 0; i = text.IndexOf(query, i + query.Length, comparison))
                        {
                            _matches.Add((new TextPoint(entry, block.Key, s, i), new TextPoint(entry, block.Key, s, i + query.Length)));
                        }
                    }
                }
            }
        }
        CurrentIndex = _matches.Count > 0 ? 0 : -1;
        Publish();
        return _matches.Count;
    }

    public void Next() => MoveTo(_matches.Count == 0 ? -1 : (CurrentIndex + 1) % _matches.Count);
    public void Previous() => MoveTo(_matches.Count == 0 ? -1 : (CurrentIndex - 1 + _matches.Count) % _matches.Count);

    public void MoveTo(int index)
    {
        if (index < 0 || index >= _matches.Count) return;
        CurrentIndex = index;
        _host.Selection.SetCurrentHighlight(CurrentIndex);
        Changed?.Invoke();
        _host.ScrollToPoint(_matches[index].Start);
    }

    public void Clear()
    {
        Query = "";
        _matches.Clear();
        CurrentIndex = -1;
        _host.Selection.ClearHighlights();
        Changed?.Invoke();
    }

    private void Publish()
    {
        if (_matches.Count == 0) _host.Selection.ClearHighlights();
        else _host.Selection.SetHighlights(_matches, CurrentIndex);
        Changed?.Invoke();
    }

    internal static bool RawMarkdownMightContain(ReadOnlySpan<char> raw, ReadOnlySpan<char> query, StringComparison comparison)
    {
        if (query.IsEmpty) return true;
        if (raw.IsEmpty) return false;
        if (raw.IndexOf(query, comparison) >= 0) return true;
        if (raw.IndexOf('&') >= 0) return true;
        var hasNonAscii = false;
        for (var i = 0; i < query.Length; i++)
        {
            if (query[i] > 0x7F) { hasNonAscii = true; break; }
        }
        if (hasNonAscii && raw.IndexOf(':') >= 0) return true;
        var first = query[0];
        if (char.IsWhiteSpace(first)) return true;
        var ignoreCase = comparison == StringComparison.OrdinalIgnoreCase;
        var firstLower = ignoreCase ? char.ToLowerInvariant(first) : first;
        var firstUpper = ignoreCase ? char.ToUpperInvariant(first) : first;
        var pos = 0;
        while (pos < raw.Length)
        {
            var found = ignoreCase && firstLower != firstUpper
                ? raw[pos..].IndexOfAny(firstLower, firstUpper)
                : raw[pos..].IndexOf(first);
            if (found < 0) return false;
            var start = pos + found;
            if (MatchesSkippingMarkup(raw, start, query, ignoreCase)) return true;
            pos = start + 1;
        }
        return false;
    }

    private static bool MatchesSkippingMarkup(ReadOnlySpan<char> raw, int rawPos, ReadOnlySpan<char> query, bool ignoreCase)
    {
        var r = rawPos;
        var q = 0;
        while (q < query.Length)
        {
            if (r >= raw.Length) return false;
            var qc = query[q];
            var rc = raw[r];
            if (CharsMatch(rc, qc, ignoreCase)) { r++; q++; continue; }
            if (char.IsWhiteSpace(qc) && char.IsWhiteSpace(rc))
            {
                while (r < raw.Length && char.IsWhiteSpace(raw[r])) r++;
                q++;
                continue;
            }
            if (rc is '*' or '_' or '~' or '`' or '\\' or '[' or ']' or '$') { r++; continue; }
            if (rc == '<')
            {
                var close = raw[r..].IndexOf('>');
                if (close > 0 && close <= 128) { r += close + 1; continue; }
            }
            if (rc == '(' && r > 0 && raw[r - 1] == ']')
            {
                var close = raw[r..].IndexOf(')');
                if (close > 0 && close <= 512) { r += close + 1; continue; }
            }
            return false;
        }
        return true;
    }

    private static bool CharsMatch(char a, char b, bool ignoreCase) =>
        a == b || (ignoreCase && char.ToUpperInvariant(a) == char.ToUpperInvariant(b));
}
