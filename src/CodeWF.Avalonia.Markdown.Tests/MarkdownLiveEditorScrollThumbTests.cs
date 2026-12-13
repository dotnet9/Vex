using CodeWF.Avalonia.Markdown.Editor.Controls;

using global::Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveEditorScrollThumbTests(AvaloniaPlatformFixture platform)
{
    private static PointerPressedEventArgs PressOn(Visual source, Visual root, Point position) =>
        new(source, new Pointer(1, PointerType.Mouse, true), root, position,
            timestamp: 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None);

    [Fact]
    public void PressOnScrollBar_DoesNotStealCaretAndBlankClickStillWorks()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 500, Height = 300, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                view.SetText("# 标题\n\n一段内容。");
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                
                var bar = new ScrollBar { Orientation = Orientation.Vertical, Maximum = 100, ViewportSize = 50 };
                (view.Content as Panel)!.Children.Add(bar);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();

                var caretStolen = 0;
                view.SelectionChanged += (_, _) => caretStolen++;

                
                
                
                var thumbPress = PressOn(bar, window, new Point(300, 100));
                bar.RaiseEvent(thumbPress);
                Assert.Equal(0, caretStolen);

                
                var blankPress = PressOn(view, window, new Point(300, 260));
                view.RaiseEvent(blankPress);
                Assert.True(caretStolen > 0, "文档空白点击应接管并落光标");
            }
            finally
            {
                window.Close();
            }
        });
    }
}
