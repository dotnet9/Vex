using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Shared.Rendering;

using global::Markdig;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownTableProbeTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void Probe_TableColumnAlignment() => platform.Run(() =>
    {
        
        var doc = "+---------+-----------------------+-----------+\n"
            + "| 实体      | 说明                    | 基数        |\n"
            + "+=========+=======================+===========+\n"
            + "| Vex     | 桌面文档工作台               | 1         |\n"
            + "+---------+-----------------------+-----------+\n"
            + "| Avalonia| 跨平台 UI 框架             | N         |\n"
            + "+---------+-----------------------+-----------+\n";
        var viewer = new MarkdownViewer { Markdown = doc, Width = 950 };
        
        viewer.TableToolsFactory = (_, _) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { new TextBlock { Text = "复制 Markdown" } },
        };
        var window = new Window { Width = 1000, Height = 500, Content = viewer };
        window.Show();
        try
        {
            for (var pass = 0; pass < 30; pass++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var dump = new System.Text.StringBuilder();
            var block = viewer.GetVisualDescendants().OfType<MarkdownTableBlock>().FirstOrDefault();
            dump.AppendLine($"tableBlock={block is not null}");
            var container = viewer.GetVisualDescendants().FirstOrDefault(c => c.Classes.Contains("MdTableContainer"));
            var grid = viewer.GetVisualDescendants().OfType<MarkdownTableGrid>().FirstOrDefault();
            if (grid is not null)
            {
                
                
                MarkdownTableLayout.SetFillAvailableWidth(grid, true);
                for (var pass = 0; pass < 10; pass++)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }
                dump.AppendLine($"grid.Bounds={grid.Bounds} fill={MarkdownTableLayout.GetFillAvailableWidth(grid)}");
                dump.AppendLine("columns=[" + string.Join(", ", grid.ColumnDefinitions.Select(c => c.Width.Value.ToString("0"))) + "]");
                foreach (var cell in grid.Children.OfType<Border>())
                {
                    var row = Grid.GetRow(cell);
                    var col = Grid.GetColumn(cell);
                    var content = cell.Child is StackPanel stack && stack.Children.Count > 0 ? stack.Children[0] : cell.Child;
                    var contentX = content is Visual v && cell.Child is Visual _ ? 0 : 0;
                    dump.AppendLine($"cell[r{row}c{col}] desired={cell.DesiredSize.Width.ToString("0")}x{cell.DesiredSize.Height.ToString("0")} "
                        + $"arranged={cell.Bounds.X.ToString("0")},{cell.Bounds.Y.ToString("0")} {cell.Bounds.Width.ToString("0")}x{cell.Bounds.Height.ToString("0")} "
                        + $"content={content?.GetType().Name} contentText={Describe(content)}");
                }
            }

            if (block is not null)
            {
                dump.AppendLine($"block.Bounds={block.Bounds} children=[{string.Join(", ", block.Children.Select(c => c.GetType().Name))}]");
                foreach (var child in block.Children)
                {
                    dump.AppendLine($"  child {child.GetType().Name} visible={child.IsVisible} bounds={child.Bounds}");
                }
            }

            var reportPath = System.IO.Path.Combine(ResolveRepositoryPath(
                System.IO.Path.Combine("artifacts", "table-probe-report.txt")));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(reportPath)!);
            System.IO.File.WriteAllText(reportPath, dump.ToString());
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

    private static string Describe(Control? content) => content switch
    {
        SelectableTextBlock stb => "STB[" + (stb.Text ?? "") + "]",
        MarkdownTextSegmentView seg => "SEG[text=" + seg.PlainText + "]",
        _ => content?.ToString() ?? "null",
    };

    [Fact]
    public void Probe_MarkdigGridTableStructure() => platform.Run(() =>
    {
        
        var ascii = "+---------+-----------+\n| A       | B         |\n+=========+===========+\n| 1       | 2         |\n+---------+-----------+\n";
        var cjk = "+---------+-----------------------+-----------+\n"
            + "| 实体      | 说明                    | 基数        |\n"
            + "+=========+=======================+===========+\n"
            + "| Vex     | 桌面文档工作台               | 1         |\n"
            + "+---------+-----------------------+-----------+\n";
        var dump = new System.Text.StringBuilder();
        foreach (var (name, source) in new[] { ("ascii", ascii), ("cjk", cjk) })
        {
            var pipeline = new global::Markdig.MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
            var parsed = global::Markdig.Markdown.Parse(source, pipeline);
            foreach (var block in parsed.OfType<Markdig.Extensions.Tables.Table>())
            {
                dump.AppendLine($"[{name}] table");
                foreach (var row in block.OfType<Markdig.Extensions.Tables.TableRow>())
                {
                    var cells = row.OfType<Markdig.Extensions.Tables.TableCell>().ToList();
                    var texts = cells.Select(c => string.Join("", c.Select(b =>
                        CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownParser.ExtractPlainText(b).TrimEnd())));
                    dump.AppendLine($"  row header={row.IsHeader} cells={cells.Count} [{string.Join("][", texts)}]");
                }
            }
        }

        System.IO.File.WriteAllText(ProbeDumpPath("gridtable-parse-probe.txt"), dump.ToString());
    });

        private static string ProbeDumpPath(string fileName,
        [System.Runtime.CompilerServices.CallerFilePath] string testFile = "")
    {
        var artifacts = System.IO.Path.GetFullPath(
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(testFile)!, "..", "..", "artifacts"));
        System.IO.Directory.CreateDirectory(artifacts);
        return System.IO.Path.Combine(artifacts, fileName);
    }

    [Fact]
    public void SegmentParagraph_SelectionOffsets_ArePrecise() => platform.Run(() =>
    {
        
        
        var filler = string.Join("", Enumerable.Range(1, 30).Select(i => $"甲{i:00}乙"));
        var doc = "第一段落文本内容。\n\n" + filler + "\n\n第三段落文本内容。\n";
        var viewer = new MarkdownViewer { Markdown = doc, Width = 500 };
        var window = new Window { Width = 600, Height = 400, Content = viewer };
        window.Show();
        try
        {
            for (var pass = 0; pass < 30; pass++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var target = viewer.GetVisualDescendants().OfType<MarkdownTextSegmentView>()
                .First(seg => seg.PlainText.Length > 50);
            var host = (Visual)typeof(MarkdownViewer).GetField("_documentHost",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(viewer)!;
            var controller = (CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownSelectionController)typeof(MarkdownViewer)
                .GetField("_selectionController", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(viewer)!;

            var origin = target.TranslatePoint(new Point(0, 0), host)!.Value;
            Assert.True(controller.Begin(new Point(origin.X + 2, origin.Y + 10)));
            Assert.True(controller.Extend(new Point(origin.X + 60, origin.Y + target.Bounds.Height - 10)));

            var selected = controller.SelectedText;
            
            Assert.StartsWith(filler[..6], selected, StringComparison.Ordinal);
            Assert.True(selected.Length < filler.Length - 2, $"选区不应钳到段尾：{selected.Length}/{filler.Length}");
            Assert.True(selected.Length > 10);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

    [Fact]
    public void TableCrossCellSelection_JoinsByRowAndLine() => platform.Run(() =>
    {
        
        var doc = "| 实体 | 说明 | 基数 |\n| --- | --- | --- |\n| Vex | 桌面文档工作台 | 1 |\n| Avalonia | 跨平台 UI 框架 | N |\n";
        var viewer = new MarkdownViewer { Markdown = doc, Width = 950 };
        viewer.TableToolsFactory = (_, _) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { new TextBlock { Text = "复制 Markdown" } },
        };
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
            var controller = (CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownSelectionController)typeof(MarkdownViewer)
                .GetField("_selectionController", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(viewer)!;

            var grid = viewer.GetVisualDescendants().OfType<MarkdownTableGrid>().First();
            var cells = grid.Children.OfType<Border>()
                .OrderBy(Grid.GetRow).ThenBy(Grid.GetColumn).ToList();
            Assert.Equal(9, cells.Count);

            Point Center(Control c, double dx) => c.TranslatePoint(new Point(0, 0), host)!.Value
                + new Vector(Math.Max(2, dx), c.Bounds.Height / 2);

            
            Assert.True(controller.Begin(Center(cells[3], 1)));
            Assert.True(controller.Extend(Center(cells[5], 30)));
            Assert.Equal("Vex\t桌面文档工作台\t1", controller.SelectedText);

            
            Assert.True(controller.Begin(Center(cells[3], 1)));
            Assert.True(controller.Extend(Center(cells[7], 20)));
            Assert.StartsWith("Vex\t桌面文档工作台\t1\nAvalonia\t跨", controller.SelectedText, StringComparison.Ordinal);

            
            Assert.True(controller.Begin(Center(cells[0], 1)));
            Assert.True(controller.Extend(Center(cells[1], 40)));
            Assert.StartsWith("实体\t说明", controller.SelectedText, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

    [Fact]
    public void VirtualizedDocument_Table_DragSelectsByCellBorders() => platform.Run(() =>
    {
        
        
        
        
        var filler = string.Join("\n\n", Enumerable.Range(1, 50).Select(i => $"第 {i} 段铺垫内容，触发块虚拟化。"));
        var doc = "| 状态 | 归属 | 说明 |\n| --- | --- | --- |\n| 面板结构 | Canvas.xml | 引擎消费 |\n| 字段生效 | 内联属性 | 读内联生效 |\n\n" + filler;
        var viewer = new MarkdownViewer { Markdown = doc, Width = 950 };
        
        viewer.TableToolsFactory = (_, _) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { new TextBlock { Text = "复制 Markdown" } },
        };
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
            var controller = (CodeWF.Avalonia.Markdown.Shared.Rendering.MarkdownSelectionController)typeof(MarkdownViewer)
                .GetField("_selectionController", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(viewer)!;

            
            var deferred = viewer.GetVisualDescendants()
                .FirstOrDefault(c => c.GetType().Name == "DeferredMarkdownBlock");
            Assert.NotNull(deferred);

            
            var blocksField = typeof(MarkdownSelectionController).GetField("_blocks",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var blocks = (System.Collections.Generic.IReadOnlyList<MarkdownSelectionBlock>)blocksField.GetValue(controller)!;
            var tableBlocks = blocks.Where(b => b.PlainText is "状态" or "面板结构" or "字段生效").ToList();
            Assert.True(tableBlocks.Count >= 3, $"表格子块未按单元格注册：{string.Join(",", blocks.Take(9).Select(b => b.PlainText))}");
            Assert.Contains(tableBlocks, b => b.Row >= 0 && b.Col >= 0);

            
            
            var grid = viewer.GetVisualDescendants().OfType<Grid>().First(g => g.Classes.Contains("MdTable"));
            var cells = grid.Children.OfType<Border>().OrderBy(Grid.GetRow).ThenBy(Grid.GetColumn).ToList();
            Point Center(Control control) => control.TranslatePoint(new Point(0, 0), host)!.Value
                + new Vector(control.Bounds.Width / 2, control.Bounds.Height / 2);
            Assert.True(controller.Begin(Center(cells[3])));
            Assert.True(controller.Extend(Center(cells[7])));
            var selected = controller.SelectedText;
            Assert.Contains("Canvas.xml", selected);
            Assert.Contains("引擎消费", selected);
            Assert.Contains("字段生效", selected);
            
            Assert.Contains("Canvas.xml\t引擎消费", selected);
            Assert.Contains("\n字段生效", selected);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    });

        private static string ResolveRepositoryPath(string relativePath,
        [System.Runtime.CompilerServices.CallerFilePath] string testFile = "") =>
        System.IO.Path.GetFullPath(System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(testFile)!, "..", "..", relativePath));
}
