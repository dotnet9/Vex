namespace Vex.Modules.Workspace.Services;

/// <summary>
/// 阅读视图查找替换的当前项账本：以 markdown 源文本命中列表为唯一事实，
/// 计数、当前项、替换目标都按源文本坐标推进；显示层只负责把当前序号映射为高亮。
/// </summary>
public sealed class PreviewSearchCursor
{
    private IReadOnlyList<(int Start, int Length)> _matches = [];
    private int _index = -1;

    public int Count => _matches.Count;

    /// <summary>当前命中序号（0 基），-1 表示尚未定位。</summary>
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

    /// <summary>替换目标：有当前项替换当前项，否则替换第一个命中（即“替换下一个”）。</summary>
    public (int Start, int Length) TargetOrFirst()
    {
        if (_matches.Count == 0) return default;
        return HasCurrent ? _matches[_index] : _matches[0];
    }

    /// <summary>
    /// 替换完成后重置账本：跳过落在替换文本内的命中（防“替换串包含搜索串”原地反复替换），
    /// 当前项指向替换区之后的第一个命中。
    /// </summary>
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
