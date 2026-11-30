using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Rendering;
using CodeWF.Avalonia.Markdown.Tests;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 长代码后台高亮正文的契约：Render 异步路径零同步分词（双分词回归防护）、
/// 同步预算分支真实分词（空 token 回归防护）、骨架→高亮换装保持选区与换行。
/// </summary>
[Collection("AvaloniaPlatform")]
public sealed class MarkdownAsyncHighlightBodyTests(AvaloniaPlatformFixture platform)
{
    private static string MakeCode(int lines)
    {
        return string.Join("\n", Enumerable.Range(0, lines)
            .Select(i => "public static int Value" + i + " => " + i + ";"));
    }

    [Fact]
    public void RenderAsyncPathSkipsSyncTokenization()
    {
        var before = CodeHighlighter.SyncTokenizeCalls;
        var body = CodeHighlighter.Render(
            MakeCode(MarkdownCodeChunking.ThresholdLines + 50), "csharp",
            isDark: false, FontFamily.Default, 14, 20, session: null);
        try
        {
            Assert.IsType<CodeHighlighter.AsyncHighlightedCodeBody>(UnwrapScroll(body));
            Assert.Equal(before, CodeHighlighter.SyncTokenizeCalls);
        }
        finally
        {
            CodeHighlighter.TokenizeForBackgroundOverride = null;
        }
    }

    [Fact]
    public void RenderSyncPathTokenizesExactlyOnce()
    {
        var before = CodeHighlighter.SyncTokenizeCalls;
        var wrapped = CodeHighlighter.Render(
            MakeCode(50), "csharp",
            isDark: false, FontFamily.Default, 14, 20, session: null);
        Assert.NotEqual(before, CodeHighlighter.SyncTokenizeCalls);
        Assert.Equal(before + 1, CodeHighlighter.SyncTokenizeCalls);
    }

    [Fact]
    public Task SyncBudgetBranchTokenizesInsteadOfEmptyHighlight() => platform.RunAsync(async () =>
    {
        // 行数少（估算 ≤16ms 同步预算）但直接构造异步体：换装必须带真实 token，
        // 不能落回空数组（此前行少字符多的压缩代码高亮为空）。
        var code = MakeCode(30);
        object? capturedTokenLines = null;
        var body = new CodeHighlighter.AsyncHighlightedCodeBody(
            code, "csharp", lineCount: 30, isDark: false,
            FontFamily.Default, 14, 20, session: null,
            hasGlobalSelection: null, copyGlobalSelectionAsync: null,
            (tokenLines, _, _, _, _, _, _, _) =>
            {
                capturedTokenLines = tokenLines;
                return new SelectableTextBlock { Text = code };
            });

        var window = new Window { Width = 600, Height = 400, Content = body };
        window.Show();
        try
        {
            await WaitForAsync(() => capturedTokenLines is not null, timeoutMs: 5_000);
            Assert.NotNull(capturedTokenLines);
            var tokens = Assert.IsAssignableFrom<System.Collections.ICollection>(capturedTokenLines);
            Assert.Equal(30, tokens.Count);
            var swapped = Assert.IsType<SelectableTextBlock>(body.Child);
            Assert.Equal(code, swapped.Text);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task SwapPreservesSkeletonSelectionAndWrap() => platform.RunAsync(async () =>
    {
        var code = MakeCode(30);
        SelectableTextBlock? skeletonSnapshot = null;
        var body = new CodeHighlighter.AsyncHighlightedCodeBody(
            code, "csharp", lineCount: 30, isDark: false,
            FontFamily.Default, 14, 20, session: null,
            hasGlobalSelection: null, copyGlobalSelectionAsync: null,
            (_, _, _, _, _, _, _, _) => new SelectableTextBlock { Text = code });

        var window = new Window { Width = 600, Height = 400, Content = body };
        window.Show();
        try
        {
            // 骨架期：用户切换 wrap、选中一段文本。
            skeletonSnapshot = Assert.IsType<SelectableTextBlock>(body.Child);
            skeletonSnapshot.TextWrapping = TextWrapping.Wrap;
            skeletonSnapshot.SelectionStart = 5;
            skeletonSnapshot.SelectionEnd = 20;

            await WaitForAsync(() => body.Child is SelectableTextBlock swapped && !ReferenceEquals(swapped, skeletonSnapshot),
                timeoutMs: 5_000);
            var swapped = Assert.IsType<SelectableTextBlock>(body.Child);
            Assert.Equal(TextWrapping.Wrap, swapped.TextWrapping);
            Assert.Equal(5, swapped.SelectionStart);
            Assert.Equal(20, swapped.SelectionEnd);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task DetachBeforeAsyncSwapKeepsSkeleton() => platform.RunAsync(async () =>
    {
        var code = MakeCode(30);
        var gate = new TaskCompletionSource();
        var body = new CodeHighlighter.AsyncHighlightedCodeBody(
            code, "csharp", lineCount: 30, isDark: false,
            FontFamily.Default, 14, 20, session: null,
            hasGlobalSelection: null, copyGlobalSelectionAsync: null,
            (_, _, _, _, _, _, _, _) => new SelectableTextBlock { Text = code });

        var window = new Window { Width = 600, Height = 400, Content = body };
        CodeHighlighter.TokenizeForBackgroundOverride = (_, _, _, _, _) => gate.Task.ContinueWith(_ => new object());
        window.Show();
        var skeleton = Assert.IsType<SelectableTextBlock>(body.Child);
        try
        {
            // 在途时离树：换装作废（文档切换/回收不再浪费），骨架不被替换。
            window.Content = null;
            await Task.Delay(50);
            gate.TrySetResult();
            await Task.Delay(50);
            Assert.Same(skeleton, body.Child);
        }
        finally
        {
            CodeHighlighter.TokenizeForBackgroundOverride = null;
            window.Close();
        }
    });

    [Fact]
    public Task AsyncSwapCompletesWithOverrideAndPreservesState() => platform.RunAsync(async () =>
    {
        var code = MakeCode(30);
        object? capturedTokenLines = null;
        var body = new CodeHighlighter.AsyncHighlightedCodeBody(
            code, "csharp", lineCount: 30, isDark: false,
            FontFamily.Default, 14, 20, session: null,
            hasGlobalSelection: null, copyGlobalSelectionAsync: null,
            (tokenLines, _, _, _, _, _, _, _) =>
            {
                capturedTokenLines = tokenLines;
                return new SelectableTextBlock { Text = code };
            });
        CodeHighlighter.TokenizeForBackgroundOverride = (_, _, _, _, _) => new[] { "token-line" };
        var window = new Window { Width = 600, Height = 400, Content = body };
        window.Show();
        var skeleton = Assert.IsType<SelectableTextBlock>(body.Child);
        skeleton.SelectionStart = 3;
        skeleton.SelectionEnd = 9;
        try
        {
            await WaitForAsync(() => !ReferenceEquals(body.Child, skeleton), timeoutMs: 5_000);
            Assert.NotNull(capturedTokenLines);
            var swapped = Assert.IsType<SelectableTextBlock>(body.Child);
            Assert.Equal(code, swapped.Text);
            Assert.Equal(3, swapped.SelectionStart);
            Assert.Equal(9, swapped.SelectionEnd);
        }
        finally
        {
            CodeHighlighter.TokenizeForBackgroundOverride = null;
            window.Close();
        }
    });

    private static Control UnwrapScroll(Control content)
    {
        // Wrap 结构：ScrollViewer → Grid（行号列+正文列）→ 正文。
        while (content is ScrollViewer { Content: Control inner })
        {
            content = inner;
        }

        if (content is Grid grid)
        {
            return grid.Children.Last();
        }

        return content;
    }

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (!condition() && Environment.TickCount64 < deadline)
        {
            await Task.Delay(10);
        }
    }
}
