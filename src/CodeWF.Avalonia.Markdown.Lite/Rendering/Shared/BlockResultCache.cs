namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public sealed class BlockResultCache<TKey, TValue> where TKey : notnull
{
	private readonly int _capacity;
	private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> _items;
	private readonly LinkedList<KeyValuePair<TKey, TValue>> _order = new();
	private readonly object _lock = new();

	public BlockResultCache(int capacity = 64)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
		_capacity = capacity;
		_items = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>(capacity);
	}

	public int Count
	{
		get
		{
			lock (_lock)
			{
				return _items.Count;
			}
		}
	}

		public bool TryGet(TKey key, out TValue value)
	{
		lock (_lock)
		{
			if (_items.TryGetValue(key, out var node))
			{
				_order.Remove(node);
				_order.AddLast(node);
				value = node.Value.Value;
				return true;
			}
		}
		value = default!;
		return false;
	}

		public void Set(TKey key, TValue value)
	{
		lock (_lock)
		{
			if (_items.TryGetValue(key, out var node))
			{
				node.Value = new KeyValuePair<TKey, TValue>(key, value);
				_order.Remove(node);
				_order.AddLast(node);
				return;
			}
			var fresh = new LinkedListNode<KeyValuePair<TKey, TValue>>(new KeyValuePair<TKey, TValue>(key, value));
			if (_items.Count >= _capacity)
			{
				var oldest = _order.First!;
				_items.Remove(oldest.Value.Key);
				_order.RemoveFirst();
			}
			_items.Add(key, fresh);
			_order.AddLast(fresh);
		}
	}
}
