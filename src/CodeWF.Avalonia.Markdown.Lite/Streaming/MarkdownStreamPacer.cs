using System.Globalization;
using System.Text;

namespace CodeWF.Avalonia.Markdown.Streaming;

public sealed class MarkdownStreamPacer
{
		public enum PacingPreset
	{
		Responsive,
		Balanced,
		Smooth,
	}

	private const double MaxLagMilliseconds = 400;
	private const int BypassThreshold = 4096;
	private const double FinishDrainMilliseconds = 350;

		public const int RevealHistoryCapacity = 256;

	private readonly double _targetLagMilliseconds;
	private readonly Queue<PacedChunk> _backlog = new();

	
	private readonly RevealBatch[] _revealHistory = new RevealBatch[RevealHistoryCapacity];
	private int _revealWritten;
	private int _revealedLength;
	
	private double? _arrivalRate;
	private TimeSpan _lastPushAt;
	private TimeSpan _lastTickAt;
	private double _carry;
	private bool _hasPushed;
	private bool _hasTicked;
	private bool _finished;
	private bool _bypass;
	private int _backlogChars;

	private sealed class PacedChunk
	{
		public string Text = string.Empty;
		public TimeSpan ArrivedAt;
	}

		private readonly record struct RevealBatch(int StartOffset, int EndOffset, TimeSpan RevealedAt);

		public MarkdownStreamPacer(PacingPreset preset = PacingPreset.Balanced)
		: this(TimeSpan.FromMilliseconds(preset switch
		{
			PacingPreset.Responsive => 40,
			PacingPreset.Smooth => 200,
			_ => 120,
		}))
	{
	}

		public MarkdownStreamPacer(TimeSpan targetLag)
	{
		if (targetLag <= TimeSpan.Zero)
		{
			throw new ArgumentOutOfRangeException(nameof(targetLag));
		}

		_targetLagMilliseconds = targetLag.TotalMilliseconds;
	}

		public int BacklogLength => _backlogChars;

		public bool IsFinished => _finished;

		public bool IsDrained => _backlogChars == 0;

		public int RevealedLength => _revealedLength;

		public int EarliestRevealedOffset
	{
		get
		{
			if (_revealWritten == 0)
			{
				return _revealedLength;
			}

			var start = _revealWritten >= RevealHistoryCapacity ? _revealWritten % RevealHistoryCapacity : 0;
			return _revealHistory[start].StartOffset;
		}
	}

		public bool TryGetRevealTime(int offset, out TimeSpan revealedAt)
	{
		revealedAt = default;
		if (_revealWritten == 0 || offset < 0 || offset < EarliestRevealedOffset || offset >= _revealedLength)
		{
			return false;
		}

		
		var count = Math.Min(_revealWritten, RevealHistoryCapacity);
		var start = _revealWritten >= RevealHistoryCapacity ? _revealWritten % RevealHistoryCapacity : 0;
		for (var i = 0; i < count; i++)
		{
			var batch = _revealHistory[(start + i) % RevealHistoryCapacity];
			if (batch.EndOffset > offset)
			{
				revealedAt = batch.RevealedAt;
				return true;
			}
		}

		return false;
	}

		private void ClearRevealHistory()
	{
		Array.Clear(_revealHistory);
		_revealWritten = 0;
		_revealedLength = 0;
	}

		private void RecordReveal(int length, TimeSpan now)
	{
		if (length <= 0)
		{
			return;
		}

		_revealHistory[_revealWritten % RevealHistoryCapacity] =
			new RevealBatch(_revealedLength, _revealedLength + length, now);
		_revealedLength += length;
		_revealWritten++;
	}

		public void Push(string text, TimeSpan now)
	{
		ArgumentNullException.ThrowIfNull(text);
		if (text.Length == 0 || _finished)
		{
			return;
		}

		if (_hasPushed)
		{
			var delta = (now - _lastPushAt).TotalMilliseconds;
			if (delta > 0)
			{
				var rate = text.Length / delta;
				_arrivalRate = _arrivalRate is { } current ? current * 0.8 + rate * 0.2 : rate;
			}
		}
		else
		{
			
			_hasPushed = true;
		}

		_lastPushAt = now;
		_backlog.Enqueue(new PacedChunk { Text = text, ArrivedAt = now });
		_backlogChars += text.Length;
		if (_backlogChars > BypassThreshold)
		{
			_bypass = true;
		}
	}

		public string Tick(TimeSpan now)
	{
		var delta = _hasTicked ? (now - _lastTickAt).TotalMilliseconds : 0;
		if (delta < 0)
		{
			delta = 0;
		}

		_lastTickAt = now;
		_hasTicked = true;
		if (_backlogChars == 0)
		{
			_carry = 0;
			_bypass = false;
			return string.Empty;
		}

		var rate = _arrivalRate ?? 0;
		var lagRate = _backlogChars / _targetLagMilliseconds;
		if (lagRate > rate)
		{
			rate = lagRate;
		}

		if (_finished)
		{
			
			var drainRate = _backlogChars / FinishDrainMilliseconds;
			if (drainRate > rate)
			{
				rate = drainRate;
			}
		}

		_carry += rate * delta;
		if (_bypass)
		{
			_carry = _backlogChars;
		}

		
		var lagCutoff = now - TimeSpan.FromMilliseconds(MaxLagMilliseconds);
		var forced = 0;
		foreach (var chunk in _backlog)
		{
			if (chunk.ArrivedAt >= lagCutoff)
			{
				break;
			}

			forced += chunk.Text.Length;
		}

		if (forced > _carry)
		{
			_carry = forced;
		}

		var released = Release(Math.Min(_carry, _backlogChars));
		_carry = Math.Max(0, _carry - released.Length);
		if (_backlogChars == 0)
		{
			_carry = 0;
			_bypass = false;
		}

		RecordReveal(released.Length, now);

		return released;
	}

		public void Finish() => _finished = true;

		public void Reset()
	{
		_backlog.Clear();
		_backlogChars = 0;
		_arrivalRate = null;
		_carry = 0;
		_hasPushed = false;
		_finished = false;
		_bypass = false;
		ClearRevealHistory();
	}

		private string Release(double targetChars)
	{
		var quota = (int)targetChars;
		if (quota <= 0)
		{
			return string.Empty;
		}

		var builder = new StringBuilder();
		var taken = 0;
		while (taken < quota && _backlog.Count > 0)
		{
			var chunk = _backlog.Peek();
			var take = GraphemeLength(chunk.Text, quota - taken);
			builder.Append(chunk.Text, 0, take);
			taken += take;
			_backlogChars -= take;
			if (take >= chunk.Text.Length)
			{
				_backlog.Dequeue();
			}
			else
			{
				chunk.Text = chunk.Text[take..];
			}
		}

		return builder.ToString();
	}

		private static int GraphemeLength(string text, int maxChars)
	{
		var index = 0;
		var clusters = 0;
		while (index < text.Length && clusters < maxChars)
		{
			index += StringInfo.GetNextTextElementLength(text.AsSpan(index));
			clusters++;
		}

		return index;
	}
}
