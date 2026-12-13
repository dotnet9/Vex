using System.Diagnostics;
using System.Text;

using CodeWF.Avalonia.Markdown.Shared.Rendering;

using Markdig;
using Markdig.Helpers;
using Markdig.Syntax;
using FencedCodeBlockParser = Markdig.Parsers.FencedCodeBlockParser;

namespace CodeWF.Avalonia.Markdown.Streaming;

public sealed record MarkdownStreamingSnapshot(
	int Generation,
	long Version,
	string Source,
	int FrozenOffset,
	bool IsComplete,
	IReadOnlyList<MarkdownDocumentBlock> FrozenBlocks,
	MarkdownDocumentModel Model,
	TimeSpan ParseDuration)
{
	public IReadOnlyList<MarkdownDocumentBlock> Blocks => Model.Blocks;

	public static MarkdownStreamingSnapshot Empty { get; } =
		new(0, 0, string.Empty, 0, false, [], MarkdownDocumentModel.Empty, TimeSpan.Zero);
}

public sealed class MarkdownStreamingDocument : IDisposable
{
	private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
		.UseAdvancedExtensions().UseAlertBlocks().UseYamlFrontMatter()
		.Build();

	private readonly object _gate = new();
	private readonly Func<string, MarkdownDocumentModel> _parse;

	private string _source = string.Empty;
	private long _version;
	private int _generation;
	private bool _dirty;
	private bool _running;
	private bool _completed;
	private bool _disposed;

	
	private StreamState _state = new();

	private MarkdownStreamingSnapshot _latest = MarkdownStreamingSnapshot.Empty;

	private readonly SynchronizationContext? _synchronizationContext;

	public MarkdownStreamingDocument()
		: this(static text => MarkdownParser.Parse(text, Pipeline))
	{
	}

	internal MarkdownStreamingDocument(Func<string, MarkdownDocumentModel> parse)
	{
		ArgumentNullException.ThrowIfNull(parse);
		_parse = parse;
		_synchronizationContext = SynchronizationContext.Current;
	}

		public event EventHandler<MarkdownStreamingSnapshot>? SnapshotReady;

		public event EventHandler<Exception>? Failed;

		public event EventHandler? Completed;

		public MarkdownStreamingSnapshot Latest
	{
		get
		{
			lock (_gate)
			{
				return _latest;
			}
		}
	}

		public void Append(string text)
	{
		ArgumentNullException.ThrowIfNull(text);
		lock (_gate)
		{
			ObjectDisposedException.ThrowIf(_disposed, this);
			if (_completed)
			{
				throw new InvalidOperationException(MarkdownLocalization.GetResource(MarkdownL.StreamAlreadyCompleted));
			}

			if (text.Length == 0)
			{
				return;
			}

			_source = _source.Length == 0 ? text : string.Concat(_source, text);
			_version++;
			_dirty = true;
		}

		EnsureWorker();
	}

		public void Complete()
	{
		lock (_gate)
		{
			ObjectDisposedException.ThrowIf(_disposed, this);
			_generation++;
			_completed = true;
			_dirty = true;
		}

		EnsureWorker();
	}

		public void Reset(string? text = null)
	{
		lock (_gate)
		{
			ObjectDisposedException.ThrowIf(_disposed, this);
			_source = text ?? string.Empty;
			_generation++;
			_version++;
			_completed = false;
			_dirty = true;
			_state = new StreamState();
			_latest = MarkdownStreamingSnapshot.Empty;
		}

		EnsureWorker();
	}

	public void Dispose()
	{
		lock (_gate)
		{
			_disposed = true;
		}
	}

	private void EnsureWorker()
	{
		lock (_gate)
		{
			if (_running || _disposed)
			{
				return;
			}

			_running = true;
		}

		_ = Task.Run(ProcessLoop);
	}

	private void ProcessLoop()
	{
		while (true)
		{
			string source;
			bool complete;
			int generation;
			long version;
			StreamState state;
			lock (_gate)
			{
				if (!_dirty || _disposed)
				{
					_running = false;
					return;
				}

				_dirty = false;
				source = _source;
				complete = _completed;
				generation = _generation;
				version = _version;
				state = _state;
			}

			MarkdownStreamingSnapshot snapshot;
			try
			{
				snapshot = BuildSnapshot(source, complete, generation, version, state);
			}
			catch (Exception exception)
			{
			    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownStreamingDocument] {exception}", exception);
				
				if (IsCurrent(generation, version))
				{
					Post(() =>
					{
						if (IsCurrent(generation, version)) Failed?.Invoke(this, exception);
					});
				}
				continue;
			}

			lock (_gate)
			{
				if (_disposed || generation != _generation || version != _version)
				{
					continue;
				}

				_latest = snapshot;
			}

			Post(() =>
			{
				if (IsCurrent(generation, version)) SnapshotReady?.Invoke(this, snapshot);
			});
			if (complete)
			{
				
				Post(() =>
				{
					if (IsCurrent(generation, version)) Completed?.Invoke(this, EventArgs.Empty);
				});
			}
		}
	}

	private MarkdownStreamingSnapshot BuildSnapshot(
		string source,
		bool complete,
		int generation,
		long version,
		StreamState state)
	{
		var start = Stopwatch.GetTimestamp();

		if (complete)
		{
			
			var finalModel = Parse(source);
			var duration = Stopwatch.GetElapsedTime(start);
			return new MarkdownStreamingSnapshot(
				generation, version, source, source.Length, true, finalModel.Blocks, finalModel, duration);
		}

		state.Segmenter.Scan(source, sourceComplete: false);
		var boundary = state.Segmenter.FrozenBoundary;

		
		if (boundary > state.FrozenEnd)
		{
			var segmentText = source[state.FrozenEnd..boundary];
			var segmentModel = Parse(segmentText);
			foreach (var block in segmentModel.Blocks)
			{
				var plainStart = state.FrozenPlain.Length;
				if (block.PlainText.Length > 0)
				{
					state.FrozenPlain.Append(block.PlainText);
				}

				var plainEnd = state.FrozenPlain.Length;
				if (state.FrozenPlain.Length > 0)
				{
					state.FrozenPlain.AppendLine();
					state.FrozenPlain.AppendLine();
				}

				state.FrozenBlocks.Add(block with
				{
					SourceSpan = new MarkdownTextSpan(block.SourceSpan.Start + state.FrozenEnd, block.SourceSpan.End + state.FrozenEnd),
					PlainTextSpan = new MarkdownTextSpan(plainStart, plainEnd),
				});
			}

			state.FrozenFlags |= segmentModel.DependencyFlags;
			state.FrozenEnd = boundary;
		}

		
		
		var tailText = source[boundary..];
		var tailBlocks = new List<MarkdownDocumentBlock>();
		var tailPlain = new StringBuilder();
		var tailFlags = MarkdownDependencyFlags.None;

		if (TryBuildOpenFenceTailBlock(source, boundary, tailText, state.Segmenter, state.FrozenPlain.Length) is { } fenceBlock)
		{
			tailBlocks.Add(fenceBlock);
			tailFlags = fenceBlock.DependencyFlags;
			if (fenceBlock.PlainText.Length > 0)
			{
				tailPlain.Append(fenceBlock.PlainText);
				tailPlain.AppendLine();
				tailPlain.AppendLine();
			}
		}
		else
		{
			var remend = MarkdownTailRemender.Apply(tailText);
			var tailModel = Parse(remend.RemendedText);

			foreach (var block in tailModel.Blocks)
			{
				var sourceStart = boundary + remend.OffsetMap.MapTempToOriginal(block.SourceSpan.Start);
				var sourceEnd = boundary + remend.OffsetMap.MapTempToOriginal(block.SourceSpan.End);
				var plainStart = state.FrozenPlain.Length + tailPlain.Length;
				if (block.PlainText.Length > 0)
				{
					tailPlain.Append(block.PlainText);
				}

				var plainEnd = state.FrozenPlain.Length + tailPlain.Length;
				if (tailPlain.Length > 0)
				{
					tailPlain.AppendLine();
					tailPlain.AppendLine();
				}

				tailFlags |= block.DependencyFlags;
				tailBlocks.Add(block with
				{
					SourceSpan = new MarkdownTextSpan(
						Math.Min(sourceStart, source.Length),
						Math.Clamp(sourceEnd, Math.Min(sourceStart, source.Length), source.Length)),
					PlainTextSpan = new MarkdownTextSpan(plainStart, plainEnd),
				});
			}
		}

		var blocks = new List<MarkdownDocumentBlock>(state.FrozenBlocks.Count + tailBlocks.Count);
		blocks.AddRange(state.FrozenBlocks);
		blocks.AddRange(tailBlocks);
		var plainText = tailPlain.Length == 0
			? state.FrozenPlain.ToString()
			: state.FrozenPlain.ToString() + tailPlain.ToString();
		var model = new MarkdownDocumentModel(source, blocks, plainText.TrimEnd(), state.FrozenFlags | tailFlags);

		return new MarkdownStreamingSnapshot(
			generation, version, source, boundary, false, state.FrozenBlocks, model, Stopwatch.GetElapsedTime(start));
	}

	private MarkdownDocumentModel Parse(string text) => _parse(text);

		private MarkdownDocumentBlock? TryBuildOpenFenceTailBlock(
		string source,
		int boundary,
		string tailText,
		MarkdownStreamSegmenter segmenter,
		int frozenPlainLength)
	{
		if (!segmenter.IsScanningFence)
		{
			return null;
		}

		var (fenceChar, fenceLength) = segmenter.OpenFence;

		
		var lastLineStart = tailText.LastIndexOf('\n') + 1;
		if (IsFenceCloseLine(tailText[lastLineStart..], fenceChar, fenceLength))
		{
			return null;
		}

		
		var openLineEnd = tailText.IndexOf('\n');
		var openLine = tailText[..openLineEnd];
		var content = tailText[(openLineEnd + 1)..];

		
		
		
		var indent = openLine.Length - openLine.TrimStart(' ').Length;
		var remendedTail = tailText + "\n" + new string(fenceChar, Math.Max(3, fenceLength));
		var fenced = new FencedCodeBlock(new FencedCodeBlockParser())
		{
			Info = ExtractFenceInfo(openLine, fenceLength),
			
			IsOpen = true
		};
		fenced.Span = new SourceSpan(indent, remendedTail.Length - 1);

		var lines = (content + "\n").Split('\n');
		for (var i = 0; i < lines.Length - 1; i++)
		{
			AddFenceLine(fenced, lines[i], indent, i == lines.Length - 2 ? NewLine.None : NewLine.LineFeed);
		}

		var kind = MarkdownBlockClassifier.GetKind(fenced, remendedTail);
		var flags = MarkdownBlockClassifier.GetDependencyFlags(fenced, kind);
		var sourceText = remendedTail[indent..];
		var blockText = MarkdownParser.ExtractPlainText(fenced).TrimEnd();
		var plainStart = frozenPlainLength;
		var plainEnd = plainStart + (blockText.Length > 0 ? blockText.Length : 0);

		return new MarkdownDocumentBlock(
			fenced,
			new MarkdownTextSpan(boundary + indent, source.Length),
			new MarkdownTextSpan(plainStart, plainEnd),
			kind,
			flags,
			MarkdownParser.ComputeBlockHash(sourceText, kind, flags),
			blockText,
			sourceText,
			MarkdownBlockClassifier.IsHeavy(fenced, kind));
	}

	private static void AddFenceLine(FencedCodeBlock fenced, string text, int indent, NewLine newLine)
	{
		var slice = new StringSlice(StripFenceIndent(text, indent))
		{
			NewLine = newLine,
		};
		fenced.AppendLine(ref slice, 0, 0, 0, trackTrivia: false);
	}

		private static bool IsFenceCloseLine(string line, char fenceChar, int fenceLength)
	{
		var trimmed = line.TrimStart(' ');
		if (line.Length - trimmed.Length > 3)
		{
			return false;
		}

		var run = 0;
		while (run < trimmed.Length && trimmed[run] == fenceChar)
		{
			run++;
		}

		return run >= fenceLength && trimmed[run..].Trim().Length == 0;
	}

		private static string ExtractFenceInfo(string openLine, int fenceLength)
	{
		var rest = openLine.TrimStart(' ');
		if (rest.Length <= fenceLength)
		{
			return string.Empty;
		}

		var info = rest[fenceLength..].Trim();
		if (info.Length == 0)
		{
			return string.Empty;
		}

		var space = info.IndexOfAny([' ', '\t']);
		return space < 0 ? info : info[..space];
	}

	private static string StripFenceIndent(string line, int indent)
	{
		if (indent <= 0)
		{
			return line;
		}

		var stripped = 0;
		while (stripped < indent && stripped < line.Length && line[stripped] == ' ')
		{
			stripped++;
		}

		return line[stripped..];
	}

	private bool IsCurrent(int generation, long version)
	{
		lock (_gate)
		{
			return !_disposed && generation == _generation && version == _version;
		}
	}

	private sealed class StreamState
	{
		public int FrozenEnd { get; set; }
		public List<MarkdownDocumentBlock> FrozenBlocks { get; } = [];
		public StringBuilder FrozenPlain { get; } = new();
		public MarkdownDependencyFlags FrozenFlags { get; set; }
		public MarkdownStreamSegmenter Segmenter { get; } = new();
	}

	private void Post(Action action)
	{
		if (_synchronizationContext is { } context)
		{
			
			context.Post(static state =>
			{
				try
				{
					((Action)state!).Invoke();
				}
				catch (Exception exception)
				{
				    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownStreamingDocument] {exception}", exception);
					System.Diagnostics.Debug.WriteLine($"Markdown streaming callback failed: {exception}");
				}
			}, action);
			return;
		}

		try
		{
			action();
		}
		catch (Exception exception)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownStreamingDocument] {exception}", exception);
			System.Diagnostics.Debug.WriteLine($"Markdown streaming callback failed: {exception}");
		}
	}
}
