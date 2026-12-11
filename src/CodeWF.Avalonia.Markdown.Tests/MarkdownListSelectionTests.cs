using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>阅读模式容器块子块展开选区（2026-12-11 回归钉）：有序列表跨项拖选
/// 中间项必须整段纳入（此前容器整体注册一个块、区间投影只落第一个段视图——
/// 列表跨项漏选/表格框选失效/列表内代码块命中错行同根同源）。</summary>
[Collection("AvaloniaPlatform")]
public sealed class MarkdownListSelectionTests(AvaloniaPlatformFixture platform)
{
    private const string OrderedDoc = """
        # 待议事项

        1. Alpha 第一项
        2. Beta 第二项
        3. Gamma 第三项
        4. Delta 第四项
        """;

    private const string NestedCodeDoc = """
        1. Core 层全单测：Draft 模型对偶

        ```
        选择文件的下一行内容
        ```

        2. Round-trip 全量回归
        """;

    [Fact]
    public void OrderedItems_CrossItemDrag_SelectsEveryMiddleItem()
    {
        platform.Run(() =>
        {
            var viewer = new MarkdownViewer { Markdown = OrderedDoc, Width = 950 };
            var window = new Window { Width = 1000, Height = 700, Content = viewer };
            window.Show();
            try
            {
                for (var pass = 0; pass < 30; pass++)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }

                var host = (Visual)typeof(MarkdownViewer).GetField("_documentHost",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(viewer)!;
                var controller = (MarkdownSelectionController)typeof(MarkdownViewer)
                    .GetField("_selectionController", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(viewer)!;

                var segments = host.GetVisualDescendants()
                    .OfType<IMarkdownTextSelectionVisual>()
                    .Where(visual => visual.PlainText.Length > 0)
                    .Select(visual => (Control)visual)
                    .ToList();
                var alpha = segments.First(control => ((IMarkdownTextSelectionVisual)control).PlainText.Contains("Alpha"));
                var delta = segments.First(control => ((IMarkdownTextSelectionVisual)control).PlainText.Contains("Delta"));

                Point Center(Control control) =>
                    control.TranslatePoint(new Point(0, 0), host)!.Value
                    + new Vector(0, control.Bounds.Height / 2);

                // 核心回归点：中间项（Beta/Gamma）整段纳入、换行拼接（不用表格 Tab）。
                // 末端块的字符级精度受 caret 点击语义影响（点击字中=选到字后），不在断言范围。
                Assert.True(controller.Begin(Center(alpha)));
                Assert.True(controller.Extend(Center(delta)));
                var forward = controller.SelectedText;
                Assert.Contains("Alpha 第一项", forward);
                Assert.Contains("Beta 第二项", forward);
                Assert.Contains("Gamma 第三项", forward);
                Assert.DoesNotContain('\t', forward);

                // 反向：项 4 → 项 1 同结果。
                Assert.True(controller.Begin(Center(delta)));
                Assert.True(controller.Extend(Center(alpha)));
                var backward = controller.SelectedText;
                Assert.Contains("Alpha 第一项", backward);
                Assert.Contains("Beta 第二项", backward);
                Assert.Contains("Gamma 第三项", backward);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void NestedCodeBlockLine_BeginDoesNotLandOnPreviousParagraph()
    {
        platform.Run(() =>
        {
            var viewer = new MarkdownViewer { Markdown = NestedCodeDoc, Width = 950 };
            var window = new Window { Width = 1000, Height = 700, Content = viewer };
            window.Show();
            try
            {
                for (var pass = 0; pass < 30; pass++)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }

                var host = (Visual)typeof(MarkdownViewer).GetField("_documentHost",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(viewer)!;
                var controller = (MarkdownSelectionController)typeof(MarkdownViewer)
                    .GetField("_selectionController", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(viewer)!;

                var segments = host.GetVisualDescendants()
                    .OfType<IMarkdownTextSelectionVisual>()
                    .Where(visual => visual.PlainText.Length > 0)
                    .Select(visual => (Control)visual)
                    .ToList();
                var core = segments.First(control => ((IMarkdownTextSelectionVisual)control).PlainText.Contains("Core 层全单测"));

                // 代码块行（Core 段落下方）纵向命中：起点不应落在上一段落子块（此前选中上一行文字）。
                var codeLinePoint = core.TranslatePoint(new Point(0, 0), host)!.Value
                    + new Vector(12, core.Bounds.Height + 18);
                Assert.True(controller.Begin(codeLinePoint));
                Assert.DoesNotContain("Core 层全单测", controller.SelectedText);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
