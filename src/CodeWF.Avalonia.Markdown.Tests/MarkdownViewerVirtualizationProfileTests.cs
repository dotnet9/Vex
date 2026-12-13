using CodeWF.Avalonia.Markdown.Controls;

using System.Diagnostics;

using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Presenters;
using global::Avalonia.Controls.Templates;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerVirtualizationProfileTests(AvaloniaPlatformFixture platform)
{
	private static readonly string DocsDir = ResolveRepositoryPath("docs");
	private static readonly string ArtifactsDir = ResolveRepositoryPath("artifacts");

	private static string? LoadDoc(string fileName) =>
		System.IO.Path.Combine(DocsDir, fileName) is { } path && System.IO.File.Exists(path)
			? System.IO.File.ReadAllText(path)
			: null;

		private static string ResolveRepositoryPath(string relativePath,
		[System.Runtime.CompilerServices.CallerFilePath] string testFile = "") =>
		System.IO.Path.GetFullPath(System.IO.Path.Combine(
			System.IO.Path.GetDirectoryName(testFile)!, "..", "..", relativePath));

	public static System.Collections.Generic.IEnumerable<object?[]> LargeDocuments()
	{
		yield return [LoadDoc("Markdown功能示例.md")];
	}

	[Theory]
	[MemberData(nameof(LargeDocuments))]
	public void FirstViewportReady_VirtualizationOnVersusOff(string? text)
	{
		Assert.False(string.IsNullOrEmpty(text), "仓库基准文档 docs/Markdown功能示例.md 缺失");
		var report = new System.Text.StringBuilder();
		var (onReadyMs, onRealized, onTotal) = Measure(text!, virtualized: true, report);
		var (offReadyMs, offRealized, offTotal) = Measure(text!, virtualized: false, report);
		report.Insert(0, $"[虚拟化剖析] 字符={text!.Length:N0} 虚拟化开: 首屏={onReadyMs:F0}ms 物化={onRealized}/{onTotal} | "
			+ $"虚拟化关: 首屏={offReadyMs:F0}ms 物化={offRealized}/{offTotal}");

		Assert.True(onTotal > 200 && offTotal == onTotal, $"两种模式解析同一文档：on={onTotal} off={offTotal}");
		Assert.True(onRealized < onTotal / 2,
			$"虚拟化开首屏只应物化视口附近条目：{onRealized}/{onTotal}");
		Assert.True(offRealized == offTotal,
			$"虚拟化关必须整篇物化：{offRealized}/{offTotal}");

		System.IO.Directory.CreateDirectory(ArtifactsDir);
		System.IO.File.WriteAllText(
			System.IO.Path.Combine(ArtifactsDir, "virtualization-profile-report.txt"), report.ToString());
		Console.WriteLine(report.ToString());
	}

	private (double ReadyMs, int Realized, int Total) Measure(string text, bool virtualized, System.Text.StringBuilder report)
	{
		return platform.Run(() =>
		{
			var viewer = new MarkdownViewer { EnableVirtualization = virtualized, Markdown = text };
			var presenter = new ScrollContentPresenter { Content = viewer };
			var scroll = new ScrollViewer
			{
				Template = new FuncControlTemplate<ScrollViewer>((_, scope) =>
				{
					scope.Register("PART_ScrollContentPresenter", presenter);
					return presenter;
				})
			};
			var window = new Window { Width = 1100, Height = 800, Content = scroll };
			window.Show();
			var watch = Stopwatch.StartNew();
			var deadline = watch.ElapsedMilliseconds + 90_000;
			try
			{
				
				
				while (true)
				{
					Dispatcher.UIThread.RunJobs();
					window.UpdateLayout();
					if (ViewportReady(viewer, scroll)) break;
					if (watch.ElapsedMilliseconds > deadline)
						throw new Xunit.Sdk.XunitException($"virtualization={virtualized}: viewport not ready in 90s");
					Thread.Sleep(5);
				}

				var readyMs = watch.ElapsedMilliseconds;
				var panel = viewer.GetVisualDescendants().OfType<WindowedStackPanel>().Single();
				report.AppendLine($"    [{(virtualized ? "虚拟化开" : "虚拟化关")}] 首屏就绪={readyMs}ms "
					+ $"物化={panel.RealizedItemCount}/{panel.ItemCount} extent={scroll.Extent.Height:F0}");
				return (readyMs, panel.RealizedItemCount, panel.ItemCount);
			}
			finally
			{
				window.Close();
				Dispatcher.UIThread.RunJobs();
			}
		});
	}

	private static bool ViewportReady(MarkdownViewer viewer, ScrollViewer scroll)
	{
		if (scroll.Viewport.Height <= 0 || scroll.Extent.Height <= scroll.Viewport.Height) return false;
		var panel = viewer.GetVisualDescendants().OfType<WindowedStackPanel>().SingleOrDefault();
		if (panel is null) return false;
		var viewportTop = scroll.Offset.Y;
		var viewportBottom = viewportTop + scroll.Viewport.Height;
		for (var index = 0; index < panel.ItemCount; index++)
		{
			if (!panel.TryGetItemTop(index, out var top)) return false;
			if (top + panel.GetItemHeight(index) <= viewportTop || top >= viewportBottom) continue;
			
			if (panel.GetRealizedItem(index) is not Decorator { Child: not null }
				&& panel.GetRealizedItem(index) is Decorator) return false;
		}

		return true;
	}
}
