using System;
using System.Collections.Generic;

namespace Vex.Modules.Workspace.Services;

public sealed record ContentChange(string Markdown, int Offset, int Length);

public sealed class DocumentHistory
{
    public const int MaxStates = 200;
    public const int MaxCoalesceChars = 32;
    private static readonly TimeSpan CoalesceWindow = TimeSpan.FromMilliseconds(650);

    public Func<string, (int Start, int Length)>? SelectionProbe { get; set; }

    private (string Markdown, int Start, int Length)? _pendingRestore;

    internal sealed record Snapshot(
        (string Markdown, (int Start, int Length)? Selection)[] States, int Index,
        DateTimeOffset LastRecord, (string Markdown, int Start, int Length)? Pending);

    internal Snapshot Capture(string markdown)
    {
        var pending = CaptureSelection(markdown) is { } selection
            ? (markdown, selection.Start, selection.Length) : _pendingRestore;
        return new([.. _states], _index, _lastRecordUtc, pending);
    }

    internal void Restore(Snapshot snapshot)
    {
        _states.Clear();
        _states.AddRange(snapshot.States);
        _index = snapshot.Index;
        _lastRecordUtc = snapshot.LastRecord;
        _pendingRestore = snapshot.Pending;
    }

    private readonly TimeProvider _clock;
    private readonly List<(string Markdown, (int Start, int Length)? Selection)> _states = [];
    private int _index;
    private DateTimeOffset _lastRecordUtc = DateTimeOffset.MinValue;

    public DocumentHistory(TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
    }

    public bool CanUndo => _index > 0;

    public bool CanRedo => _index < _states.Count - 1;

    public void Reset(string markdown)
    {
        _states.Clear();
        _states.Add((markdown, null));
        _index = 0;
        _lastRecordUtc = DateTimeOffset.MinValue;
        _pendingRestore = null;
    }

    public void Record(string markdown, bool coalesceWithPrevious = true)
    {
        var now = _clock.GetUtcNow();
        var selection = CaptureSelection(markdown);
        if (_states.Count == 0)
        {
            Reset(markdown);
            _states[0] = (markdown, selection);
            _lastRecordUtc = now;
            return;
        }
        var coalesce = coalesceWithPrevious
            && _index == _states.Count - 1
            && now - _lastRecordUtc <= CoalesceWindow
            && Math.Abs(markdown.Length - _states[^1].Markdown.Length) <= MaxCoalesceChars;
        if (coalesce)
        {
            _states[^1] = (markdown, selection);
            _lastRecordUtc = now;
            return;
        }
        if (_index < _states.Count - 1)
        {
            _states.RemoveRange(_index + 1, _states.Count - _index - 1);
        }
        _states.Add((markdown, selection));
        if (_states.Count > MaxStates)
        {
            _states.RemoveAt(0);
        }
        _index = _states.Count - 1;
        _lastRecordUtc = now;
    }

    public string? TryUndo()
    {
        if (!CanUndo)
        {
            return null;
        }
        _index--;
        _lastRecordUtc = DateTimeOffset.MinValue;
        return Activate(_states[_index]);
    }

    public string? TryRedo()
    {
        if (!CanRedo)
        {
            return null;
        }
        _index++;
        _lastRecordUtc = DateTimeOffset.MinValue;
        return Activate(_states[_index]);
    }

    public (string Markdown, int Start, int Length)? PeekPendingRestore() => _pendingRestore;

    public (string Markdown, int Start, int Length)? TakePendingRestore()
    {
        var pending = _pendingRestore;
        _pendingRestore = null;
        return pending;
    }

    private string Activate((string Markdown, (int Start, int Length)? Selection) entry)
    {
        _pendingRestore = entry.Selection is { } selection ? (entry.Markdown, selection.Start, selection.Length) : null;
        return entry.Markdown;
    }

    private (int Start, int Length)? CaptureSelection(string markdown)
    {
        var probe = SelectionProbe;
        if (probe is null)
        {
            return null;
        }
        (int Start, int Length) selection;
        try
        {
            selection = probe(markdown);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[DocumentHistory.Selection] {error.Message}", error);
            return null;
        }
        if (selection.Start < 0 || selection.Length < 0 || selection.Start > markdown.Length - selection.Length)
        {
            return null;
        }
        return selection;
    }

    public static ContentChange LocateChange(string before, string after)
    {
        var max = Math.Min(before.Length, after.Length);
        int start = 0;
        while (start < max && before[start] == after[start])
        {
            start++;
        }
        int endBefore = before.Length;
        int endAfter = after.Length;
        while (endBefore > start && endAfter > start && before[endBefore - 1] == after[endAfter - 1])
        {
            endBefore--;
            endAfter--;
        }
        return new ContentChange(after, start, endBefore - start);
    }
}
