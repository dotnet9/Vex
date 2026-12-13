using CodeWF.Avalonia.Markdown.Shared.Rendering;

namespace CodeWF.Avalonia.Markdown.Rendering;

public sealed record MarkdownTextSnapshot(int Version, string Text)
{
	public static MarkdownTextSnapshot Empty { get; } = new(0, string.Empty);
}

public sealed record MarkdownParseResult(
	MarkdownTextSnapshot Snapshot,
	MarkdownDocumentModel Model,
	MarkdownTextSpan DirtySpan,
	bool DirtySpanValid,
	TimeSpan Duration,
	bool IsFirstParse);

public sealed class MarkdownRenderScheduler
{
	private readonly Func<string, MarkdownDocumentModel> _parse;
	private readonly TimeSpan _coalesceWindow;
	private readonly SynchronizationContext? _synchronizationContext;

	private readonly object _gate = new();
	private string _text = string.Empty;
	private int _version;
	private MarkdownTextSpan _dirtySpan;
	private bool _hasDirtySpan;
	private int _parsedVersion = -1;
	private bool _isParsing;
	private bool _reparseRequested;
	private bool _isCoalescing;
	private CancellationTokenSource? _coalesceCts;

	public MarkdownRenderScheduler(
		Func<string, MarkdownDocumentModel> parse,
		TimeSpan? coalesceWindow = null)
	{
		_parse = parse ?? throw new ArgumentNullException(nameof(parse));
		_coalesceWindow = coalesceWindow ?? TimeSpan.FromMilliseconds(70);
		_synchronizationContext = SynchronizationContext.Current;
	}

		public MarkdownTextSnapshot Current => new(_version, _text);

		public int ParsedVersion => _parsedVersion;

		public event EventHandler<MarkdownParseResult>? Completed;

		public event EventHandler<Exception>? Failed;

		public void Queue(string? markdown)
	{
		var newText = markdown ?? string.Empty;
		MarkdownTextSpan span;
		lock (_gate)
		{
			if (string.Equals(newText, _text, StringComparison.Ordinal))
			{
				return;
			}

			span = CalculateDirtySpan(_text, newText);
			_text = newText;
			_version++;
			_dirtySpan = _hasDirtySpan ? Union(_dirtySpan, span) : span;
			_hasDirtySpan = true;
			_isCoalescing = true;
		}

		RestartCoalesceWindow();
	}

		public void Cancel()
	{
		lock (_gate)
		{
			_coalesceCts?.Cancel();
			_coalesceCts = null;
			_isCoalescing = false;
			_reparseRequested = false;
		}
	}

		public MarkdownDocumentModel ParseNow(string? markdown, out TimeSpan duration)
	{
		var start = System.Diagnostics.Stopwatch.GetTimestamp();
		var model = _parse(markdown ?? string.Empty);
		duration = System.Diagnostics.Stopwatch.GetElapsedTime(start);
		if (markdown is not null)
		{
			lock (_gate)
			{
				_text = markdown;
				_version++;
				_parsedVersion = _version;
				_hasDirtySpan = false;
			}
		}

		return model;
	}

		public static MarkdownTextSpan CalculateDirtySpan(string? oldText, string? newText)
	{
		var oldValue = oldText ?? string.Empty;
		var newValue = newText ?? string.Empty;
		if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
		{
			return new MarkdownTextSpan(0, 0);
		}

		var prefix = 0;
		var minLength = Math.Min(oldValue.Length, newValue.Length);
		while (prefix < minLength && oldValue[prefix] == newValue[prefix])
		{
			prefix++;
		}

		var suffix = 0;
		while (suffix < oldValue.Length - prefix
			   && suffix < newValue.Length - prefix
			   && oldValue[oldValue.Length - suffix - 1] == newValue[newValue.Length - suffix - 1])
		{
			suffix++;
		}

		var end = newValue.Length - suffix;
		return new MarkdownTextSpan(prefix, Math.Max(prefix, end));
	}

	private void RestartCoalesceWindow()
	{
		CancellationTokenSource cts;
		lock (_gate)
		{
			_coalesceCts?.Cancel();
			_coalesceCts?.Dispose();
			cts = new CancellationTokenSource();
			_coalesceCts = cts;
		}

		_ = CoalesceAsync(cts);
	}

	private async Task CoalesceAsync(CancellationTokenSource cts)
	{
		try
		{
			if (_coalesceWindow > TimeSpan.Zero)
			{
				await Task.Delay(_coalesceWindow, cts.Token).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException ex)
		{
			return;
		}
		finally
		{
			lock (_gate)
			{
				if (ReferenceEquals(_coalesceCts, cts))
				{
					_coalesceCts = null;
					_isCoalescing = false;
				}
			}

			cts.Dispose();
		}

		lock (_gate)
		{
			if (_isCoalescing)
			{
				return;
			}
		}

		await ParsePendingAsync().ConfigureAwait(false);
	}

	private async Task ParsePendingAsync()
	{
		string text;
		int version;
		MarkdownTextSpan dirtySpan;
		bool hasDirtySpan;
		bool isFirstParse;
		lock (_gate)
		{
			if (_isParsing || _version == _parsedVersion)
			{
				return;
			}

			text = _text;
			version = _version;
			dirtySpan = _dirtySpan;
			hasDirtySpan = _hasDirtySpan;
			isFirstParse = _parsedVersion < 0;
			_dirtySpan = default;
			_hasDirtySpan = false;
			_isParsing = true;
		}

		MarkdownDocumentModel? model = null;
		TimeSpan duration = TimeSpan.Zero;
		Exception? failure = null;
		try
		{
			var start = System.Diagnostics.Stopwatch.GetTimestamp();
			model = await Task.Run(() => _parse(text)).ConfigureAwait(false);
			duration = System.Diagnostics.Stopwatch.GetElapsedTime(start);
		}
		catch (Exception ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownRenderScheduler] {ex}", ex);
			failure = ex;
		}

		var isCurrent = false;
		lock (_gate)
		{
			_isParsing = false;
			if (model is not null && version == _version)
			{
				_parsedVersion = version;
				isCurrent = true;
			}
			else if (version != _version)
			{
				_reparseRequested = true;
			}
		}

		if (failure is not null)
		{
			
			Post(() => Failed?.Invoke(this, failure));
			return;
		}

		if (isCurrent && model is not null)
		{
			var result = new MarkdownParseResult(
				new MarkdownTextSnapshot(version, text),
				model,
				dirtySpan,
				hasDirtySpan,
				duration,
				isFirstParse);
			Post(() => Completed?.Invoke(this, result));
		}

		var shouldRestart = false;
		lock (_gate)
		{
			if (_reparseRequested)
			{
				_reparseRequested = false;
				shouldRestart = true;
			}
		}

		if (shouldRestart)
		{
			await ParsePendingAsync().ConfigureAwait(false);
		}
	}

	private void Post(Action action)
	{
		if (_synchronizationContext is { } context)
		{
			context.Post(static state => ((Action)state!).Invoke(), action);
			return;
		}

		action();
	}

	private static MarkdownTextSpan Union(MarkdownTextSpan first, MarkdownTextSpan second)
	{
		return new MarkdownTextSpan(
			Math.Min(first.Start, second.Start),
			Math.Max(first.End, second.End));
	}
}
