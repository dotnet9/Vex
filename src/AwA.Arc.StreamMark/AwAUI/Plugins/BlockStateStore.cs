namespace StreamMark.AwAUI.Plugins;

/// <summary>
/// 块级界面状态（展开 / 折叠、换行、图表与源码切换、diff 模式等），按 (顶层块 key, 状态名) 保存。
/// 独立于视图：视图被虚拟化回收后再出现或重建时状态保留。只在界面线程访问。
/// </summary>
public sealed class BlockStateStore
{
    private readonly Dictionary<(int Key, string Name), object> _values = [];

    public T Get<T>(int blockKey, string name, T fallback) =>
        _values.TryGetValue((blockKey, name), out var value) && value is T typed ? typed : fallback;

    public void Set<T>(int blockKey, string name, T value) where T : notnull => _values[(blockKey, name)] = value;

    public void Clear()
    {
        foreach (var value in _values.Values)
        {
            if (value is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
        _values.Clear();
    }

    public void Remap(Func<int, int?> map)
    {
        if (_values.Count == 0)
        {
            return;
        }
        var moved = new Dictionary<(int Key, string Name), object>(_values.Count);
        foreach (var ((key, name), value) in _values)
        {
            if (map(key) is { } newKey)
            {
                moved[(newKey, name)] = value;
            }
            else if (value is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
        _values.Clear();
        foreach (var (entry, value) in moved)
        {
            _values[entry] = value;
        }
    }
}
