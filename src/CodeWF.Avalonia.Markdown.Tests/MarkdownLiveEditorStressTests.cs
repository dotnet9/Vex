using System.Reflection;

using CodeWF.Avalonia.Markdown.Editor;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Services;
using CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;
using CodeWF.Avalonia.Markdown.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveEditorStressTests(AvaloniaPlatformFixture platform)
{
    private const string Seed =
        "# 项目方案\n\n## 背景\n\n当前系统存在性能瓶颈，需要优化。\n\n```csharp\nvar old = GetLegacy();\n```\n\n- 第一项\n- 第二项\n- 第三项\n\n> 引用一\n> 引用二\n\n| 列 A | 列 B |\n| --- | --- |\n| 值 1 | 值 2 |\n\n---\n\n收尾段落。";

    private static readonly System.Reflection.BindingFlags InstancePrivate =
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    [Fact]
    public void MixedEditing_MaintainsTextIntegrity()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.SetText(Seed);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                Assert.Equal(Seed, view.Text);

                
                view.FocusBlock(2); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("补充："); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("需要优化。补充：", view.Text);

                
                view.FocusBlock(5); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("（已确认）"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("第二项（已确认）", view.Text);

                
                view.FocusBlock(3); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("\nvar @new = CreateNew();"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("var @new = CreateNew();", view.Text);

                
                view.FocusBlock(7); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("补充说明"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("引用二补充说明", view.Text);

                
                
                view.FocusBlock(8); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var blockViews = (List<Control>)typeof(MarkdownLiveEditorView)
                    .GetField("_blockViews", InstancePrivate)!.GetValue(view)!;
                var table = blockViews[8].GetType().GetMethod("Realize",
                    BindingFlags.Public | BindingFlags.Instance)!.Invoke(blockViews[8], null)!;
                var tableView = Assert.IsType<MarkdownTableView>(table);
                var cells = (List<List<MarkdownBlockView>>)typeof(MarkdownTableView)
                    .GetField("_cells", InstancePrivate)!.GetValue(tableView)!;
                var valueCell = cells[1][0]; 
                valueCell.BeginEditAtEnd();
                valueCell.InsertText("（修订）");
                valueCell.CommitAndRender();
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("值 1（修订）", view.Text);

                
                for (var i = 0; i < 3; i++)
                {
                    view.ExecuteAsync(MarkdownEditorAction.Undo);
                    Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                }

                
                for (var i = 0; i < 2; i++)
                {
                    view.ExecuteAsync(MarkdownEditorAction.Redo);
                    Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                }

                
                view.FocusBlock(2); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.ExecuteAsync(MarkdownEditorAction.Heading2);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("## 当前系统存在性能瓶颈", view.Text);

                
                Assert.Contains("# 项目方案", view.Text);
                Assert.Contains("## 背景", view.Text);
                Assert.Contains("```csharp", view.Text);
                Assert.Contains("var old = GetLegacy();", view.Text);
                Assert.Contains("var @new = CreateNew();", view.Text);
                Assert.Contains("- 第一项", view.Text);
                Assert.Contains("> 引用一", view.Text);
                Assert.Contains("| 列 A |", view.Text);
                Assert.Contains("值 2", view.Text);
                Assert.Contains("---", view.Text);
                Assert.Contains("收尾段落", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void LongDocumentKeepsInstantEditorBlockHostVirtualized() => platform.Run(() =>
    {
        var document = string.Join("\n\n", Enumerable.Range(0, 200)
            .Select(index => $"## Chapter {index}\n\nParagraph {index} remains editable."));
        var view = new MarkdownLiveEditorView();
        var window = new Window { Width = 600, Height = 400, Content = view };
        window.Show();
        try
        {
            view.SetText(document);
            for (var pass = 0; pass < 30; pass++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var panel = view.GetVisualDescendants().OfType<WindowedStackPanel>()
                .Single(candidate => candidate.EstimatedItemHeight == 55);
            Assert.True(panel.EnableVirtualization);
            Assert.True(panel.IsVirtualizing);
            Assert.True(panel.ItemCount >= 400);
            Assert.True(panel.RealizedItemCount < panel.ItemCount);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

    [Theory]
    [InlineData(-50, 300, 400, 0)]    
    [InlineData(-50, 500, 400, -50)]  
    [InlineData(500, 200, 400, 300)]  
    [InlineData(500, 800, 400, 500)]  
    [InlineData(50, 100, 400, 0)]     
    [InlineData(133, 418, 400, 0)]    
    [InlineData(200, 300, 400, 0)]    
    public void RevealShiftDelta_KeepsViewportWhenBlockTopVisible(double originY, double height, double viewport, double expected)
    {
        var shift = (double)typeof(MarkdownLiveEditorView)
            .GetMethod("RevealShiftDelta", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(null, [originY, height, viewport])!;
        Assert.Equal(expected, shift);
    }

    [Fact]
    public void RapidTyping_LargeDocument_TextAlwaysConsistent()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                
                var sb = new System.Text.StringBuilder();
                for (var i = 0; i < 200; i++)
                    sb.Append("## 第").Append(i).Append("章\n\n").Append(i).Append("段正文内容。").Append('\n');
                var doc = sb.ToString();

                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.SetText(doc);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                
                view.FocusBlock(100); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("[A]"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("[A]", view.Text);

                view.FocusBlock(50); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("[B]"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("[B]", view.Text);

                view.FocusBlock(150); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.InsertText("[C]"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Contains("[C]", view.Text);

                
                for (var i = 0; i < 3; i++)
                {
                    view.ExecuteAsync(MarkdownEditorAction.Undo);
                    Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                }
                Assert.Equal(doc, view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
