using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

using CodeWF.Avalonia.Markdown.Controls;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerOutlineNavTests(AvaloniaPlatformFixture platform)
{
    private static string MakeDocument()
    {
        var source = string.Join("\n", Enumerable.Range(1, 50).Select(index =>
            $"# 章节 {index}\n\n" +
            string.Concat(Enumerable.Range(1, 8).Select(paragraph => $"正文 {index}.{paragraph}。阅读位置跟随。\n\n"))));
        return source;
    }

    [Fact]
    public void OutlineNavigate_LandsWithinTolerance_UnderVirtualization() => platform.Run(() =>
    {
        var viewer = new MarkdownViewer
        {
            EnableVirtualization = true,
            VirtualizationThreshold = 1,
        };
        
        var presenter = new ScrollContentPresenter { Content = viewer };
        var scroll = new ScrollViewer
        {
            Template = new FuncControlTemplate<ScrollViewer>((_, scope) =>
            {
                scope.Register("PART_ScrollContentPresenter", presenter);
                return presenter;
            }),
        };
        var window = new Window { Width = 1000, Height = 700, Content = scroll };
        window.Show();
        try
        {
            var source = MakeDocument();
            viewer.Markdown = source;

            
            var settleDeadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < settleDeadline)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Thread.Sleep(10);
            }

            
            var targetLine = 39 * 18 + 1;
            var deadline = Environment.TickCount64 + 8000;
            while (Environment.TickCount64 < deadline)
            {
                if (!viewer.TryGetSourceLineBounds(targetLine, out var bounds)) continue;
                var target = viewer.TranslatePoint(new Point(0, bounds.Top), scroll)!.Value;
                var limit = Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
                var offset = Math.Clamp(scroll.Offset.Y + target.Y - 14, 0, limit);
                if (Math.Abs(offset - scroll.Offset.Y) < 1 && Math.Abs(target.Y - 14) < 2)
                {
                    break;
                }

                scroll.Offset = new Vector(scroll.Offset.X, offset);

                var tick = Environment.TickCount64 + 50;
                while (Environment.TickCount64 < tick)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Thread.Sleep(5);
                }
            }

            Assert.True(viewer.TryGetSourceLineBounds(targetLine, out var finalBounds), "收敛后目标行仍应有边界");
            var finalTop = viewer.TranslatePoint(new Point(0, finalBounds.Top), scroll)!.Value.Y;
            Assert.True(Math.Abs(finalTop - 14) < 2,
                $"落点应收敛到 14px±2，实际 {finalTop:0.0}（extent={scroll.Extent.Height:0} offset={scroll.Offset.Y:0}）");
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });
}
