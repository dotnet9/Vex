using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>表格选区诊断（手动跑）：设/不设 TableToolsFactory 两个变体复现「表格无法选择复制」。</summary>
[Collection("AvaloniaPlatform")]
public sealed class MarkdownTableSelectionDiagProbe(AvaloniaPlatformFixture platform, ITestOutputHelper output)
{
    private const string TableDoc = """
        | 状态 | 归属 | 说明 |
        | --- | --- | --- |
        | 面板结构 | Canvas.xml | 引擎消费 |
        | 字段生效文案 | Canvas.xml 内联属性 | 引擎读内联即生效 |
        """;

    [Fact]
    public void Dump_Table_Selection_BothVariants()
    {
        foreach (var withFactory in new[] { true, false })
        {
            platform.Run(() =>
            {
                var viewer = new MarkdownViewer { Markdown = TableDoc, Width = 950 };
                if (withFactory)
                {
                    viewer.TableToolsFactory = (_, _) => new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Children = { new TextBlock { Text = "复制 Markdown" } },
                    };
                }

                var window = new Window { Width = 1000, Height = 500, Content = viewer };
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

                    var tableBlock = viewer.GetVisualDescendants().OfType<MarkdownTableBlock>().FirstOrDefault();
                    output.WriteLine($"[factory={withFactory}] Control is MarkdownTableBlock: {tableBlock is not null}");
                    var grid = viewer.GetVisualDescendants().OfType<MarkdownTableGrid>().FirstOrDefault();
                    var cells = grid?.Children.OfType<Border>().OrderBy(Grid.GetRow).ThenBy(Grid.GetColumn).ToList();
                    output.WriteLine($"[factory={withFactory}] grid found: {grid is not null}, cells: {cells?.Count ?? 0}");

                    var visuals = host.GetVisualDescendants()
                        .OfType<IMarkdownTextSelectionVisual>()
                        .Where(visual => visual.PlainText.Length > 0)
                        .Select(visual => (Control)visual)
                        .ToList();
                    output.WriteLine($"[factory={withFactory}] segment visuals in doc: {visuals.Count}");
                    foreach (var visual in visuals)
                        output.WriteLine($"    visual text: {((IMarkdownTextSelectionVisual)visual).PlainText[..Math.Min(20, ((IMarkdownTextSelectionVisual)visual).PlainText.Length)]}");

                    if (cells is { Count: > 0 })
                    {
                        // 指针级复现：真实输入注入走 Tunnel/bubble 全链（此前探针直调 API 绕过指针路由）。
                        var blocksField = typeof(MarkdownSelectionController).GetField("_blocks",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                        var anchorField = typeof(MarkdownSelectionController).GetField("_anchor",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                        var activeField = typeof(MarkdownSelectionController).GetField("_active",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                        Point WindowPoint(Control control) =>
                            control.TranslatePoint(new Point(0, 0), window)!.Value
                            + new Vector(control.Bounds.Width / 2, control.Bounds.Height / 2);
                        var press = WindowPoint(cells[3]);
                        window.MouseMove(press);
                        window.MouseDown(press, MouseButton.Left);
                        Dispatcher.UIThread.RunJobs();
                        output.WriteLine($"[factory={withFactory}] after-down anchor={anchorField.GetValue(controller)}");
                        var move = WindowPoint(cells[4]);
                        window.MouseMove(move);
                        Dispatcher.UIThread.RunJobs();
                        output.WriteLine($"[factory={withFactory}] after-move active={activeField.GetValue(controller)}");
                        window.MouseUp(move, MouseButton.Left);
                        Dispatcher.UIThread.RunJobs();

                        // 内部状态 dump：块注册数、锚点/活跃点落在哪个块。
                        var blocks = (System.Collections.Generic.IReadOnlyList<MarkdownSelectionBlock>)blocksField.GetValue(controller)!;
                        output.WriteLine($"[factory={withFactory}] blocks registered: {blocks.Count}");
                        foreach (var b in blocks)
                            output.WriteLine($"    block key={b.BlockKey} sub={b.SubIndex} text={b.PlainText[..Math.Min(14, b.PlainText.Length)]}");
                        output.WriteLine($"[factory={withFactory}] anchor={anchorField.GetValue(controller)} active={activeField.GetValue(controller)}");
                        output.WriteLine($"[factory={withFactory}] pointer-selected: {controller.SelectedText}");

                        // 直调对照：绕过指针链直接 Extend 到 cells[4] 中心（host 坐标）。
                        var direct = cells[4].TranslatePoint(new Point(0, 0), host)!.Value
                            + new Vector(cells[4].Bounds.Width / 2, cells[4].Bounds.Height / 2);
                        var extended = controller.Extend(direct);
                        output.WriteLine($"[factory={withFactory}] direct-extend={extended} active={activeField.GetValue(controller)} selected={controller.SelectedText}");
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }
    }
}
