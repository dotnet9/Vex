using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

internal static class TableSelectionVerification
{
        public static void Run(MainWindow window, string output)
    {
        var vm = (MainWindowViewModel)window.DataContext!;
        window.Width = 1280;
        window.Height = 820;
        vm.Workbench.SelectLayout("read");

        void Render()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        void Check([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }

        var viewer = window.Workspace.FindControl<Control>("PreviewGuideTarget")!
            .FindControl<MarkdownViewer>("PreviewMarkdownViewer")!;

        var filler = string.Join("\n\n", Enumerable.Range(1, 60).Select(i => $"第 {i} 段铺垫内容，用于触发块虚拟化窗口化宿主。"));
        var tableDoc = """
            | 状态 | 归属 | 说明 |
            | --- | --- | --- |
            | **面板结构** | Canvas.xml | [引擎消费](https://example.com) |
            | `字段生效` | *Canvas.xml 内联属性* | 引擎读内联即生效 |
            """ + "\n\n" + filler;
        vm.Markdown = tableDoc;
        for (var i = 0; i < 30; i++) Render();
        Check(viewer.GetVisualDescendants().OfType<Grid>().Any(g => g.Classes.Contains("MdTable")),
            "Long virtualized document renders its table");

        
        DragCells(window, viewer, "virtualized-table");
        Check(viewer.HasSelection, "Virtualized real-shell drag over table produces a selection");
        Check(viewer.SelectedText.Contains("引擎消费") && viewer.SelectedText.Contains("字段生效"),
            "Virtualized table selection spans styled cells with correct joins");

        
        var scroll = viewer.GetVisualAncestors().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        for (var i = 0; i < 25; i++) Render();
        scroll.Offset = default;
        for (var i = 0; i < 25; i++) Render();
        DragCells(window, viewer, "table-after-roundtrip");
        Check(viewer.HasSelection, "Table drag still selects after scroll away and back");
        Check(viewer.SelectedText.Contains("引擎消费"), "Post-roundtrip table selection keeps styled cell text");

        
        vm.Markdown = """
            | 状态 | 归属 | 说明 |
            | --- | --- | --- |
            | **面板结构** | Canvas.xml | 引擎消费 |
            """ + "\n\n" + "结尾段落。";
        for (var i = 0; i < 30; i++) Render();
        DragCells(window, viewer, "short-table");
        Check(viewer.HasSelection, "Short real-shell drag over table produces a selection");
        
        Check(viewer.SelectedText.Contains("Canvas.xml") && viewer.SelectedText.Contains("引擎消费"),
            "Short table selection spans styled cell text across cells");

        window.CaptureRenderedFrame()?.Save(Path.Combine(output, "table-selection.png"));
    }

        private static void DragCells(Window window, MarkdownViewer viewer, string tag)
    {
        var grid = viewer.GetVisualDescendants().OfType<Grid>()
            .FirstOrDefault(g => g.Classes.Contains("MdTable"))
            ?? throw new InvalidOperationException($"[{tag}] table grid not realized");
        var cells = grid.Children.OfType<Border>().OrderBy(Grid.GetRow).ThenBy(Grid.GetColumn).ToList();
        var anchor = cells[3];
        var tail = cells[^1];
        Point Center(Control control) => control.TranslatePoint(new Point(0, 0), window)!.Value
            + new Vector(control.Bounds.Width / 2, control.Bounds.Height / 2);

        var press = Center(anchor);
        var release = Center(tail);
        window.MouseMove(press, RawInputModifiers.None);
        window.MouseDown(press, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        for (var step = 1; step <= 6; step++)
        {
            var point = new Point(
                press.X + (release.X - press.X) * step / 6,
                press.Y + (release.Y - press.Y) * step / 6);
            window.MouseMove(point, RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }

        window.MouseUp(release, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();
        Console.WriteLine($"[{tag}] hasSelection={viewer.HasSelection} firstLine='{viewer.SelectedText.Split('\n')[0]}'");
    }
}
