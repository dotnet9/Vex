using System.Reflection;

using CodeWF.Avalonia.Markdown.Editor.Controls;

using Avalonia.Controls;
using Avalonia.Threading;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveEditorAsyncSetTextTests(AvaloniaPlatformFixture platform)
{
    private static readonly System.Reflection.BindingFlags InstancePrivate =
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    private static string LargeMarkdown()
    {
        var paragraph = "这一段正文足够长，用于把文档撑过巨文档异步解析阈值。\n\n";
        var builder = new System.Text.StringBuilder("# 巨文档异步加载\n\n");
        while (builder.Length < 240_000) builder.Append(paragraph);
        return builder.ToString();
    }

    [Fact]
    public void AsyncSetText_SuppressesSelectionEventsUntilParsed()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            try
            {
                var markdownChanged = 0;
                var selectionChanged = 0;
                view.MarkdownChanged += (_, _) => markdownChanged++;
                view.SelectionChanged += (_, _) => selectionChanged++;
                var raiseSelection = (Action)view.GetType()
                    .GetMethod("RaiseSelectionChanged", InstancePrivate)!
                    .CreateDelegate(typeof(Action), view);

                var pending = LargeMarkdown();
                Assert.True(pending.Length > 200_000, "fixture must exceed the async parse threshold");
                view.SetText(pending);

                
                raiseSelection();
                Assert.Equal(0, selectionChanged);
                Assert.Equal(0, markdownChanged);

                
                var deadline = System.Diagnostics.Stopwatch.StartNew();
                while (view.Text != pending && deadline.ElapsedMilliseconds < 30_000)
                {
                    Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(10);
                }
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Equal(pending, view.Text);

                
                raiseSelection();
                Assert.Equal(1, selectionChanged);
                Assert.Equal(0, markdownChanged);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }
}
