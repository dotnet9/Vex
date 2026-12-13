using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Threading;

using CodeWF.Avalonia.Markdown.Editor.Controls;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class LiveEditorSwitchProfileTests(AvaloniaPlatformFixture platform)
{
	private static readonly string DocsDir = ResolveRepositoryPath("docs");

	private static string? LoadDoc(string fileName) =>
		System.IO.Path.Combine(DocsDir, fileName) is { } path && System.IO.File.Exists(path)
			? System.IO.File.ReadAllText(path)
			: null;

		private static string ResolveRepositoryPath(string relativePath,
		[System.Runtime.CompilerServices.CallerFilePath] string testFile = "") =>
		System.IO.Path.GetFullPath(System.IO.Path.Combine(
			System.IO.Path.GetDirectoryName(testFile)!, "..", "..", relativePath));

	[Fact]
	public void SetText_Profile_OnRealDocs() => platform.Run(() =>
	{
		var view = new MarkdownLiveEditorView();
		var window = new Window { Width = 900, Height = 650, Content = view };
		window.Show();
		try
		{
			Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

			
			view.SetText("# 预热\n\n预热段落内容。");
			for (var pass = 0; pass < 20; pass++)
			{
				Dispatcher.UIThread.RunJobs();
				window.UpdateLayout();
			}

			var report = new System.Text.StringBuilder();
			foreach (var (name, text) in new[]
			         {
				         ("测试文档.md", LoadDoc("测试文档.md")),
				         ("Markdown功能示例.md", LoadDoc("Markdown功能示例.md")),
			         })
			{
				Assert.NotNull(text);

				
				var clock = Stopwatch.StartNew();
				view.SetText(text);
				clock.Stop();
				var setTextMs = clock.ElapsedMilliseconds;

				
				var layoutClock = Stopwatch.StartNew();
				for (var pass = 0; pass < 40; pass++)
				{
					Dispatcher.UIThread.RunJobs();
					window.UpdateLayout();
				}
				layoutClock.Stop();

				report.AppendLine($"[{name}] 行={text!.Split('\n').Length} SetText={setTextMs}ms 布局收敛={layoutClock.ElapsedMilliseconds}ms");
			}

			
			var reportPath = System.IO.Path.Combine(ResolveRepositoryPath(
				System.IO.Path.Combine("artifacts", "liveeditor-profile-report.txt")));
			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(reportPath)!);
			System.IO.File.WriteAllText(reportPath, report.ToString());
		}
		finally
		{
			window.Close();
			Dispatcher.UIThread.RunJobs();
		}
	});
}
