using CodeWF.Avalonia.Markdown.Controls;

using global::Avalonia.Controls;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerFrontMatterSelectionTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void FrontMatter_TableLayout_KeysValuesAndBadges_AreSelectable()
    {
        platform.Run(() =>
        {
            var viewer = new MarkdownViewer();
            var window = new Window { Width = 500, Height = 420, Content = viewer };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                viewer.Markdown = "---\ntitle: 测试标题\nslug: test-front-matter\ncategories:\n  - .NET\n  - Avalonia\ntags:\n  - 性能\n---\n\n正文段落。";
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                var selectables = viewer.GetVisualDescendants().OfType<SelectableTextBlock>().ToList();
                
                Assert.Contains(selectables, tb => (tb.Text ?? string.Empty) == "title");
                Assert.Contains(selectables, tb => (tb.Text ?? string.Empty) == "测试标题");
                Assert.Contains(selectables, tb => (tb.Text ?? string.Empty) == "slug");

                
                Assert.Contains(selectables, tb => (tb.Text ?? string.Empty) == ".NET");
                Assert.Contains(selectables, tb => (tb.Text ?? string.Empty) == "Avalonia");
                Assert.Contains(selectables, tb => (tb.Text ?? string.Empty) == "性能");
                Assert.DoesNotContain(selectables, tb => (tb.Text ?? string.Empty).StartsWith("- "));

                
                var title = selectables.First(tb => (tb.Text ?? string.Empty) == "测试标题");
                title.SelectionStart = 0;
                title.SelectionEnd = title.Text!.Length;
                Assert.Equal("测试标题", title.SelectedText);

                
                var card = viewer.GetVisualDescendants().OfType<Border>()
                    .First(b => b.Classes.Contains("MdFrontMatter"));
                var grid = card.Child is Panel panel
                    ? panel.Children.OfType<global::Avalonia.Controls.Grid>().First()
                    : throw new Xunit.Sdk.XunitException("元数据卡内应存在表格 Grid");
                Assert.Equal(2, grid.ColumnDefinitions.Count);
                Assert.Equal(4, grid.RowDefinitions.Count); 
                Assert.Equal("Auto", grid.ColumnDefinitions[0].Width.ToString());
            }
            finally
            {
                window.Close();
            }
        });
    }
}
