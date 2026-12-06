using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Tests;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>隔离实验：逐字符输入 "> " / "[] " 的块首标记转换在 UI 链路是否触发。</summary>
[Collection("AvaloniaPlatform")]
public sealed class MarkerConversionProbeTests(AvaloniaPlatformFixture platform)
{
    private static (MarkdownLiveEditorView View, Window Window, TextBox Box) Setup(string? document = null)
    {
        var view = new MarkdownLiveEditorView();
        var window = new Window { Width = 600, Height = 400, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (document is not null) view.SetText(document);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        view.FocusBlock(0);
        Dispatcher.UIThread.RunJobs();
        var box = view.GetVisualDescendants().OfType<TextBox>().First(candidate => candidate.IsEffectivelyVisible);
        return (view, window, box);
    }

    private static void Type(MarkdownLiveEditorView view, string text)
    {
        foreach (var ch in text)
        {
            // 每字符重新解析聚焦框：拆块/合并会重建块视图，旧引用即游离控件。
            var box = view.GetVisualDescendants().OfType<TextBox>()
                .FirstOrDefault(candidate => candidate.IsEffectivelyVisible && candidate.IsFocused)
                ?? view.GetVisualDescendants().OfType<TextBox>()
                    .FirstOrDefault(candidate => candidate.IsEffectivelyVisible);
            if (box is null) throw new InvalidOperationException("无可见编辑框");
            box.RaiseEvent(new TextInputEventArgs
            {
                RoutedEvent = InputElement.TextInputEvent,
                Source = box,
                Text = ch.ToString(),
            });
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void Enter(MarkdownLiveEditorView view)
    {
        var box = view.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(candidate => candidate.IsEffectivelyVisible && candidate.IsFocused)
            ?? view.GetVisualDescendants().OfType<TextBox>()
                .FirstOrDefault(candidate => candidate.IsEffectivelyVisible)
            ?? throw new InvalidOperationException("无可见编辑框");
        box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Source = box,
            Key = Key.Enter,
        });
        Dispatcher.UIThread.RunJobs();
    }

    private static void Enter(TextBox box)
    {
        box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Source = box,
            Key = Key.Enter,
        });
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void QuoteMarkerViaCharInput_Converts()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup();
            try
            {
                Type(view, "> ");
                Dispatcher.UIThread.RunJobs();
                // 转换成功：空引用序列化为 "> "（引用标记）。
                Assert.Equal("> ", view.Text);
                Type(view, "引用第一层");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("> 引用第一层", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SetTextDuringEdit_DiscardsUncommittedContent()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup();
            try
            {
                Type(view, "未提交的编辑内容");
                Dispatcher.UIThread.RunJobs();
                view.SetText("全新文档");
                Dispatcher.UIThread.RunJobs();
                // SetText 强制退出编辑态：旧编辑内容不得泄漏进新文档。
                Assert.Equal("全新文档", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void QuoteMarker_AfterEnterSplit_InNewBlock_Converts()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup("采样率与触发阈值按实测配置。\n\n以上配置均可按通道覆盖。");
            try
            {
                // 末段光标落尾 → 回车拆出新空段（焦点随指令到新块）。
                box.CaretIndex = box.Text?.Length ?? 0;
                Enter(view);
                Dispatcher.UIThread.RunJobs();

                Type(view, "> 引用第一层");
                Dispatcher.UIThread.RunJobs();

                Console.WriteLine("QUOTE-TEXT=[" + view.Text + "]");
                Assert.Contains("> 引用第一层", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TaskMarkerViaCharInput_CurrentlyStaysLiteral()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup();
            try
            {
                Type(view, "[] ");
                Dispatcher.UIThread.RunJobs();
                // core 修复后：[] + 空格转换任务项，序列化为 "- [ ] " 形态。
                Console.WriteLine("TASK-TEXT=[" + view.Text + "]");
                Assert.Contains("- [ ]", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    /// <summary>代码块语言框的不变式：编辑态下语言框显示的内容必须等于模型语言（框在 BeginEdit 才有值）。</summary>
    private static void AssertCodeLanguageBoxesMatchModel(MarkdownLiveEditorView view)
    {
        foreach (var blockView in view.GetVisualDescendants()
                     .Where(candidate => candidate.GetType().Name == "MarkdownBlockView"))
        {
            var model = blockView.GetType().GetProperty("Model")?.GetValue(blockView);
            var kind = model?.GetType().GetProperty("Kind")?.GetValue(model)?.ToString();
            if (kind != "Code") continue;
            var language = model?.GetType().GetProperty("Language")?.GetValue(model) as string;
            var box = blockView.GetType().GetField("_codeLanguage",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                .GetValue(blockView) as TextBox;
            var editing = blockView.GetType().GetField("_editing",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                .GetValue(blockView);
            if (editing is true) Assert.Equal(language, box?.Text);
        }
    }

    [Fact]
    public void TaskItem_EditSurfaceKeepsRenderedFontFamilyAndSize()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup("- [ ] 回归采样通道\n\n- [ ] 校验触发阈值与回落");
            try
            {
                // 对照用户实拍场景：块 0 保持渲染面，块 1 进入编辑态。
                view.FocusBlock(1);
                static bool AnyPreviewText(MarkdownLiveEditorView host) => host.GetVisualDescendants()
                    .OfType<Control>()
                    .Any(candidate => candidate is SelectableTextBlock
                        || candidate.GetType().Name == "MarkdownTextSegmentView");
                for (var round = 0; round < 10 && !AnyPreviewText(view); round++)
                {
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                }

                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                // 点进段落不能「变样式」：编辑面的字体族、字号必须与同一视图里的渲染面一致。
                // 行高不在此比——渲染面走自然行高（NaN），编辑面是显式值，逐像素一致由应用层
                // paragraph-style 探针按排版结果比对。
                var preview = view.GetVisualDescendants().OfType<Control>()
                    .First(candidate => candidate is SelectableTextBlock
                        || candidate.GetType().Name == "MarkdownTextSegmentView");
                var editor = view.GetVisualDescendants()
                    .Where(candidate => candidate.GetType().Name == "MarkdownBlockView")
                    .Select(blockView => blockView.GetType().GetField("_editor",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?
                        .GetValue(blockView))
                    .OfType<TextBox>()
                    .First();
                Assert.Equal(preview.GetValue(TextBlock.FontFamilyProperty), editor.FontFamily);
                Assert.Equal(preview.GetValue(TextBlock.FontSizeProperty), editor.FontSize);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void FenceCompletion_LanguageBox_StaysClean()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup();
            try
            {
                // 文章围栏补全演示的原样键入流：```csharp + 回车 → 代码块 → 敲两行代码。
                Type(view, "```csharp");
                Dispatcher.UIThread.RunJobs();
                Enter(view);
                Dispatcher.UIThread.RunJobs();
                AssertCodeLanguageBoxesMatchModel(view);

                Type(view, "var sample = ReadChannel(0);");
                Enter(view);
                Type(view, "var trigger = CheckThreshold(sample);");
                Dispatcher.UIThread.RunJobs();
                AssertCodeLanguageBoxesMatchModel(view);

                // 语言名不得污染围栏：序列化结果是干净的 ```csharp 围栏加两行代码。
                Assert.DoesNotContain("csharp```", view.Text);
                Assert.Contains("```csharp\nvar sample = ReadChannel(0);\nvar trigger = CheckThreshold(sample);", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void CodeBlockReparse_LanguageBox_StaysClean()
    {
        platform.Run(() =>
        {
            var (view, window, box) = Setup();
            try
            {
                // 重新解析路径：序列化形态载入 → 点进代码块 → 语言框必须仍是纯语言名。
                view.SetText("```csharp\nvar sample = ReadChannel(0);\nvar trigger = CheckThreshold(sample);\n```");
                Dispatcher.UIThread.RunJobs();
                AssertCodeLanguageBoxesMatchModel(view);

                view.FocusBlock(1);
                Dispatcher.UIThread.RunJobs();
                AssertCodeLanguageBoxesMatchModel(view);
                Assert.Single(view.GetVisualDescendants().Where(candidate =>
                {
                    var model = candidate.GetType().GetProperty("Model")?.GetValue(candidate);
                    return candidate.GetType().Name == "MarkdownBlockView"
                        && model?.GetType().GetProperty("Kind")?.GetValue(model)?.ToString() == "Code";
                }));
            }
            finally
            {
                window.Close();
            }
        });
    }
}
