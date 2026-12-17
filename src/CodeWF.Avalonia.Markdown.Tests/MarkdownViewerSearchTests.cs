using Avalonia.Threading;

using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;

using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.VisualTree;

using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

[Collection("AvaloniaPlatform")]
public sealed class MarkdownViewerSearchTests(AvaloniaPlatformFixture platform) : IDisposable
{
    private readonly List<Window> _windows = [];

    public void Dispose() => platform.Run(() =>
    {
        foreach (var window in _windows) window.Close();
    });

    [Fact]
    public void Find_Literal_MatchesAcrossBlocks()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer("# Cat head\n\nthe cat sat\n\ncat again");

            var total = viewer.Find("cat");

            Assert.Equal(3, total);
            Assert.Equal(3, viewer.MatchCount);
            Assert.Equal(-1, viewer.CurrentMatchIndex);
        });
    }

    [Fact]
    public void Find_Regex_MatchesVariableLengthAndNavigates()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer("# Codewf head\n\nCodewf9 runs\n\nplain text");

            var total = viewer.Find(@"[Cc]odewf\d*", caseSensitive: true, wholeWord: false, useRegex: true);

            Assert.Equal(2, total);
            Assert.True(viewer.FindNext());
            Assert.Equal(0, viewer.CurrentMatchIndex);
            Assert.True(viewer.FindNext());
            Assert.Equal(1, viewer.CurrentMatchIndex);
            Assert.True(viewer.FindPrevious());
            Assert.Equal(0, viewer.CurrentMatchIndex);
        });
    }

    [Fact]
    public void Find_InvalidRegex_ReturnsNoMatchesWithoutThrowing()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer("plain text");

            var total = viewer.Find("[", caseSensitive: false, wholeWord: false, useRegex: true);

            Assert.Equal(0, total);
            Assert.Equal(0, viewer.MatchCount);
        });
    }

    [Fact]
    public void ClearSearch_ResetsMatches()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer("# Cat head\n\ncat again");
            viewer.Find("cat");
            Assert.Equal(2, viewer.MatchCount);

            viewer.ClearSearch();

            Assert.Equal(0, viewer.MatchCount);
            Assert.Equal(-1, viewer.CurrentMatchIndex);
        });
    }

    [Fact]
    public void Find_ChineseTermBeforeInlineCode_HighlightsExactTerm()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer(
                "# 文件头字段\n\n- `slug`、`摘要` 等信息统一保存在文件头。\n- 与正文内另写的字段或独立 `.yml` 重复维护。\n- YAML 缩进使用空格，`UTF-8` 编码。");

            var total = viewer.Find("独立");

            Assert.Equal(1, total);
            var highlighted = HighlightedSegmentTexts(viewer);
            Assert.Equal(["独立"], highlighted);
        });
    }

    [Fact]
    public void Find_InSecondListItem_HighlightsOnlyThatItem()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer(
                "- 第一项包含保存说明。\n\n- 第二项也提到保存约定。\n\n- 第三项没有关键词。");

            var total = viewer.Find("保存");

            Assert.Equal(2, total);
            var highlighted = HighlightedSegmentTexts(viewer);
            Assert.Equal(["保存", "保存"], highlighted);
        });
    }

    [Fact]
    public void Find_SoftBreakParagraph_HighlightsExactTerm()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer("这是一段很长的说明文字，\n这里提到 独立 的概念。");

            var total = viewer.Find("独立");

            Assert.Equal(1, total);
            Assert.Equal(["独立"], HighlightedSegmentTexts(viewer));
        });
    }

    [Fact]
    public void Find_HardBreakOption_HighlightsExactTerm()
    {
        platform.Run(() =>
        {
            var viewer = new MarkdownViewer
            {
                SyntaxOptions = new MarkdownSyntaxOptions(SoftBreaks: true),
                Width = 800,
            };
            var window = new Window { Width = 900, Height = 700, Content = viewer };
            _windows.Add(window);
            window.Show();
            viewer.Markdown = "这是一段很长的说明文字，\n这里提到 独立 的概念。";
            for (var pass = 0; pass < 10; pass++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var total = viewer.Find("独立");

            Assert.Equal(1, total);
            Assert.Equal(["独立"], HighlightedSegmentTexts(viewer));
        });
    }

    [Fact]
    public void Find_FootnoteParagraph_CountsAndDoesNotThrow()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer(
                "正文包含独立说明[^1]。\n\n[^1]: 脚注内容。");

            var total = viewer.Find("独立");

            Assert.Equal(1, total);
            Assert.Equal(["独立"], HighlightedRunTexts(viewer));
        });
    }

    private static List<string> HighlightedRunTexts(MarkdownViewer viewer)
    {
        var result = new List<string>();
        foreach (var block in viewer.GetVisualDescendants().OfType<SelectableTextBlock>())
        {
            CollectHighlightedRuns(block.Inlines, result);
        }
        return result;
    }

    private static void CollectHighlightedRuns(InlineCollection? inlines, List<string> result)
    {
        if (inlines is null) return;
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case Run run when run.Background is not null && !string.IsNullOrEmpty(run.Text):
                    result.Add(run.Text);
                    break;
                case Span span:
                    CollectHighlightedRuns(span.Inlines, result);
                    break;
            }
        }
    }

    [Fact]
    public void SelectSearchMatch_SetsCurrentMatchAndRaisesChanged()
    {
        platform.Run(() =>
        {
            var viewer = CreateViewer("# Cat head\n\nthe cat sat\n\ncat again");
            Assert.Equal(3, viewer.Find("cat"));
            var changed = false;
            viewer.SearchChanged += (_, _) => changed = true;

            Assert.False(viewer.SelectSearchMatch(5));
            Assert.True(viewer.SelectSearchMatch(1));
            Assert.Equal(1, viewer.CurrentMatchIndex);
            Assert.True(changed);

            viewer.FindNext();
            Assert.Equal(2, viewer.CurrentMatchIndex);
        });
    }

    private static List<string> HighlightedSegmentTexts(MarkdownViewer viewer)
    {
        var result = new List<string>();
        foreach (var segment in viewer.GetVisualDescendants().OfType<MarkdownTextSegmentView>())
        {
            foreach (var (start, length, brush) in segment.CurrentSearchHighlights)
            {
                if (brush is null) continue;
                var text = segment.PlainText;
                if (start >= 0 && length > 0 && start + length <= text.Length)
                {
                    result.Add(text.Substring(start, length));
                }
            }
        }
        return result;
    }

    private MarkdownViewer CreateViewer(string markdown)
    {
        var viewer = new MarkdownViewer { Markdown = markdown, Width = 800 };
        var window = new Window { Width = 900, Height = 700, Content = viewer };
        _windows.Add(window);
        window.Show();
        for (var pass = 0; pass < 10; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
        return viewer;
    }
}
