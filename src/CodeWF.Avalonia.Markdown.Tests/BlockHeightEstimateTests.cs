using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using Xunit;

namespace CodeWF.Avalonia.Markdown.Tests;

/// <summary>
/// 虚拟化估高与跨切换高度缓存的回归钉。估高决定首帧 extent 与拖动映射，高度缓存决定切回文档时
/// 首帧能否直接用上真实高度，两者都出过「把错的高度当成对的」的事故：脚注组按整篇文档的源码
/// 长度估出十三万像素；缓存把估值、零宽度首帧的量测结果当成真实高度，再渲染时预填成「已量测」。
/// </summary>
[Collection("AvaloniaPlatform")]
public sealed class BlockHeightEstimateTests(AvaloniaPlatformFixture platform)
{
    private static (MarkdownViewer Viewer, WindowedStackPanel Panel, ScrollViewer Scroll, Window Window) Open(
        string markdown, Action<MarkdownViewer>? configure = null, double width = 640, double height = 360)
    {
        var viewer = new MarkdownViewer { EnableVirtualization = true, Markdown = markdown };
        configure?.Invoke(viewer);
        var presenter = new ScrollContentPresenter { Content = viewer };
        var scroll = new ScrollViewer
        {
            Template = new FuncControlTemplate<ScrollViewer>((_, scope) =>
            {
                scope.Register("PART_ScrollContentPresenter", presenter);
                return presenter;
            })
        };
        var window = new Window { Width = width, Height = height, Content = scroll };
        window.Show();
        return (viewer, viewer.GetVisualDescendants().OfType<WindowedStackPanel>().Single(), scroll, window);
    }

    private static void Pump(Window window, int passes = 12)
    {
        for (var pass = 0; pass < passes; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    /// <summary>关窗即离树：真实量测结果在这一刻落进跨切换高度缓存。</summary>
    private static void Close(Window window)
    {
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static double[] Heights(WindowedStackPanel panel) =>
        Enumerable.Range(0, panel.ItemCount).Select(panel.GetItemHeight).ToArray();

    private static int[] MeasuredIndices(WindowedStackPanel panel) =>
        Enumerable.Range(0, panel.ItemCount).Where(panel.IsItemMeasured).ToArray();

    private static string Paragraphs(int count, string marker) => string.Join("\n\n", Enumerable.Range(1, count)
        .Select(i => $"{marker}第 {i} 段，正文要足够长才能撑出多行，这一段一共写满五十个汉字用来折行测试。"));

    [Fact]
    public void FootnoteGroup_IsEstimatedByNoteCount_NotByDocumentLength() => platform.Run(() =>
    {
        WindowedStackPanel.ClearItemHeightCache();
        // 正文两万多字符，每段都引用同一个脚注：按源码长度估，脚注组会被估成几千像素；
        // 而每处引用在脚注段里都是一个回链行内节点，量文本宽度时不能把它们当成正文。
        var body = string.Join("\n\n", Enumerable.Range(1, 160).Select(i => $"第 {i} 段，正文足够长，用来把文档撑到两万多字符。这里引用一个脚注[^note]。"));
        var (viewer, panel, scroll, window) = Open(body + "\n\n[^note]: 脚注一，只有一行。\n\n[^other]: 脚注二，也只有一行。\n");
        try
        {
            Pump(window);
            var last = panel.ItemCount - 1;
            Assert.Equal(MarkdownBlockKind.FootnoteGroup, viewer.CurrentModel.Blocks[last].Kind);
            Assert.False(panel.IsItemMeasured(last), "脚注组在文末，首屏不应被量测");
            var estimate = panel.GetItemHeight(last);
            // 两条各一行的脚注：分割线与组外边距 40，每条一行正文加条目间距 44 → 184；实测约 193。
            // 区间卡在公式两侧：按源码长度估、按 Inline.ToString() 量宽都会到几千，整支删掉退回
            // 默认分支只剩裸文本行（约 124）——最初的 40～320 区间放得过最后这一种，变异检查抓出来的。
            Assert.True(estimate is >= 150 and <= 260,
                $"两条单行脚注的估高应在一两百像素：estimate={estimate:F0} extent={scroll.Extent.Height:F0}");
        }
        finally
        {
            Close(window);
        }
    });

    [Fact]
    public void HeightCache_KeepsMeasuredHeights_AndNeverMarksEstimatesAsMeasured() => platform.Run(() =>
    {
        WindowedStackPanel.ClearItemHeightCache();
        var markdown = Paragraphs(120, "缓存甲");
        var (_, firstPanel, _, firstWindow) = Open(markdown);
        Pump(firstWindow);
        var measured = MeasuredIndices(firstPanel);
        var measuredHeights = Heights(firstPanel);
        Assert.True(measured.Length is > 0 and < 60, $"只有视口附近的块被量测：{measured.Length}/{firstPanel.ItemCount}");
        Close(firstWindow);

        // 同文档、同样式再打开：切回已读文档。
        var (_, againPanel, _, againWindow) = Open(markdown);
        try
        {
            Pump(againWindow);
            for (var i = 0; i < againPanel.ItemCount; i++)
            {
                if (Array.IndexOf(measured, i) >= 0)
                {
                    Assert.True(againPanel.IsItemMeasured(i), $"量测过的块应从缓存预填：#{i}");
                    Assert.Equal(measuredHeights[i], againPanel.GetItemHeight(i), 1);
                }
                else
                {
                    Assert.False(againPanel.IsItemMeasured(i), $"从未量测的块不能被预填成「已量测」：#{i}");
                }
            }
        }
        finally
        {
            Close(againWindow);
        }
    });

    [Fact]
    public void HeightCache_DoesNotCarryHeightsAcrossStyles() => platform.Run(() =>
    {
        WindowedStackPanel.ClearItemHeightCache();
        var markdown = Paragraphs(120, "样式乙");

        // 默认行高下读到中段。
        var (_, firstPanel, firstScroll, firstWindow) = Open(markdown);
        Pump(firstWindow);
        firstScroll.Offset = new Vector(0, 1800);
        Pump(firstWindow);
        var defaultStyleIndices = MeasuredIndices(firstPanel);
        var defaultStyleHeights = Heights(firstPanel);
        Close(firstWindow);

        // 行高 44 的读者读到另一段：这批块只在「高行高」样式下量测过。
        var (_, secondPanel, secondScroll, secondWindow) = Open(markdown, viewer => viewer.ParagraphLineHeight = 44);
        Pump(secondWindow);
        secondScroll.Offset = new Vector(0, 4200);
        Pump(secondWindow);
        var tallStyleOnly = MeasuredIndices(secondPanel).Where(i => Array.IndexOf(defaultStyleIndices, i) < 0).ToArray();
        Assert.NotEmpty(tallStyleOnly);
        Close(secondWindow);

        // 回到默认行高：只认默认样式下量出的高度。
        var (_, thirdPanel, _, thirdWindow) = Open(markdown);
        try
        {
            Pump(thirdWindow);
            for (var i = 0; i < thirdPanel.ItemCount; i++)
            {
                if (Array.IndexOf(defaultStyleIndices, i) >= 0)
                {
                    Assert.True(thirdPanel.IsItemMeasured(i), $"默认样式下量测过的块应预填：#{i}");
                    Assert.Equal(defaultStyleHeights[i], thirdPanel.GetItemHeight(i), 1);
                }
                else
                {
                    Assert.False(thirdPanel.IsItemMeasured(i), $"只在别的样式下量测过（或从未量测）的块不能预填：#{i}");
                }
            }
        }
        finally
        {
            Close(thirdWindow);
        }
    });

    [Fact]
    public void TextBlockEstimate_FollowsLayoutWidthAndFontSize() => platform.Run(() =>
    {
        WindowedStackPanel.ClearItemHeightCache();
        // 240 个汉字：960px 宽折 4 行，480px 宽折 8 行。
        var text = string.Concat(Enumerable.Repeat("字", 240));
        var (viewer, panel, _, window) = Open($"## 估高宽度\n\n{text}\n\n" + Paragraphs(80, "宽度丙"), width: 1000, height: 400);
        try
        {
            Pump(window);
            var index = Enumerable.Range(0, viewer.CurrentModel.Blocks.Count)
                .First(i => viewer.CurrentModel.Blocks[i].Kind == MarkdownBlockKind.Paragraph);
            var resolver = panel.EstimateHeightResolver!;
            var wide = resolver(index, 960);
            var narrow = resolver(index, 480);
            Assert.True(narrow > wide * 1.6, $"宽度减半行数应翻倍：wide={wide:F0} narrow={narrow:F0}");

            // 估高 = 折行数 × 行高 + 段落上下边距，全部取自当前样式属性。
            var chrome = viewer.ParagraphMargin.Top + viewer.ParagraphMargin.Bottom;
            Assert.Equal(4 * viewer.ParagraphLineHeight + chrome, wide, .5);
            Assert.Equal(8 * viewer.ParagraphLineHeight + chrome, narrow, .5);

            viewer.ParagraphFontSize = 24;
            var larger = resolver(index, 960);
            Assert.True(larger > wide * 1.4, $"字号放大后折行更多：{wide:F0} → {larger:F0}");
        }
        finally
        {
            Close(window);
        }
    });

    [Fact]
    public void EveryStyledProperty_IsClassifiedForTheHeightStyleStamp()
    {
        var registered = AvaloniaPropertyRegistry.Instance.GetRegistered(typeof(MarkdownViewer))
            .Where(property => ReferenceEquals(property.OwnerType, typeof(MarkdownViewer)))
            .ToList();
        var metric = MarkdownViewer.HeightStyleProperties().ToHashSet();
        var ignored = MarkdownViewer.HeightStyleIgnoredProperties().ToHashSet();
        var overlap = metric.Intersect(ignored).ToList();
        var unclassified = registered.Where(property => !metric.Contains(property) && !ignored.Contains(property)).ToList();
        var missing = metric.Concat(ignored).Where(property => !registered.Contains(property)).ToList();

        Assert.True(overlap.Count == 0, $"一个属性不能既参与又忽略：{string.Join(",", overlap.Select(property => property.Name))}");
        Assert.True(missing.Count == 0, $"分类表里出现了未登记的属性：{string.Join(",", missing.Select(property => property.Name))}");
        Assert.True(unclassified.Count == 0,
            "新增度量相关的 StyledProperty 必须归入 HeightStyleProperties 或 HeightStyleIgnoredProperties，" +
            $"否则换样式后旧高度会被预填进新排版：{string.Join(",", unclassified.Select(property => property.Name))}");
    }
}
