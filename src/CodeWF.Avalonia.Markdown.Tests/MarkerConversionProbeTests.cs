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
                
                Console.WriteLine("TASK-TEXT=[" + view.Text + "]");
                Assert.Contains("- [ ]", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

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
            view.EditorFontSize = 12;
            try
            {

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
