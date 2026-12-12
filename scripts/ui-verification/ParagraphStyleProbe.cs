using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;

/// <summary>
/// 普通段落点击样式保真探针（2026-12-02 用户反馈「点击不要变样式」）：
/// 点击前后采样段视图（渲染）与编辑框（编辑）的字号/字族/字重/行高/前景，
/// 逐项对比——差异项即「变样式」的实锤来源。只诊断不拦截，输出供修复对齐。
/// </summary>
internal static class ParagraphStyleProbe
{
    public static void Run(VerificationVexApp app, MainWindow window, string output)
    {
        void Render() { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        void Shot(string name)
        {
            using var frame = window.CaptureRenderedFrame();
            frame?.Save(System.IO.Path.Combine(output, name + ".png"), new PngBitmapEncoderOptions());
        }
        var vm = (MainWindowViewModel)window.DataContext!;
        window.Width = 1440; window.Height = 948; Render();

        var docPath = System.IO.Path.Combine(output, "style-probe.md");
        System.IO.File.WriteAllText(docPath, """
    ## 同步按钮的四种命运

    GitHub Desktop 的 push-pull 按钮只占一个位置，语义随状态变。Vex 把这套语义收成一个枚举加一条判定链，四态互斥、每次只显示一个动作。
    """);
        var load = vm.OpenStartupDocumentAsync([docPath]);
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!load.IsCompleted && DateTime.UtcNow < deadline) { Render(); Thread.Sleep(10); }
        vm.Workbench.SelectLayout("instant");
        Render(); Thread.Sleep(400); Render();

        var live = window.Workspace.GetVisualDescendants()
            .FirstOrDefault(c => c.GetType().Name == "MarkdownInstantView");
        var paragraphBlock = live!.GetVisualDescendants()
            .Where(c => c.GetType().Name == "MarkdownBlockView").OfType<Control>()
            .FirstOrDefault(b => b.GetVisualDescendants()
                .Any(c => c.GetType().Name == "MarkdownTextSegmentView"
                    && ((CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView)c).PlainText.Contains("push-pull")));
        if (paragraphBlock is null)
        {
            Console.WriteLine("STYLE-PROBE: paragraph block not found");
            return;
        }

        static string Dump(Avalonia.Visual c, string label)
        {
            var segment = c as CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView;
            var fontSize = segment?.FontSize ?? c.GetValue(TextBlock.FontSizeProperty);
            var fontWeight = segment?.FontWeight ?? c.GetValue(TextBlock.FontWeightProperty);
            var fontStyle = segment?.FontStyle ?? c.GetValue(TextBlock.FontStyleProperty);
            var lineHeight = segment?.LineHeight ?? c.GetValue(TextBlock.LineHeightProperty);
            return $"{label}: fs={fontSize:0.0} ff={c.GetValue(TextBlock.FontFamilyProperty).Name} fw={fontWeight} style={fontStyle} lh={lineHeight:0.0} fg={(c.GetValue(TextBlock.ForegroundProperty) as SolidColorBrush)?.Color} ta={c.GetValue(TextBlock.TextAlignmentProperty)} margin={(c is Control cc ? cc.Margin : default)}";
        }

        var segment = paragraphBlock.GetVisualDescendants()
            .First(c => c.GetType().Name == "MarkdownTextSegmentView");
        Console.WriteLine("BEFORE " + Dump(segment, "segment"));
        // 字号来源链：viewer.ParagraphFontSize（宿主设置）vs options.FontSize vs 编辑框构造 _runFontSize
        var viewer = paragraphBlock.GetVisualAncestors().OfType<CodeWF.Avalonia.Markdown.Controls.MarkdownViewer>().FirstOrDefault();
        Console.WriteLine($"  viewer.ParagraphFontSize={viewer?.GetValue(CodeWF.Avalonia.Markdown.Controls.MarkdownViewer.ParagraphFontSizeProperty)} viewer.FontSize={viewer?.FontSize}");
        var runFontSize = paragraphBlock.GetType().GetField("_runFontSize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(paragraphBlock);
        Console.WriteLine($"  block._runFontSize={runFontSize}");

        Shot("style-probe-before");
        var point = paragraphBlock.TranslatePoint(new Point(60, paragraphBlock.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("block unmapped");
        window.MouseMove(point, RawInputModifiers.None); Render();
        window.MouseDown(point, MouseButton.Left); Render();
        window.MouseUp(point, MouseButton.Left); Render();
        Thread.Sleep(300); Render();

        var editor = paragraphBlock.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        if (editor is null) { Console.WriteLine("STYLE-PROBE: editor not found after click"); return; }
        Console.WriteLine("AFTER  " + Dump(editor, "editor"));
        if (segment is CodeWF.Avalonia.Markdown.Rendering.MarkdownTextSegmentView segmentStyle)
        {
            var expectedLineHeight = double.IsFinite(segmentStyle.LineHeight)
                ? segmentStyle.LineHeight
                : viewer?.GetValue(CodeWF.Avalonia.Markdown.Controls.MarkdownViewer.ParagraphLineHeightProperty) ?? double.NaN;
            void Check(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException(message);
                Console.WriteLine("PASS " + message);
            }
            Check(Math.Abs(editor.FontSize - segmentStyle.FontSize) < .01,
                $"Click preserves rendered font size ({segmentStyle.FontSize:0.0}px)");
            Check(editor.FontWeight == segmentStyle.FontWeight,
                "Click preserves rendered font weight");
            Check(editor.FontStyle == segmentStyle.FontStyle,
                "Click preserves rendered font style");
            Check(editor.FontFamily.Name == segmentStyle.FontFamily.Name,
                "Click preserves rendered font family");
            Check(editor.TextAlignment == segmentStyle.TextAlignment,
                "Click preserves rendered text alignment");
            Check(double.IsFinite(expectedLineHeight) && Math.Abs(editor.LineHeight - expectedLineHeight) < .01,
                $"Click preserves rendered line height ({expectedLineHeight:0.0}px)");
        }
        Console.WriteLine($"GEOMETRY segment bounds={segment.Bounds.Width:0.0}x{segment.Bounds.Height:0.0} editorBounds={editor.Bounds.Width:0.0}x{editor.Bounds.Height:0.0} editorWidth={editor.Width:0.0}");
        // 两个引擎的第一行断点宽度对比（找换行差异的来源）
        var segLayout = segment.GetType().GetField("_layout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(segment);
        if (segLayout is not null)
        {
            var segTextLines = segLayout.GetType().GetProperty("TextLines")?.GetValue(segLayout)
                ?? segLayout.GetType().GetField("_textLines", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(segLayout);
            Console.WriteLine($"  segTextLines type={segTextLines?.GetType().Name ?? "null"}");
        Console.WriteLine($"  seg.FontSize={segment.GetValue(TextBlock.FontSizeProperty)} seg.dirty={segment.GetType().GetField("_contentDirty", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(segment)}");
        var segRuns = segment.GetType().GetField("_runs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(segment) as System.Collections.IEnumerable;
        if (segRuns is not null)
        {
            var runList = segRuns.Cast<object>().ToList();
            Console.WriteLine($"  segRuns count={runList.Count}");
            foreach (var r in runList.Take(5))
            {
                var p = r.GetType().GetField("Item2")?.GetValue(r) as Avalonia.Media.TextFormatting.GenericTextRunProperties;
                var t = (string?)(r.GetType().GetField("Item1")?.GetValue(r) ?? r.GetType().GetProperty("Item1")?.GetValue(r));
                Console.WriteLine($"    run em={p?.FontRenderingEmSize:0.0} tf={p?.Typeface.FontFamily.Name} weight={p?.Typeface.Weight} len={t?.Length}");
            }
        }
            if (segTextLines is System.Collections.IEnumerable segEnum)
            {
                var li = 0;
                foreach (var line in segEnum.Cast<object>().Take(3))
                {
                    var lineType = line?.GetType();
                    var w = lineType?.GetProperty("Width")?.GetValue(line) ?? lineType?.GetField("Width", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(line);
                    var len = lineType?.GetProperty("Length")?.GetValue(line) ?? lineType?.GetField("Length", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(line);
                    var first = lineType?.GetProperty("FirstTextSourceIndex")?.GetValue(line);
                    Console.WriteLine($"    segLine[{li}] width={w} len={len} firstIdx={first}");
                    li++;
                }
            }
        }
        var edPresenter = editor.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.TextPresenter>().FirstOrDefault();
        var segTextProp = segment.GetType().GetField("_content", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(segment);
        var segText = segTextProp?.GetType().GetProperty("Text")?.GetValue(segTextProp)?.ToString()
                      ?? segTextProp?.ToString();
        Console.WriteLine($"  segTextLen={segText?.Length ?? -1} editorTextLen={editor.Text?.Length ?? -1} equal={segText == editor.Text}");
        // 裁决实验：TextFormatter 直接排同文本（与 IncrementalTextLayout 内部同路径），969 宽
        if (segText is not null)
        {
            var tf2 = new Typeface("Microsoft YaHei UI");
            var props = new Avalonia.Media.TextFormatting.GenericTextParagraphProperties(
                FlowDirection.LeftToRight, TextAlignment.Left, true, false,
                new Avalonia.Media.TextFormatting.GenericTextRunProperties(tf2, fontRenderingEmSize: 14),
                TextWrapping.Wrap, double.NaN, 0, 0);
            var source = new ProbeTextSource(segText, new Avalonia.Media.TextFormatting.GenericTextRunProperties(tf2, fontRenderingEmSize: 14));
            var tl = Avalonia.Media.TextFormatting.TextFormatter.Current.FormatLine(source, 0, 969, props, null) ?? throw new InvalidOperationException("tl null");
            Console.WriteLine($"  formatter969 line1 width={tl.Width:0.0} len={tl.Length} hasBreak={tl.TextLineBreak is not null}");
            var tl2 = Avalonia.Media.TextFormatting.TextFormatter.Current.FormatLine(source, tl.Length, 969, props, null);
            if (tl2 is null) { Console.WriteLine("  formatter969 line2 = null (one line)"); }

        }
        // IncrementalTextLayout 直接排同文本（段视图完全同路径裁决）
        try
        {
            var inc = new CodeWF.Avalonia.Markdown.Rendering.IncrementalTextLayout();
            var runProps2 = new Avalonia.Media.TextFormatting.GenericTextRunProperties(new Typeface("Microsoft YaHei UI"), fontRenderingEmSize: 14);
            var fixedProps = new Avalonia.Media.TextFormatting.GenericTextParagraphProperties(runProps2, TextAlignment.Left, TextWrapping.Wrap, double.NaN);
            var naturalProps = new Avalonia.Media.TextFormatting.GenericTextParagraphProperties(runProps2, TextAlignment.Left, TextWrapping.Wrap);
            inc.Format(new ProbeTextSource(segText!, runProps2), segText!.Length, 969, fixedProps, naturalProps, 0, null);
            Console.WriteLine($"  incLayout lines={inc.TextLines.Count} widths={string.Join(",", inc.TextLines.Take(3).Select(l => l.Width.ToString("0.0")))} height={inc.Height:0.0}");
        }
        catch (Exception ex) { Console.WriteLine("  incLayout fail: " + ex.Message); }
        // 官方 TextLayout 独立排一次同文本（969 宽），看官方引擎自己断几行
        if (segText is not null)
        {
            var tf = new Typeface("Microsoft YaHei UI");
            var refLayout = new Avalonia.Media.TextFormatting.TextLayout(
                segText, tf, 14, Brushes.Black, TextAlignment.Left, TextWrapping.Wrap, null, null,
                FlowDirection.LeftToRight, 969, double.PositiveInfinity, 30.4, 0,
                0, null, null);
            Console.WriteLine($"  refLayout lines={refLayout.TextLines.Count} widths={string.Join(",", refLayout.TextLines.Take(3).Select(l => l.Width.ToString("0.0")))}");
        }
        Console.WriteLine($"  segHead='{segText?[..Math.Min(30, segText?.Length ?? 0)]}' edHead='{editor.Text?[..Math.Min(30, editor.Text?.Length ?? 0)]}'");
        if (edPresenter is not null)
        {
            Console.WriteLine($"  edPresenter LetterSpacing={edPresenter.LetterSpacing} FontFeatures={(edPresenter.FontFeatures is null ? "null" : "set")} LineHeight={edPresenter.LineHeight} TextWrapping={edPresenter.TextWrapping}");
        }
        if (edPresenter?.TextLayout is { } edLayout)
        {
            foreach (var line in edLayout.TextLines.Take(3))
                Console.WriteLine($"    edLine width={line.Width} height={line.Height} trailing={line.WidthIncludingTrailingWhitespace}");
        }
        foreach (var anc in segment.GetVisualAncestors().OfType<Control>().Take(5))
            Console.WriteLine($"  anc {anc.GetType().Name} w={anc.Bounds.Width:0.0} margin={anc.Margin}");
        Console.WriteLine($"AFTER  editor lineHeightSet={editor.LineHeight:0.0} boundsH={editor.Bounds.Height:0.0}");
        // 编辑后段视图可能仍存在（隐身态），一并采样对照
        var segmentAfter = paragraphBlock.GetVisualDescendants()
            .OfType<Control>().FirstOrDefault(c => c.GetType().Name == "MarkdownTextSegmentView");
        if (segmentAfter is not null) Console.WriteLine("AFTER  " + Dump(segmentAfter, "segment"));
        Shot("paragraph-style-before-after");
        Console.WriteLine("STYLE-PROBE DONE");
    }
}

/// <summary>裁决实验用单 run 文本源。</summary>
internal sealed class ProbeTextSource(string text, Avalonia.Media.TextFormatting.GenericTextRunProperties props)
    : Avalonia.Media.TextFormatting.ITextSource
{
    public Avalonia.Media.TextFormatting.TextRun? GetTextRun(int textSourceIndex)
        => textSourceIndex < text.Length
            ? new Avalonia.Media.TextFormatting.TextCharacters(text.AsMemory(textSourceIndex), props)
            : null;
}
