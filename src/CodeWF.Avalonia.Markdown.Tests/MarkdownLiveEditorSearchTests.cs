using Avalonia.Threading;

using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;
using CodeWF.Avalonia.Markdown.Editor.Services;

using global::Avalonia.Controls;
using global::Avalonia.Media;
using global::Avalonia.VisualTree;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownLiveEditorSearchTests(AvaloniaPlatformFixture platform) : IDisposable
{
    private readonly List<Window> _windows = [];

    public void Dispose() => platform.Run(() =>
    {
        foreach (var window in _windows) window.Close();
    });

    [Fact]
    public void Count_ReportsAllMatchesAndHighlightsAcrossBlocks()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("# Cat head\n\nthe cat sat\n\ncat again");

            var result = Search(view, Command("cat", MarkdownEditorSearchAction.Count));

            Assert.Equal(3, result.Total);
            Assert.Equal(1, result.Current);
            Assert.Equal(3, view.MatchCount);
            Assert.Equal(3, CountPaintedHighlights(view));
            Assert.Contains("3", result.Message);
        });
    }

    [Fact]
    public void FindNext_AndFindPrevious_NavigateWrapAndReportLine()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("cat one\n\nmid cat\n\ntail cat");

            var first = Search(view, Command("cat", MarkdownEditorSearchAction.FindNext));
            Assert.Equal(1, first.Current);
            Assert.Equal(0, view.CurrentMatchIndex);
            Assert.Equal(1, view.CurrentMatchLine);

            Search(view, Command("cat", MarkdownEditorSearchAction.FindNext));
            Assert.Equal(1, view.CurrentMatchIndex);
            Assert.Equal(3, view.CurrentMatchLine);

            var previous = Search(view, Command("cat", MarkdownEditorSearchAction.FindPrevious));
            Assert.Equal(0, view.CurrentMatchIndex);

            var wrapped = Search(view, Command("cat", MarkdownEditorSearchAction.FindPrevious));
            Assert.Equal(2, view.CurrentMatchIndex);
            Assert.Equal(5, view.CurrentMatchLine);
            Assert.Contains("3", wrapped.Message);
        });
    }

    [Fact]
    public void FindNext_NoMatch_ReportsNoMatchAndClearsHighlights()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("cat only");
            Search(view, Command("cat", MarkdownEditorSearchAction.Count));
            Assert.Equal(1, view.MatchCount);
            Assert.Equal(1, CountPaintedHighlights(view));

            var result = Search(view, Command("dog", MarkdownEditorSearchAction.FindNext));

            Assert.Equal(0, result.Total);
            Assert.Equal(0, view.MatchCount);
            Assert.Equal(0, CountPaintedHighlights(view));
        });
    }

    [Fact]
    public void TextEdit_ClearsSearchHighlights()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("cat cat");
            Search(view, Command("cat", MarkdownEditorSearchAction.Count));
            Assert.Equal(2, view.MatchCount);

            view.FocusBlock(0);
            view.InsertText("x");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("cat catx", view.Text);
            Assert.Equal(0, view.MatchCount);
        });
    }

    [Fact]
    public void ReplaceNext_FirstCallFindsThenReplacesCurrentAndSupportsUndo()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("cat cat");

            var probe = Search(view, Command("cat", MarkdownEditorSearchAction.ReplaceNext, replacement: "dog"));
            Assert.Equal(2, probe.Total);
            Assert.Equal("cat cat", view.Text);

            var result = Search(view, Command("cat", MarkdownEditorSearchAction.ReplaceNext, replacement: "dog"));

            Assert.Equal("dog cat", view.Text);
            Assert.Equal(1, result.Total);
            Assert.Equal(1, result.Current);
            Assert.True(view.CanUndo);

            view.ExecuteAsync(MarkdownEditorAction.Undo);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("cat cat", view.Text);
        });
    }

    [Fact]
    public void ReplaceAll_UsesRegexGroupsAndReportsCount()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("a1 b22");

            var result = Search(view, Command(
                @"([a-z])(\d+)", MarkdownEditorSearchAction.ReplaceAll, isRegex: true, replacement: "$2$1"));

            Assert.Equal("1a 22b", view.Text);
            Assert.Equal(0, view.MatchCount);
            Assert.Contains("2", result.Message);
        });
    }

    [Fact]
    public void InvalidRegex_ReportsFailureAndClearsHighlights()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("cat");
            Search(view, Command("cat", MarkdownEditorSearchAction.Count));
            Assert.Equal(1, view.MatchCount);

            var result = Search(view, Command("[", MarkdownEditorSearchAction.Count, isRegex: true));

            Assert.Equal(0, result.Total);
            Assert.Equal(0, view.MatchCount);
            Assert.StartsWith(MarkdownEditorText.SearchInvalidRegexFormat.ToString(), result.Message);
        });
    }

    [Fact]
    public void ClearSearch_RemovesHighlights()
    {
        platform.Run(() =>
        {
            var view = CreateEditor("cat cat");
            Search(view, Command("cat", MarkdownEditorSearchAction.Count));
            Assert.Equal(2, CountPaintedHighlights(view));

            view.ClearSearch();

            Assert.Equal(0, view.MatchCount);
            Assert.Equal(0, CountPaintedHighlights(view));
        });
    }

    private MarkdownLiveEditorView CreateEditor(string text)
    {
        var view = new MarkdownLiveEditorView(
            new MarkdownEditorOptions(),
            new MarkdownLiveSearchTestLocalizer());
        var window = new Window { Width = 600, Height = 800, Content = view };
        _windows.Add(window);
        window.Show();
        view.SetText(text);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return view;
    }

    private static (string Message, int Current, int Total) Search(
        MarkdownLiveEditorView view,
        MarkdownEditorSearchCommand command)
    {
        string message = string.Empty;
        var current = -1;
        var total = -1;
        EventHandler<MarkdownLiveEditorSearchResultEventArgs> handler = (_, result) =>
        {
            message = result.Message;
            current = result.CurrentIndex;
            total = result.TotalCount;
        };
        view.SearchResultProduced += handler;
        try
        {
            view.Search(command);
        }
        finally
        {
            view.SearchResultProduced -= handler;
        }
        Dispatcher.UIThread.RunJobs();
        return (message, current, total);
    }

    private static MarkdownEditorSearchCommand Command(
        string text,
        MarkdownEditorSearchAction action,
        bool isRegex = false,
        string replacement = "") =>
        new(action, text, replacement, isRegex: isRegex);

    private static int CountPaintedHighlights(MarkdownLiveEditorView view)
    {
        var count = 0;
        foreach (var block in view.GetVisualDescendants().OfType<MarkdownBlockView>())
        {
            foreach (var (start, length, brush) in block.CurrentSearchHighlights)
            {
                if (brush is not null && start >= 0 && length > 0 && start + length <= block.Model.Text.Length)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private sealed class MarkdownLiveSearchTestLocalizer : IMarkdownEditorLocalizer
    {
        public string Get(MarkdownEditorText text) => text.ToString();

        public string Format(MarkdownEditorText text, params object?[] args) =>
            $"{text}:{string.Join('|', args)}";
    }
}
