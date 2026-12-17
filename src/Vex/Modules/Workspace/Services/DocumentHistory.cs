using System;
using System.Collections.Generic;

namespace Vex.Modules.Workspace.Services;

public sealed record ContentChange(string Markdown, int Offset, int Length);

public sealed class DocumentHistory
{
    public const int MaxStates = 200;
    private static readonly TimeSpan CoalesceWindow = TimeSpan.FromMilliseconds(500);

    private readonly TimeProvider _clock;
    private readonly List<string> _states = [];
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
        _states.Add(markdown);
        _index = 0;
        _lastRecordUtc = DateTimeOffset.MinValue;
    }

    public void Record(string markdown, bool coalesceWithPrevious = true)
    {
        var now = _clock.GetUtcNow();
        if (_states.Count == 0)
        {
            Reset(markdown);
            _lastRecordUtc = now;
            return;
        }
        var coalesce = coalesceWithPrevious
            && _index == _states.Count - 1
            && now - _lastRecordUtc <= CoalesceWindow;
        if (coalesce)
        {
            _states[^1] = markdown;
            _lastRecordUtc = now;
            return;
        }
        if (_index < _states.Count - 1)
        {
            _states.RemoveRange(_index + 1, _states.Count - _index - 1);
        }
        _states.Add(markdown);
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
        return _states[_index];
    }

    public string? TryRedo()
    {
        if (!CanRedo)
        {
            return null;
        }
        _index++;
        _lastRecordUtc = DateTimeOffset.MinValue;
        return _states[_index];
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
