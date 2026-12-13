using CodeWF.Avalonia.Markdown.Editor;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Services;

using global::Avalonia.Controls;
using global::Avalonia.Threading;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveEditorExternalEditTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void ApplyExternalEdit_TaskToggle_PreservesEditingStateAndUndo()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            string? raised = null;
            view.MarkdownChanged += (_, text) => raised = text;
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.SetText("- [ ] 甲\n\n段落一\n\n段落二");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                view.FocusBlock(2);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.InsertText("尾");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("- [ ] 甲\n\n段落一\n\n段落二尾", view.Text);

                
                view.ApplyExternalEdit("- [x] 甲\n\n段落一\n\n段落二尾", 2, 3);

                Assert.Equal("- [x] 甲\n\n段落一\n\n段落二尾", view.Text);
                Assert.Equal("- [x] 甲\n\n段落一\n\n段落二尾", raised);
                Assert.Equal(2, view.ActiveBlockIndex);

                
                view.InsertText("再");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("- [x] 甲\n\n段落一\n\n段落二尾再", view.Text);

                
                view.ExecuteAsync(MarkdownEditorAction.Undo);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("- [x] 甲\n\n段落一\n\n段落二尾", view.Text);
                view.ExecuteAsync(MarkdownEditorAction.Undo);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("- [ ] 甲\n\n段落一\n\n段落二尾", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ApplyExternalEdit_MiddleStructuralChange_KeepsSuffixBlocks()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.SetText("# 标\n\n甲\n\n乙");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(2);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.InsertText("尾");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("# 标\n\n甲\n\n乙尾", view.Text);

                
                view.ApplyExternalEdit("# 标\n\n## 甲改\n\n乙尾", 4, 1);

                Assert.Equal("# 标\n\n## 甲改\n\n乙尾", view.Text);
                Assert.Equal(2, view.ActiveBlockIndex);
                view.InsertText("续");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("# 标\n\n## 甲改\n\n乙尾续", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ApplyExternalEdit_ActiveBlockInMiddle_LosesFocusGracefully()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.SetText("甲\n\n乙");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(1);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(1, view.ActiveBlockIndex);

                
                view.ApplyExternalEdit("甲\n\n乙改\n\n丙", 2, 1);

                Assert.Equal("甲\n\n乙改\n\n丙", view.Text);
                Assert.True(view.BlockCount >= 3);
            }
            finally
            {
                window.Close();
            }
        });
    }
}

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveEditorUndoGroupingTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void RapidTyping_CoalescesIntoSingleUndoStep()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.SetText("甲");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(0);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                view.InsertText("乙");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.InsertText("丙");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("甲乙丙", view.Text);

                
                view.ExecuteAsync(MarkdownEditorAction.Undo);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("甲", view.Text);

                
                view.ExecuteAsync(MarkdownEditorAction.Redo);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal("甲乙丙", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void LongDocumentUndoStack_IsBoundedByBudget()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                
                var paragraph = new string('字', 200_000);
                view.SetText(paragraph);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                var undoField = typeof(MarkdownLiveEditorView).GetField("_undo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var lastPushField = typeof(MarkdownLiveEditorView).GetField("_lastUndoPush", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var undo = (System.Collections.IList?)undoField?.GetValue(view);
                Assert.NotNull(undo);

                for (var round = 0; round < 45; round++)
                {
                    view.FocusBlock(0);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    view.InsertText("添");
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    
                    lastPushField?.SetValue(view, Environment.TickCount64 - 700);
                }

                var totalChars = 0L;
                foreach (var item in undo!)
                {
                    var textProp = item!.GetType().GetProperty("Text");
                    totalChars += (textProp?.GetValue(item) as string)?.Length ?? 0;
                }
                Assert.True(undo.Count < 45, "超预算条目应从最旧丢弃");
                Assert.True(totalChars <= 8_000_000, "撤销栈总字符量应在预算内");
                Assert.Equal(paragraph + new string('添', 45), view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
