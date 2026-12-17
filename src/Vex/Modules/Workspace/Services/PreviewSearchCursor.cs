namespace Vex.Modules.Workspace.Services;

public sealed class PreviewSearchCursor
{
    private IReadOnlyList<(int Start, int Length)> _matches = [];
    private int _index = -1;

    public int Count => _matches.Count;

        public int CurrentIndex => _index;

    public bool HasCurrent => _index >= 0 && _index < _matches.Count;

    public (int Start, int Length) Current => HasCurrent ? _matches[_index] : default;

    public void Reset(IReadOnlyList<(int Start, int Length)> matches, int index = -1)
    {
        _matches = matches;
        _index = index >= 0 && index < matches.Count ? index : -1;
    }

    public bool MoveNext() => Step(1);

    public bool MovePrevious() => Step(-1);

    private bool Step(int direction)
    {
        if (_matches.Count == 0)
        {
            _index = -1;
            return false;
        }

        _index = _index < 0
            ? (direction > 0 ? 0 : _matches.Count - 1)
            : (_index + direction + _matches.Count) % _matches.Count;
        return true;
    }

        public (int Start, int Length) TargetOrFirst()
    {
        if (_matches.Count == 0) return default;
        return HasCurrent ? _matches[_index] : _matches[0];
    }

        public void AdvanceAfterReplace(
        int replacedStart,
        int replacementLength,
        IReadOnlyList<(int Start, int Length)> newMatches)
    {
        _matches = newMatches;
        var boundary = replacedStart + replacementLength;
        _index = -1;
        for (var i = 0; i < newMatches.Count; i++)
        {
            if (newMatches[i].Start >= boundary)
            {
                _index = i;
                break;
            }
        }
    }
}
