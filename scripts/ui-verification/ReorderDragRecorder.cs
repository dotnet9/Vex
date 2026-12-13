using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

namespace UiVerification;

/// <summary>
/// 博文素材 + 交互回归：块拖拽排序的真鼠标事件全程——悬停出把手、按下接管指针循环、
/// 插入指示线跟随（块中线分上下半）、松手落位、Ctrl+Z 整篇还原。每个关键状态落一张
/// 稳定命名的 PNG（漫画分镜底图），同时编码 GIF；断言钉三条不变量：把手悬停可见、
/// 落位后文档顺序改变、撤销后顺序与文本完全还原。输出：{output}/record-reorder/*。
/// </summary>
internal static class ReorderDragRecorder
{
    /// <summary>四块一组的演示文档：引用/代码/列表项/段落，重排跳三行、肉眼可辨。</summary>
    private const string DemoDocument =
        "> 引用：传感器在线，链路稳定。\n\n"
        + "```csharp\nvar sample = ReadChannel(0);\n```\n\n"
        + "- 采样通道一\n\n"
        + "- 采样通道二\n\n"
        + "以上配置均可按通道覆盖。";

    public static void Run(MainWindow window, MainWindowViewModel vm, string output)
    {
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        void Frame()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        window.Width = 1000;
        window.Height = 640;
        vm.Workbench.SelectLayout("instant");
        Frame();

        var editor = window.GetVisualDescendants().OfType<MarkdownLiveEditorView>().FirstOrDefault()
            ?? throw new InvalidOperationException("即时编辑视图未找到（instant 布局未生效？）");
        editor.SetText(DemoDocument);
        Frame(); Frame();
        var baseline = (editor.Text ?? string.Empty).Replace("\r\n", "\n");

        var blockViews = editor.GetVisualDescendants()
            .Where(candidate => candidate.GetType().Name == "MarkdownBlockView")
            .OrderBy(candidate => candidate.TranslatePoint(default, window)?.Y ?? 0)
            .ToList();
        Check(blockViews.Count == 5, $"演示文档 5 块就位（实际 {blockViews.Count}）");
        var quoteView = blockViews[0];

        Point Center(Visual visual) => visual.TranslatePoint(
            new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), window)!.Value;

        Button? FindGrip() => editor.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(candidate => candidate.Classes.Contains("md-block-grip") && candidate.IsEffectivelyVisible);

        var folder = Path.Combine(output, "record-reorder");
        Directory.CreateDirectory(folder);

        void Capture(string name)
        {
            Frame();
            using var bitmap = window.CaptureRenderedFrame() ?? throw new InvalidOperationException($"演示帧缺失：{name}");
            using var stream = File.Create(Path.Combine(folder, name + ".png"));
            bitmap.Save(stream);
        }

        // 1) 悬停引用块：把手 ⠿ 出现在右上角（非编辑态 + 非图表块才可见）。
        //    把手必须挂在可视树上：SetDisplay 的显示面切换曾把它 Clear 掉且不补回，
        //    悬停时 IsVisible 照常置真、界面上却永远不出现（出生即病，此处钉死）。
        window.MouseMove(Center(quoteView));
        Frame(); Frame();
        var grip = FindGrip() ?? throw new InvalidOperationException("悬停后拖拽把手未显示（可见或未挂树）");
        Check(grip.IsAttachedToVisualTree(), "拖拽把手挂在可视树上");
        Capture("1-grip-hover");

        // 2) 按下把手：宿主接管指针循环（Capture 到把手），指示线出现在容器覆盖层。
        var gripCenter = Center(grip);
        window.MouseDown(gripCenter, MouseButton.Left);
        Frame();
        var indicator = FindIndicator(editor);
        Check(indicator is not null && indicator.IsEffectivelyVisible && Math.Abs(indicator.Bounds.Height - 2) < .5,
            "按下后两像素插入指示线实际显示在覆盖层");
        Capture("2-press");

        // 3) 拖动：指示线随「块中线」规则移动——先越过代码块中线，再停在列表末项与
        //    段落之间（insertBefore=4）。
        var listLast = blockViews[3];
        var paragraph = blockViews[4];
        var listBottom = listLast.TranslatePoint(default, window)!.Value.Y + listLast.Bounds.Height;
        var paragraphMiddle = Center(paragraph).Y;
        var targetY = (listBottom + paragraphMiddle) / 2;
        var midY = Center(blockViews[1]).Y;
        window.MouseMove(new Point(gripCenter.X, midY));
        Frame();
        Capture("3-drag-mid");
        window.MouseMove(new Point(gripCenter.X, targetY));
        Frame(); Frame();
        var expectedIndicatorY = paragraph.TranslatePoint(default, window)!.Value.Y - 1;
        var actualIndicatorY = indicator!.TranslatePoint(default, window)!.Value.Y;
        Check(Math.Abs(actualIndicatorY - expectedIndicatorY) < 2,
            $"插入指示线跟随指针并停在目标段落上方：actual={actualIndicatorY:0.0}, expected={expectedIndicatorY:0.0}");
        Capture("4-drag-target");

        // 4) 松手落位：引用移到列表之后（跳三行）。断言按内容出现顺序，不依赖
        //    序列化的分隔细节（行距/前导空行随排版缓存实现变）。
        window.MouseUp(new Point(gripCenter.X, targetY), MouseButton.Left);
        Frame(); Frame();
        Check(IndicatorCount(editor) == 0, "松手后指示线撤出覆盖层");
        var reordered = (editor.Text ?? string.Empty).Replace("\r\n", "\n");
        int PosOf(string marker) => reordered.IndexOf(marker, StringComparison.Ordinal);
        var codePos = PosOf("```csharp");
        var listPos = PosOf("采样通道二");
        var quotePos = PosOf("引用：传感器在线");
        var paraPos = PosOf("以上配置");
        Check(codePos >= 0 && codePos < listPos && listPos < quotePos && quotePos < paraPos,
            "落位后顺序：代码 → 列表 → 引用 → 段落（引用跳过两块）");
        var modelText = (vm.Markdown ?? string.Empty).Replace("\r\n", "\n");
        var modelCodePos = modelText.IndexOf("```csharp", StringComparison.Ordinal);
        var modelListPos = modelText.IndexOf("采样通道二", StringComparison.Ordinal);
        var modelQuotePos = modelText.IndexOf("引用：传感器在线", StringComparison.Ordinal);
        Check(modelCodePos >= 0 && modelListPos > modelCodePos && modelQuotePos > modelListPos
              && modelText.IndexOf("以上配置", StringComparison.Ordinal) > modelQuotePos
              && modelText == reordered,
            "拖拽排序同步提交到文档模型，视图与源码顺序完全一致");
        Capture("5-dropped");

        // 5) Ctrl+Z：撤销栈弹出落位前快照，整篇还原（与载入时的规范化文本逐字节一致）。
        editor.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Source = editor,
            KeyModifiers = KeyModifiers.Control,
            Key = Key.Z,
        });
        Frame(); Frame();
        var restored = (editor.Text ?? string.Empty).Replace("\r\n", "\n");
        Check(restored == baseline && (vm.Markdown ?? string.Empty).Replace("\r\n", "\n") == baseline,
            "Ctrl+Z 后视图与文档模型都逐字节恢复载入时文本");
        Capture("6-undone");

        // 动图：六状态连播（每帧 3 次，约 1.8 秒）。
        var loop = new List<string>();
        foreach (var name in new[] { "1-grip-hover", "2-press", "3-drag-mid", "4-drag-target", "5-dropped", "6-undone" })
        {
            for (var repeat = 0; repeat < 3; repeat++)
            {
                loop.Add(Path.Combine(folder, name + ".png"));
            }
        }
        DemoGifRecorder.EncodeGif(loop, Path.Combine(folder, "reorder.gif"));
        Console.WriteLine($"GIF {Path.Combine(folder, "reorder.gif")} frames={loop.Count}");
        Console.WriteLine("PASS reorder drag probe complete");
    }

    /// <summary>容器覆盖层上的指示线数量（按下出线、松手撤线的直接证据）。</summary>
    private static Avalonia.Controls.Canvas? IndicatorHost(MarkdownLiveEditorView editor) =>
        editor.GetType().GetField("_reorderIndicatorHost",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
        .GetValue(editor) as Avalonia.Controls.Canvas;

    private static Control? FindIndicator(MarkdownLiveEditorView editor) =>
        IndicatorHost(editor)?.Children.OfType<Control>().SingleOrDefault();

    private static int IndicatorCount(MarkdownLiveEditorView editor) =>
        IndicatorHost(editor)?.Children.Count ?? -1;
}
