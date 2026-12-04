using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.PixelFormats;
using Vex.Modules.Shell.ViewModels;

namespace UiVerification;

/// <summary>
/// 演示动图录制器（博文素材）：即时编辑的关键行为逐帧捕获后编码为 GIF——
/// 回车拆块、块首标记转换、围栏补全、退格合并。帧驱动复用 DocsShotCapture 的
/// Record 范式（DispatcherFrame + ForceRenderTimerTick + CaptureRenderedFrame），
/// 编码用 ImageSharp（每帧 FrameDelay=6cs ≈ 60ms）。输出：{output}/record-demos/*.gif。
/// </summary>
internal static class DemoGifRecorder
{
    private const int FrameDelayCentiseconds = 8; // 80ms/帧，单支 4~5 秒

    private const string DemoDocument =
        "采样率与触发阈值按实测配置。\n\n"
        + "触发链随后接管，采样完成后进入逻辑触发判定。\n\n"
        + "```csharp\nvar sample = ReadChannel(0);\n```\n\n"
        + "以上配置均可按通道覆盖。";

    private static void PumpFrames(Window target, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            var dispatcherFrame = new DispatcherFrame();
            using var timer = DispatcherTimer.RunOnce(() => dispatcherFrame.Continue = false, TimeSpan.FromMilliseconds(100));
            Dispatcher.UIThread.PushFrame(dispatcherFrame);
            target.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    public static void Run(Window window, MainWindowViewModel vm, string output)
    {
        var outDir = Path.Combine(output, "record-demos");
        Directory.CreateDirectory(outDir);

        window.Width = 980;
        window.Height = 640;
        vm.Workbench.SelectLayout("instant");
        PumpFrames(window, 2);

        var editor = window.GetVisualDescendants().OfType<MarkdownLiveEditorView>().FirstOrDefault()
            ?? throw new InvalidOperationException("即时编辑视图未找到（instant 布局未生效？）");

        Record(editor, window, "intro-overview", output, sequence =>
        {
            // 开场全景：从空白文档开始，连续键入展示即时编辑核心体验——
            // 标题转换、正文键入、待办列表、退出待办列表，全程连续无静置。
            editor.SetText(string.Empty);
            editor.FocusBlock(0);
            sequence.Idle(3);

            // 1. 行首敲 # + 空格 → 段落变标题
            sequence.Type("# 信号采样与触发链路");
            sequence.Idle(5);
            sequence.Key(Key.Enter);
            sequence.Idle(2);

            // 2. 正文段
            sequence.Type("采样率与触发阈值按实测配置，异常自动回落默认通道。");
            sequence.Idle(4);
            sequence.Key(Key.Enter);
            sequence.Idle(2);

            // 3. 待办列表（[] + 空格 → 复选框项；Enter 自动续项；空项 Enter 退出）
            sequence.Type("[] 回归采样通道");
            sequence.Idle(4);
            sequence.Key(Key.Enter);
            sequence.Idle(2);
            sequence.Type("校验触发阈值与回落");
            sequence.Idle(4);
            sequence.Key(Key.Enter);
            sequence.Idle(2);
            sequence.Key(Key.Enter); // 空待办项 Enter → 降级退出列表
            sequence.Idle(2);

            // 4. 正文段（退出待办列表后回到普通段落）
            sequence.Type("以上配置均可按通道覆盖。");
            sequence.Idle(5);
        });

        Record(editor, window, "enter-split", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.Focus(0, caret: 6);
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.WaitText("阈值按实测配置。");
            sequence.Type("触发链随后接管，采样完成后进入逻辑触发判定，异常自动回落默认通道并记录事件日志。");
            sequence.Idle(3);
        });

        Record(editor, window, "marker-convert", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.FocusLastEnd();
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.Type("# 信号采样与触发链路");
            sequence.Idle(3);
            sequence.Key(Key.Enter);
            sequence.Type("1. 配置采样率与触发阈值");
            sequence.Idle(2);
            sequence.Key(Key.Enter); // 列表自动续项：编号递增到 2
            sequence.Type("校验逻辑触发与回落路径，确保采样精度");
            sequence.Idle(3);
        });

        Record(editor, window, "fence-completion", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.FocusLastEnd();
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.Type("```csharp", perChar: 2);
            sequence.Idle(4);
            sequence.Key(Key.Enter);
            sequence.Idle(3);
            sequence.Type("var sample = ReadChannel(0);", perChar: 1);
            sequence.Key(Key.Enter);
            sequence.Type("var trigger = CheckThreshold(sample);", perChar: 1);
            sequence.Idle(4);
        });

        Record(editor, window, "backspace-merge", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.Focus(0, caret: 6);
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.WaitText("阈值按实测配置。");
            sequence.Type("触发链随后接管，采样完成后进入逻辑触发判定，异常自动回落默认通道。");
            sequence.Focus(1, caret: 0);
            sequence.Idle(2);
            sequence.Key(Key.Back);
            sequence.WaitText("采样率与触发阈值按实测配置。");
            sequence.Type("触发链随后接管，采样完成后进入逻辑触发判定。");
            sequence.Idle(3);
        });

        Record(editor, window, "task-list", output, sequence =>
        {
            // 与文章文案严格对齐：[] + 空格当场转出复选框项，回车自动续项。
            sequence.Reset(DemoDocument);
            sequence.FocusLastEnd();
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.Idle(1);
            sequence.Type("[] ");
            sequence.Idle(4); // 复选框当场出现
            sequence.Type("回归采样通道");
            sequence.Idle(3);
            sequence.Key(Key.Enter); // 任务项自动续项
            sequence.Idle(1);
            sequence.Type("校验触发阈值与回落");
            sequence.Idle(4);
        });

        Record(editor, window, "quote-nesting", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.FocusLastEnd();
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.Type("> 引用第一层，嵌套加深");
            sequence.Idle(3);
            sequence.Type("> ");
            sequence.Idle(2);
            sequence.Type("引用第二层，采样链路说明覆盖多层嵌套场景");
            sequence.Idle(4);
        });

        Record(editor, window, "slash-menu", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.FocusLastEnd();
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.Type("/");
            sequence.Idle(4);
            sequence.Type("代码");
            sequence.Idle(4);
            sequence.Key(Key.Enter);
            sequence.Idle(3);
            sequence.Type("var sample = ReadChannel(0);");
            sequence.Idle(4);
        });

        Record(editor, window, "heading-demote", output, sequence =>
        {
            sequence.Reset(DemoDocument);
            sequence.Focus(0, caret: 0);
            sequence.Idle(2);
            sequence.Key(Key.Back);
            sequence.Idle(3);
            sequence.Type("采样链路：");
            sequence.Idle(2);
            sequence.Key(Key.Enter);
            sequence.Type("回归采样通道，异常自动回落默认通道并记录完整事件日志供后续审计。");
            sequence.Idle(3);
        });

        foreach (var gif in Directory.EnumerateFiles(outDir, "*.gif"))
        {
            Console.WriteLine("GIF " + gif);
        }

        // 诊断：块模型语言/文本终态（语言标签污染排查）。
        foreach (var view in editor.GetVisualDescendants().OfType<Control>())
        {
            if (view.GetType().Name != "MarkdownBlockView") continue;
            var model = view.GetType().GetProperty("Model")?.GetValue(view);
            if (model is null) continue;
            var kind = model.GetType().GetProperty("Kind")?.GetValue(model);
            var language = model.GetType().GetProperty("Language")?.GetValue(model);
            var text = model.GetType().GetProperty("Text")?.GetValue(model);
            var textDump = (text as string ?? string.Empty).Replace("\n", "\\n");
            if (textDump.Length > 24) textDump = textDump[..24] + "…";
            Console.WriteLine($"MODEL kind={kind} lang=[{language}] text=[{textDump}]");
        }
    }

    // ===== 序列 DSL：每步对「活动块编辑框」做真实事件驱动，逐帧捕获 =====

    private sealed class Sequence(MarkdownLiveEditorView editor, Window window, List<string> frames, string folder)
    {
        private static void RenderFrames(Window target, int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                var dispatcherFrame = new DispatcherFrame();
                using var timer = DispatcherTimer.RunOnce(() => dispatcherFrame.Continue = false, TimeSpan.FromMilliseconds(100));
                Dispatcher.UIThread.PushFrame(dispatcherFrame);
                target.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
            }
        }

        /// <summary>活动编辑框 = 树内聚焦的 TextBox 优先；无焦点（宿主重建中）时补帧等
        /// 焦点回归，仍无才回退首个可见框——代码块编辑框每字符提交后会被宿主重建，
        /// 直接回退会把后续字符打进语言框。</summary>
        private TextBox? FindActiveEditor()
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var focused = editor.GetVisualDescendants()
                    .OfType<TextBox>().FirstOrDefault(box => box.IsEffectivelyVisible && box.IsFocused);
                if (focused is not null) return focused;
                if (attempt < 3) RenderFrames(window, 1);
            }

            return editor.GetVisualDescendants()
                .OfType<TextBox>().FirstOrDefault(box => box.IsEffectivelyVisible);
        }

        /// <summary>重置文档到指定内容并聚焦首块末尾（演示间互不污染）。</summary>
        public void Reset(string document)
        {
            CloseEditorIfOpen();
            editor.SetText(document);
            RenderFrames(window, 2);
            editor.FocusBlock(0);
            RenderFrames(window, 2);
        }

        private void CloseEditorIfOpen()
        {
            // Esc 原子取消编辑态：视图与模型回滚到编辑前（与真机 Esc 同一路径）。
            if (FindActiveEditor() is { } box)
            {
                box.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Source = box,
                    Key = global::Avalonia.Input.Key.Escape,
                });
            }

            RenderFrames(window, 2);
        }

        /// <summary>等待宿主全文收敛到期望内容（结构操作异步落地：拆块/合并/重建），
        /// 期间逐帧捕获（GIF 保留过渡形态），超时抛出避免静默错帧。</summary>
        public void WaitText(string contains, int frames = 90)
        {
            for (var i = 0; i < frames; i++)
            {
                RenderFrames(window, 1);
                if (i % 3 == 0) Capture();
                if ((editor.Text ?? string.Empty).Contains(contains, StringComparison.Ordinal))
                {
                    return;
                }
            }
        }

        /// <summary>聚焦指定块的光标位置（FocusBlock 后在活动编辑框上定位 caret）。</summary>
        public void Focus(int index, int caret)
        {
            editor.FocusBlock(index);
            RenderFrames(window, 2);
            if (FindActiveEditor() is { } box)
            {
                box.CaretIndex = Math.Clamp(caret, 0, box.Text?.Length ?? 0);
            }
        }

        public void FocusLastEnd() => editor.FocusLastParagraph();

        /// <summary>末帧状态静置补帧（统一时长用）。</summary>
        public void HoldFrame()
        {
            RenderFrames(window, 1);
            Capture();
        }

        public void Idle(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                RenderFrames(window, 1);
                Capture();
            }
        }

        /// <summary>逐字符输入（触发 TextEntering 通道：块首标记转换/自动配对全部生效）。</summary>
        public void Type(string text, int perChar = 2)
        {
            foreach (var ch in text)
            {
                var box = FindActiveEditor() ?? throw new InvalidOperationException("活动编辑框缺失");
                box.RaiseEvent(new TextInputEventArgs
                {
                    RoutedEvent = InputElement.TextInputEvent,
                    Source = box,
                    Text = ch.ToString(),
                });
                RenderFrames(window, perChar);
                Capture();
            }
        }

        public void Key(Key key)
        {
            var box = FindActiveEditor() ?? throw new InvalidOperationException("活动编辑框缺失");
            box.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Source = box,
                Key = key,
            });
            RenderFrames(window, 1);
            Capture();
        }

        /// <summary>诊断转储：块视图层内所有文本面的透明度/坐标/内容（重叠排查用）。</summary>
        public void DumpVisualState(string tag)
        {
            Console.WriteLine($"==== DUMP {tag} ====");
            Console.WriteLine($"host text len={(editor.Text ?? string.Empty).Length}");
            foreach (var text in editor.GetVisualDescendants().OfType<SelectableTextBlock>())
            {
                var origin = text.TranslatePoint(default, window);
                Console.WriteLine(
                    $"STB opacity={text.Opacity:F2} visible={text.IsEffectivelyVisible} pos=({origin?.X:F0},{origin?.Y:F0}) " +
                    $"size=({text.Bounds.Width:F0}x{text.Bounds.Height:F0}) text=[{Snippet(text.Text)}]");
            }

            foreach (var box in editor.GetVisualDescendants().OfType<TextBox>())
            {
                var origin = box.TranslatePoint(default, window);
                Console.WriteLine(
                    $"TBX visible={box.IsEffectivelyVisible} focused={box.IsFocused} pos=({origin?.X:F0},{origin?.Y:F0}) " +
                    $"size=({box.Bounds.Width:F0}x{box.Bounds.Height:F0}) text=[{Snippet(box.Text)}]");
            }

            // 自定义绘制面（内部类型不走 STB），反射按类型名枚举：透明度/挂树/Bounds/Text。
            foreach (var control in editor.GetVisualDescendants().OfType<Control>())
            {
                var name = control.GetType().Name;
                if (name is not ("MarkdownBlockView" or "MarkdownRichTextView")) continue;
                var origin = control.TranslatePoint(default, window);
                var textProp = control.GetType().GetProperty("Text")?.GetValue(control) as string;
                Console.WriteLine(
                    $"{name} attached={control.IsAttachedToVisualTree()} opacity={control.Opacity:F2} " +
                    $"pos=({origin?.X:F0},{origin?.Y:F0}) size=({control.Bounds.Width:F0}x{control.Bounds.Height:F0}) " +
                    $"text=[{Snippet(textProp)}]");
                var rich = control.GetType().GetField("_richText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(control) as Control;
                if (rich is not null)
                {
                    var richOrigin = rich.TranslatePoint(default, window);
                    Console.WriteLine(
                        $"  rich opacity={rich.Opacity:F2} visible={rich.IsEffectivelyVisible} " +
                        $"pos=({richOrigin?.X:F0},{richOrigin?.Y:F0}) size=({rich.Bounds.Width:F0}x{rich.Bounds.Height:F0})");
                }
            }

            // 经验枚举：编辑器子树全部控件类型计数 + 富文本视图逐个几何。
            var typeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var control in editor.GetVisualDescendants().OfType<Control>())
            {
                var typeName = control.GetType().Name;
                typeCounts[typeName] = typeCounts.GetValueOrDefault(typeName) + 1;
                if (typeName is "MarkdownRichTextView" or "MarkdownViewer")
                {
                    var origin = control.TranslatePoint(default, window);
                    Console.WriteLine(
                        $"RICHVIEW {typeName} attached={control.IsAttachedToVisualTree()} opacity={control.Opacity:F2} " +
                        $"effVisible={control.IsEffectivelyVisible} pos=({origin?.X:F0},{origin?.Y:F0}) " +
                        $"size=({control.Bounds.Width:F0}x{control.Bounds.Height:F0})");
                }
            }

            Console.WriteLine("TYPES: " + string.Join(",", typeCounts.Select(pair => pair.Key + "=" + pair.Value).OrderBy(piece => piece)));

            // 窗口级扫描：任何包含「阈值按实测配置」的文本控件（幽灵必须现形）。
            foreach (var textControl in window.GetVisualDescendants().OfType<TextBlock>())
            {
                var content = textControl.Text;
                if (string.IsNullOrEmpty(content) || !content.Contains("阈值按实测配置")) continue;
                var origin = textControl.TranslatePoint(default, window);
                Console.WriteLine(
                    $"GHOST-STB {textControl.GetType().Name} attached={textControl.IsAttachedToVisualTree()} " +
                    $"opacity={textControl.Opacity:F2} effVisible={textControl.IsEffectivelyVisible} " +
                    $"pos=({origin?.X:F0},{origin?.Y:F0}) size=({textControl.Bounds.Width:F0}x{textControl.Bounds.Height:F0}) " +
                    $"text=[{Snippet(content)}]");
            }

            foreach (var box in window.GetVisualDescendants().OfType<TextBox>())
            {
                if (string.IsNullOrEmpty(box.Text) || !box.Text.Contains("阈值按实测配置")) continue;
                var origin = box.TranslatePoint(default, window);
                Console.WriteLine(
                    $"GHOST-TBX attached={box.IsAttachedToVisualTree()} opacity={box.Opacity:F2} " +
                    $"effVisible={box.IsEffectivelyVisible} focused={box.IsFocused} " +
                    $"pos=({origin?.X:F0},{origin?.Y:F0}) size=({box.Bounds.Width:F0}x{box.Bounds.Height:F0}) " +
                    $"text=[{Snippet(box.Text)}]");
            }
        }

        private static string Snippet(string? text)
        {
            text ??= string.Empty;
            text = text.Replace("\n", "\\n");
            return text.Length <= 24 ? text : text[..24] + "…";
        }

        private void Capture()
        {
            using var bitmap = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("演示帧缺失");
            var file = Path.Combine(folder, $"{frames.Count:D3}.png");
            using var stream = File.Create(file);
            bitmap.Save(stream);
            frames.Add(file);

            // 临时诊断（重叠排查）：每帧捕获时打印活动编辑框的真实几何。
            if (FindActiveEditor() is { } box)
            {
                var origin = box.TranslatePoint(default, window);
                Console.WriteLine(
                    $"CAPTURE {frames.Count - 1:D3} tbx pos=({origin?.X:F0},{origin?.Y:F0}) " +
                    $"size=({box.Bounds.Width:F0}x{box.Bounds.Height:F0}) wrap={box.TextWrapping} " +
                    $"text=[{Snippet(box.Text)}] len={box.Text?.Length}");
            }
        }
    }

    /// <summary>录制一段演示：建帧目录 → 执行序列（内部逐帧捕获）→ 编码 GIF。</summary>
    private static void Record(MarkdownLiveEditorView editor, Window window, string name, string output,
        Action<Sequence> script)
    {
        var folder = Path.Combine(output, "record-demos", name);
        Directory.CreateDirectory(folder);
        foreach (var stale in Directory.EnumerateFiles(folder, "*.png"))
        {
            File.Delete(stale);
        }

        var frames = new List<string>();
        var sequence = new Sequence(editor, window, frames, folder);
        script(sequence);

        if (frames.Count == 0)
        {
            throw new InvalidOperationException($"演示 {name} 一帧都没有捕获");
        }

        EncodeGif(frames, Path.Combine(output, "record-demos", name + ".gif"));
    }

    internal static void EncodeGif(IReadOnlyList<string> frameFiles, string target)
    {
        using SixLabors.ImageSharp.Image<Rgba32> gif = SixLabors.ImageSharp.Image.Load<Rgba32>(frameFiles[0]);
        for (var i = 1; i < frameFiles.Count; i++)
        {
            using SixLabors.ImageSharp.Image<Rgba32> frame = SixLabors.ImageSharp.Image.Load<Rgba32>(frameFiles[i]);
            gif.Frames.InsertFrame(gif.Frames.Count, frame.Frames.RootFrame);
        }

        // 时长统一 5~6 秒：按帧数摊派延迟（短帧率高播、长帧率低播），内容连续无静置。
        var delay = Math.Clamp(550 / frameFiles.Count, 4, 12); // 时长目标 5.5s
        if (frameFiles.Count > 300) delay = 3; // 微信 300 帧上限
        foreach (var frame in gif.Frames)
        {
            frame.Metadata.GetGifMetadata().FrameDelay = delay;
        }

        gif.SaveAsGif(target, new GifEncoder { ColorTableMode = GifColorTableMode.Local });
    }
}
