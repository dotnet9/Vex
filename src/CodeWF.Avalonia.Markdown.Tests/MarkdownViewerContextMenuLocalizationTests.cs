using CodeWF.Avalonia.Markdown;
using CodeWF.Avalonia.Markdown.Controls;

using global::Avalonia.Controls;
using global::Avalonia.Threading;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerContextMenuLocalizationTests(AvaloniaPlatformFixture platform)
{
    private static MarkdownViewer CreateViewer(Window window)
    {
        var viewer = new MarkdownViewer();
        window.Content = viewer;
        window.Show();
        return viewer;
    }

    [Fact]
    public void DefaultContextMenu_IsRetired()
    {
        platform.Run(() =>
        {
            var window = new Window { Width = 500, Height = 420 };
            try
            {
                var viewer = CreateViewer(window);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                viewer.Markdown = "# 标题\n\n正文段落。";
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                Assert.True(viewer.ContextMenu is null, "默认不应提供右键菜单");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void OptInContextMenu_HasOnlySelectionCopy_WithLocalizedHeader()
    {
        platform.Run(() =>
        {
            var window = new Window { Width = 500, Height = 420 };
            try
            {
                var viewer = CreateViewer(window);
                viewer.IsDefaultContextMenuEnabled = true;
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                viewer.Markdown = "# 标题\n\n正文段落。";
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                var menu = viewer.ContextMenu;
                Assert.NotNull(menu);
                var items = menu!.ItemsSource!.Cast<MenuItem>().ToList();
                var headers = items.Select(item => item.Header as string ?? string.Empty).ToList();

                foreach (var header in headers)
                {
                    Assert.False(header.StartsWith("CodeWF.Avalonia.Markdown."),
                        $"菜单文案出现原始键名：{header}");
                }

                Assert.True(headers.Count == 1, $"显式开启时应只有一项，实际：{string.Join(", ", headers)}");
                Assert.True(
                    headers[0].Contains("复制") || headers[0].Contains("Copy") || headers[0].Contains("複製") || headers[0].Contains("コピー"),
                    $"唯一项应为「复制选中文本」的本地化文案，实际：{headers[0]}");
            }
            finally
            {
                window.Close();
            }
        });
    }
}
