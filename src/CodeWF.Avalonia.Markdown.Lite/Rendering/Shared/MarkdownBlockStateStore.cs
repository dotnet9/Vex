namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

internal sealed class MarkdownBlockStateStore
{
	public const string CodeBlockFolded = "CodeBlock.Folded";
	public const string CodeBlockWrapped = "CodeBlock.Wrapped";
	public const string CodeBlockHighlight = "CodeBlock.Highlight";

	private readonly Dictionary<StateKey, object?> _states = [];

	public int Count => _states.Count;

	public bool TryGet<T>(int blockKey, string name, out T value)
	{
		if (_states.TryGetValue(new StateKey(blockKey, name), out var stored) && stored is T typed)
		{
			value = typed;
			return true;
		}

		value = default!;
		return false;
	}

	public void Set<T>(int blockKey, string name, T value) =>
		_states[new StateKey(blockKey, name)] = value;

		public T GetOrAdd<T>(int blockKey, string name, Func<T> factory) where T : class
	{
		var key = new StateKey(blockKey, name);
		if (_states.TryGetValue(key, out var stored) && stored is T existing)
		{
			return existing;
		}

		var created = factory();
		_states[key] = created;
		return created;
	}

	public bool Remove(int blockKey, string name) => _states.Remove(new StateKey(blockKey, name));

		public void RemoveBlock(int blockKey)
	{
		var keys = _states.Keys.Where(key => key.BlockKey == blockKey).ToArray();
		foreach (var key in keys)
		{
			_states.Remove(key);
		}
	}

	public void Clear() => _states.Clear();

		public void Remap(Func<int, int?> map)
	{
		if (_states.Count == 0)
		{
			return;
		}

		var remapped = new Dictionary<StateKey, object?>(_states.Count);
		foreach (var (key, value) in _states)
		{
			if (map(key.BlockKey) is not { } newOffset)
			{
				continue;
			}

			remapped.TryAdd(new StateKey(newOffset, key.Name), value);
		}

		_states.Clear();
		foreach (var (key, value) in remapped)
		{
			_states[key] = value;
		}
	}

	private readonly record struct StateKey(int BlockKey, string Name);
}
