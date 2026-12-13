using Avalonia.Controls;
using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Tests;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveImageDropTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void InsertImageFileAsyncAppendsMarkdownAtCaret()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                view.ClipboardImageSaver = _ => Task.FromResult<string?>("assets/pic.png");
                view.SetText("hello");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(0);
                Dispatcher.UIThread.RunJobs();

                view.InsertImageFileAsync(@"C:\tmp\pic.png");
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("hello![](assets/pic.png)", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void InsertImageFileAsyncWithoutSaverUsesRawPath()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                view.SetText("hello");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(0);
                Dispatcher.UIThread.RunJobs();

                view.InsertImageFileAsync("C:/tmp/pic.png");
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("hello![](C:/tmp/pic.png)", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void FailedSaveDoesNotInsertAnything()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                view.ClipboardImageSaver = _ => Task.FromResult<string?>(null);
                view.SetText("hello");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(0);
                Dispatcher.UIThread.RunJobs();

                view.InsertImageFileAsync(@"C:\tmp\pic.png");
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("hello", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
