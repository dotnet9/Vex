using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Threading;

using CodeWF.Avalonia.Markdown.Controls;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerChunkedRenderTests(AvaloniaPlatformFixture platform)
{
	private const int ParagraphCount = 300;
	private const int SyncBlocks = 40;
	private const int ChunkSize = 24;

	private static string BuildDocument() => string.Join("\n\n",
		Enumerable.Range(0, ParagraphCount).Select(i => $"Paragraph {i} with enough body text to occupy layout space."));

	private static int BuiltCount(MarkdownViewer viewer) =>
		((System.Collections.IList)typeof(MarkdownViewer).GetField("_renderedBlocks",
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
		.GetValue(viewer)!).Count;

	private static (int Generation, int NextModelIndex, bool Active) ChunkState(MarkdownViewer viewer)
	{
		var type = typeof(MarkdownViewer);
		const System.Reflection.BindingFlags privateInstance =
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
		var generation = (int)(type.GetField("_chunkedBuildGeneration", privateInstance)!.GetValue(viewer) ?? 0);
		var nextIndex = (int)(type.GetField("_chunkedBuildNextModelIndex", privateInstance)!.GetValue(viewer) ?? 0);
		var active = (bool)(type.GetField("_chunkedBuildActive", privateInstance)!.GetValue(viewer) ?? false);
		return (generation, nextIndex, active);
	}

	private static string PlainTextAt(MarkdownViewer viewer, int index)
	{
		var blocks = (System.Collections.IList)typeof(MarkdownViewer).GetField("_renderedBlocks",
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
			.GetValue(viewer)!;
		return (string)blocks[index]!.GetType().GetProperty("PlainText")!.GetValue(blocks[index])!;
	}

	private static void Pump(Window window, int passes = 40)
	{
		for (var pass = 0; pass < passes; pass++)
		{
			Dispatcher.UIThread.RunJobs();
			window.UpdateLayout();
		}
	}

	[Fact]
	public void DocumentSwitch_BuildsFirstChunkSync_ThenCompletesInOrderInBackground() => platform.Run(() =>
	{
		var viewer = new MarkdownViewer { EnableVirtualization = false };
		var window = new Window { Width = 500, Height = 420, Content = viewer };
		window.Show();
		try
		{
			Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

			viewer.Markdown = BuildDocument();
			
			Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
			window.UpdateLayout();
			Assert.Equal(SyncBlocks, BuiltCount(viewer));
			var (_, nextIndex, active) = ChunkState(viewer);
			Assert.True(active);
			Assert.Equal(SyncBlocks, nextIndex);

			Pump(window);
			Assert.Equal(ParagraphCount, BuiltCount(viewer));
			var (_, nextAfter, activeAfter) = ChunkState(viewer);
			Assert.False(activeAfter);
			Assert.Equal(ParagraphCount, nextAfter);

			
			Assert.Contains("Paragraph 0", PlainTextAt(viewer, 0));
			Assert.Contains($"Paragraph {ParagraphCount - 1}", PlainTextAt(viewer, ParagraphCount - 1));
		}
		finally
		{
			window.Close();
			Dispatcher.UIThread.RunJobs();
		}
	});

	[Fact]
	public void SameDocumentRerender_BuildsEverythingSynchronously() => platform.Run(() =>
	{
		var viewer = new MarkdownViewer { EnableVirtualization = false };
		var window = new Window { Width = 500, Height = 420, Content = viewer };
		window.Show();
		try
		{
			Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
			viewer.Markdown = BuildDocument();
			Pump(window);
			Assert.Equal(ParagraphCount, BuiltCount(viewer));

			
			viewer.Rerender();
			Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
			window.UpdateLayout();
			Assert.Equal(ParagraphCount, BuiltCount(viewer));
			var (_, _, active) = ChunkState(viewer);
			Assert.False(active);
		}
		finally
		{
			window.Close();
			Dispatcher.UIThread.RunJobs();
		}
	});

	[Fact]
	public void ScrollBoost_AdvancesBuildImmediately_WithoutDuplicateOrReorder() => platform.Run(() =>
	{
		var viewer = new MarkdownViewer { EnableVirtualization = false };
		var window = new Window { Width = 500, Height = 420, Content = viewer };
		window.Show();
		try
		{
			Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
			viewer.Markdown = BuildDocument();
			Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
			window.UpdateLayout();
			Assert.Equal(SyncBlocks, BuiltCount(viewer));

			
			typeof(MarkdownViewer).GetMethod("BuildNextChunk",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
				.Invoke(viewer, [ChunkState(viewer).Generation, ChunkSize]);
			var boosted = BuiltCount(viewer);
			Assert.True(boosted > SyncBlocks, $"boost expected >{SyncBlocks}, got {boosted}");
			Assert.Contains($"Paragraph {boosted - 1}", PlainTextAt(viewer, boosted - 1));

			Pump(window);
			Assert.Equal(ParagraphCount, BuiltCount(viewer));
		}
		finally
		{
			window.Close();
			Dispatcher.UIThread.RunJobs();
		}
	});

	[Fact]
	public void HugeDocument_FirstSyncBuildIsBounded_RegardlessOfSize() => platform.Run(() =>
	{
		
		
var document = string.Join(Environment.NewLine + Environment.NewLine,
			Enumerable.Range(0, 1500)
			.Select(i => $"Paragraph {i} with enough body text to occupy layout space."));
		var viewer = new MarkdownViewer { EnableVirtualization = false };
		var window = new Window { Width = 800, Height = 600, Content = viewer };
		window.Show();
		try
		{
			Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

			viewer.Markdown = document;
			Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
			window.UpdateLayout();
			Assert.Equal(SyncBlocks, BuiltCount(viewer));

			
			Pump(window, 400);
			Assert.Equal(1500, BuiltCount(viewer));
			Assert.Contains("Paragraph 0", PlainTextAt(viewer, 0));
			Assert.Contains("Paragraph 1499", PlainTextAt(viewer, 1499));
		}
		finally
		{
			window.Close();
			Dispatcher.UIThread.RunJobs();
		}
	});
}
