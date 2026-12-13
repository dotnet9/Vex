using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;
using CodeWF.Avalonia.Markdown.Editor.Services;
using CodeWF.Avalonia.Markdown.Tests;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

public sealed class MarkdownSlashMenuViewModelTests
{
    private static readonly MarkdownSlashMenuItem[] Items =
    [
        new("Heading 1", MarkdownEditorAction.Heading1, null),
        new("Quote", MarkdownEditorAction.Quote, null),
        new("Table", null, "|  |  |  |"),
        new("Divider", null, "---"),
    ];

    private static MarkdownSlashMenuViewModel Create() => new(Items);

    [Fact]
    public void EmptyFilterShowsAll()
    {
        var vm = Create();
        Assert.Equal(4, vm.FilteredItems.Count);
        Assert.Equal("Heading 1", vm.SelectedItem!.Label);
    }

    [Fact]
    public void FilterIsCaseInsensitiveContainMatch()
    {
        var vm = Create();
        vm.ApplyFilter("HEA");
        var quote = Assert.Single(vm.FilteredItems);
        Assert.Equal("Heading 1", quote.Label);
    }

    [Fact]
    public void FilterWithNoMatchAllowsEmptySelection()
    {
        var vm = Create();
        vm.ApplyFilter("zzz");
        Assert.Empty(vm.FilteredItems);
        Assert.Null(vm.SelectedItem);
    }

    [Fact]
    public void MoveWrapsAroundBothDirections()
    {
        var vm = Create();
        vm.Move(1);
        Assert.Equal("Quote", vm.SelectedItem!.Label);
        vm.Move(-1);
        Assert.Equal("Heading 1", vm.SelectedItem!.Label);
        vm.Move(-1); 
        Assert.Equal("Divider", vm.SelectedItem!.Label);
        vm.Move(1); 
        Assert.Equal("Heading 1", vm.SelectedItem!.Label);
    }

    [Fact]
    public void MoveOnEmptyFilteredIsSafe()
    {
        var vm = Create();
        vm.ApplyFilter("zzz");
        vm.Move(1);
        vm.Move(-1);
        Assert.Null(vm.SelectedItem);
    }

    [Fact]
    public void ConfirmReturnsSelectedItem()
    {
        var vm = Create();
        vm.ApplyFilter("div");
        Assert.Equal("---", vm.Confirm()!.InsertTemplate);
    }

    [Fact]
    public void DefaultItemsCoverAllBlockTypes()
    {
        var items = MarkdownSlashMenuViewModel.CreateDefaultItems();
        Assert.Equal(11, items.Count);
        Assert.Contains(items, item => item.Action == MarkdownEditorAction.Heading1);
        Assert.Contains(items, item => item.Action == MarkdownEditorAction.TaskList);
        Assert.Contains(items, item => item.Action == MarkdownEditorAction.CodeFence);
        Assert.Contains(items, item => item.Action == MarkdownEditorAction.Quote);
        Assert.Contains(items, item => item.Action == MarkdownEditorAction.Image);
        Assert.NotNull(items.Single(item => item.InsertTemplate == "---"));
        Assert.NotNull(items.Single(item => item.InsertTemplate is { } template && template.StartsWith("| ")));
    }
}

[Collection("AvaloniaPlatform")]
public sealed class MarkdownSlashMenuWireTests(AvaloniaPlatformFixture platform)
{
    [Fact]
    public void SlashThenFilterThenEnterConvertsBlock()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                view.SetText("");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(0);
                Dispatcher.UIThread.RunJobs();

                var block = FindBlock(view);
                Assert.NotNull(block);
                var box = block.EditingInput;
                Assert.NotNull(box);

                
                RaiseTextInput(box, "/");
                Dispatcher.UIThread.RunJobs();

                
                
                RaiseKey(box, Key.Enter);
                Dispatcher.UIThread.RunJobs();

                Assert.True(view.Text == "# ", $"actual=[{view.Text}]");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void EscapeClosesMenuKeepingTypedText()
    {
        platform.Run(() =>
        {
            var view = new MarkdownLiveEditorView();
            var window = new Window { Width = 600, Height = 400, Content = view };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                view.SetText("");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                view.FocusBlock(0);
                Dispatcher.UIThread.RunJobs();

                var block = FindBlock(view);
                Assert.NotNull(block);
                var box = block.EditingInput;
                Assert.NotNull(box);

                RaiseTextInput(box, "/");
                Dispatcher.UIThread.RunJobs();
                RaiseTextInput(box, "t");
                Dispatcher.UIThread.RunJobs();

                RaiseKey(box, Key.Escape);
                Dispatcher.UIThread.RunJobs();

                
                Assert.Equal("/t", view.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static MarkdownBlockView? FindBlock(MarkdownLiveEditorView view)
    {
        return view.GetVisualDescendants().OfType<MarkdownBlockView>().FirstOrDefault();
    }

    private static void RaiseTextInput(TextBox box, string text)
    {
        box.RaiseEvent(new TextInputEventArgs
        {
            RoutedEvent = InputElement.TextInputEvent,
            Source = box,
            Text = text,
        });
    }

    private static void RaiseKey(TextBox box, Key key)
    {
        box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Source = box,
            Key = key,
        });
    }
}