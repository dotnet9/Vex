using Avalonia.Controls;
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
}
