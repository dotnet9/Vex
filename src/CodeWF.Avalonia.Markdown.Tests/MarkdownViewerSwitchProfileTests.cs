using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Threading;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerSwitchProfileTests(AvaloniaPlatformFixture platform)
{
	private static readonly string DocsDir = ResolveRepositoryPath("docs");
	private const int SyncBlocks = 40;
	private const int ChunkSize = 24;

	private static readonly System.Reflection.BindingFlags InstancePrivate =
		System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

	private static string? LoadDoc(string fileName) =>
		System.IO.Path.Combine(DocsDir, fileName) is { } path && System.IO.File.Exists(path)
			? System.IO.File.ReadAllText(path)
			: null;

		private static string ResolveRepositoryPath(string relativePath,
		[System.Runtime.CompilerServices.CallerFilePath] string testFile = "") =>
		System.IO.Path.GetFullPath(System.IO.Path.Combine(
			System.IO.Path.GetDirectoryName(testFile)!, "..", "..", relativePath));

	private static int BuiltCount(MarkdownViewer viewer) =>
		((System.Collections.IList)typeof(MarkdownViewer).GetField("_renderedBlocks",
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
		.GetValue(viewer)!).Count;

	private static int ModelCount(MarkdownViewer viewer)
	{
		var model = typeof(MarkdownViewer).GetField("_renderedModel",
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(viewer)!;
		return (int)(model.GetType().GetProperty("Blocks")!.GetValue(model)!
			.GetType().GetProperty("Count")!.GetValue(model.GetType().GetProperty("Blocks")!.GetValue(model))!);
	}

		private static long PumpUntilStable(Window window, MarkdownViewer viewer, Stopwatch clock, int maxSeconds = 30)
	{
		var stable = 0;
		var last = -1;
		while (clock.Elapsed.TotalSeconds < maxSeconds)
		{
			Dispatcher.UIThread.RunJobs();
			window.UpdateLayout();
			var current = BuiltCount(viewer);
			stable = current == last ? stable + 1 : 0;
			last = current;
			if (stable >= 12)
			{
				break;
			}
		}
		return clock.ElapsedMilliseconds;
	}

	private readonly System.Text.StringBuilder Report = new();

	private static object PeekParse(MarkdownViewer viewer, string text)
	{
		var scheduler = typeof(MarkdownViewer).GetField("_scheduler", InstancePrivate)!.GetValue(viewer)!;
		var parseNow = scheduler.GetType().GetMethod("ParseNow")!;
		return parseNow.Invoke(scheduler, [text, null])!;
	}

	private static System.Collections.IList PeekBuild(MarkdownViewer viewer, object model, string text)
	{
		var method = typeof(MarkdownViewer).GetMethods(InstancePrivate)
			.First(m => m.Name == "CreateRenderedBlocks");
		return (System.Collections.IList)method.Invoke(viewer, [model.GetType().GetProperty("Blocks")!.GetValue(model), text, 0])!;
	}

	[Fact]
	public void SwitchProfile_SmallAndHugeDocs() => platform.Run(() =>
	{
		var viewer = new MarkdownViewer();
		var window = new Window { Width = 900, Height = 650, Content = viewer };
		window.Show();
		try
		{
			Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

			
			viewer.Markdown = "# 预热\n\n预热段落内容。";
			for (var pass = 0; pass < 20; pass++)
			{
				Dispatcher.UIThread.RunJobs();
				window.UpdateLayout();
			}

			foreach (var (name, text) in new[]
			         {
				         (Name: "测试文档.md", Text: LoadDoc("测试文档.md")),
				         (Name: "Markdown功能示例.md", Text: LoadDoc("Markdown功能示例.md")),
			         })
			{
				Assert.NotNull(text);

				
				var parseClock = Stopwatch.StartNew();
				var parsed = PeekParse(viewer, text);
				parseClock.Stop();

				
				var buildClock = Stopwatch.StartNew();
				var rendered = PeekBuild(viewer, parsed!, text);
				buildClock.Stop();

				
				var switchClock = Stopwatch.StartNew();
				viewer.Markdown = text;
				PumpUntilStable(window, viewer, switchClock);
				switchClock.Stop();
				var builtNow = BuiltCount(viewer);
				var isQueued = (bool)(typeof(MarkdownViewer).GetField("_isRenderQueued", InstancePrivate)!.GetValue(viewer) ?? false);
				var renderedMarkdown = (string?)typeof(MarkdownViewer).GetField("_renderedMarkdown", InstancePrivate)!.GetValue(viewer);
				Report.AppendLine($"   [诊断] isQueued={isQueued} renderedMarkdown前16={renderedMarkdown?[..Math.Min(16, renderedMarkdown?.Length ?? 0)]} builtNow={builtNow}");

				Report.AppendLine($"[{name}] 行={text!.Split('\n').Length} 块={builtNow} | " +
					$"解析={parseClock.ElapsedMilliseconds}ms 全量建块={buildClock.ElapsedMilliseconds}ms（{rendered.Count} 块） | " +
					$"端到端切换={switchClock.ElapsedMilliseconds}ms");
			}
		}
		finally
		{
			window.Close();
			Dispatcher.UIThread.RunJobs();
		}

		
		var reportPath = System.IO.Path.Combine(ResolveRepositoryPath(
			System.IO.Path.Combine("artifacts", "switch-profile-report.txt")));
		System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(reportPath)!);
		System.IO.File.WriteAllText(reportPath, Report.ToString());
	});
}
