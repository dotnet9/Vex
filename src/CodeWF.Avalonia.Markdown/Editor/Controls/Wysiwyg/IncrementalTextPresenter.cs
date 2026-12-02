using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Editor.Controls.Wysiwyg;

/// <summary>
/// 即时编辑块的同引擎排版 presenter：继承官方 <see cref="TextPresenter"/>（IME/滚动/
/// 选择逻辑全免费），只 override 排版——用渲染态段视图同款 <see cref="IncrementalTextLayout"/>
/// 先行排版取得权威断行，再二分反推官方 TextLayout 的 maxWidth 使其断行逐行一致。
/// 两引擎（TextLayout 直排 vs IncrementalTextLayout）对同文本度量差 ~5%，混用会导致
/// 编辑态与渲染态换行点不一致（点击变样式，2026-12-02 立项根治）。
/// </summary>
public sealed class IncrementalTextPresenter : TextPresenter
{
    /// <summary>渲染态段视图同款段落行高兜底（宿主 MarkdownBlockView 绑定 ParagraphLineHeight）。
    /// 增量排版（权威断行来源）与官方 TextLayout（绘制）都用它。</summary>
    public static readonly StyledProperty<double> ParagraphLineHeightProperty =
        AvaloniaProperty.Register<IncrementalTextPresenter, double>(nameof(ParagraphLineHeight), 30.4);

    public double ParagraphLineHeight
    {
        get => GetValue(ParagraphLineHeightProperty);
        set => SetValue(ParagraphLineHeightProperty, value);
    }

    /// <summary>权威断行排版（与渲染态段视图同引擎同参数）。</summary>
    private IncrementalTextLayout? _authoritative;

    private TextRunCache? _authoritativeCache;

    /// <summary>最近一次量测约束宽（TextPresenter 未公开 constraint，量测回调里捕获）。</summary>
    private double _lastConstraint;

    protected override Size MeasureOverride(Size availableSize)
    {
        _lastConstraint = availableSize.Width;
        return base.MeasureOverride(availableSize);
    }

    protected override TextLayout CreateTextLayout()
    {
        var text = ComposeText(Text ?? string.Empty, Math.Clamp(CaretIndex, 0, Text?.Length ?? 0), PreeditText);
        if (string.IsNullOrEmpty(text) || !double.IsFinite(_lastConstraint) || _lastConstraint <= 0)
        {
            _authoritative = null;
            _authoritativeCache?.Dispose();
            _authoritativeCache = null;
            return base.CreateTextLayout();
        }

        // 1) 权威排版：段视图同引擎同参数（typeface/字号/前景/对齐/wrap/行高）。
        //    无 IME 组合期文本才做（组合期官方 TextLayout 自带组合串绘制，直接用官方断行）。
        if (string.IsNullOrEmpty(PreeditText))
        {
            _authoritativeCache?.Dispose();
            _authoritativeCache = new TextRunCache();
            _authoritative = new IncrementalTextLayout();
            var runProps = new GenericTextRunProperties(
                new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
                fontRenderingEmSize: FontSize, foregroundBrush: Foreground, cultureInfo: CultureInfo.CurrentCulture);
            var fixedProps = new GenericTextParagraphProperties(runProps, TextAlignment, TextWrapping, ParagraphLineHeight);
            var naturalProps = new GenericTextParagraphProperties(runProps, TextAlignment, TextWrapping);
            _authoritative.Format(new PresenterTextSource(text, runProps), text.Length, _lastConstraint, fixedProps, naturalProps, 0, _authoritativeCache);
        }
        else
        {
            _authoritative = null;
        }

        // 2) 二分反推官方 maxWidth：官方 TextLayout 在此宽度下断行与权威一致（行数与每行
        //    起始索引全同）。官方度量与增量排版差 ~5%，直接给约束宽会得到不同断行。
        var drawWidth = ResolveMatchingMaxWidth(text);

        // 3) 官方 TextLayout（携带 IME 组合、选区覆盖等基类能力）以反推宽度构造——
        //    断行与权威一致；IME 光标/选区命中全走基类既有逻辑。
        var layout = new TextLayout(
            text,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
            FontSize,
            Foreground,
            TextAlignment,
            TextWrapping.Wrap,
            null,
            null,
            FlowDirection,
            drawWidth,
            double.PositiveInfinity,
            LineHeight,
            LetterSpacing,
            0,
            FontFeatures,
            null,
            new TextRunCache());
        return layout;
    }

    /// <summary>
    /// 二分反推：官方 TextLayout 在什么 maxWidth 下断行与权威一致。判据：行数相同且
    /// 每行起始索引一致。区间：lo=权威总内容宽×0.6（必太窄→行数多于权威），
    /// hi=权威最宽行×2.5（必太宽→行数少于权威）。
    /// </summary>
    private double ResolveMatchingMaxWidth(string text)
    {
        if (_authoritative is null || _authoritative.TextLines.Count == 0)
        {
            return _lastConstraint;
        }

        var expected = _authoritative.TextLines
            .Select(line => line.FirstTextSourceIndex)
            .ToList();

        var totalChars = expected[^1] + _authoritative.TextLines[^1].Length;
        double lo = Math.Max(1, totalChars * 0.6);
        double hi = Math.Max(expected.Count > 1 ? _authoritative.TextLines[0].Width * 2.5 : lo + 100, _lastConstraint * 1.5);

        // 快速路径：约束宽下已与权威一致（常见：无差异段落）
        if (ProbeMatches(text, _lastConstraint, expected))
        {
            return _lastConstraint;
        }

        for (var i = 0; i < 16; i++)
        {
            var mid = (lo + hi) / 2;
            if (ProbeMatches(text, mid, expected)) hi = mid; else lo = mid;
        }

        return hi;
    }

    /// <summary>官方 TextLayout 在 maxWidth 下排 text 的断行是否与权威一致。</summary>
    private bool ProbeMatches(string text, double maxWidth, System.Collections.Generic.List<int> expectedStarts)
    {
        var probe = new TextLayout(
            text,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
            FontSize,
            Foreground,
            TextAlignment,
            TextWrapping.Wrap,
            null,
            null,
            FlowDirection,
            maxWidth,
            double.PositiveInfinity,
            ParagraphLineHeight,
            LetterSpacing,
            0,
            FontFeatures,
            null,
            new TextRunCache());
        var actual = probe.TextLines.Select(line => line.FirstTextSourceIndex).ToList();
        probe.Dispose();
        if (actual.Count != expectedStarts.Count) return false;
        for (var i = 0; i < actual.Count; i++)
        {
            if (actual[i] != expectedStarts[i]) return false;
        }
        return true;
    }

    /// <summary>组合期文本合成：Preedit 插入光标处（与官方 GetCombinedText 同语义）。</summary>
    private static string ComposeText(string text, int caret, string? preedit)
    {
        if (string.IsNullOrEmpty(preedit)) return text;
        var at = Math.Clamp(caret, 0, text.Length);
        return text.Insert(at, preedit);
    }
}

/// <summary>单 run 文本源（连续文本形态，shape 输出与官方 TextLayout 直排一致）。</summary>
internal sealed class PresenterTextSource(string text, GenericTextRunProperties props) : ITextSource
{
    public TextRun? GetTextRun(int textSourceIndex) => textSourceIndex < text.Length
        ? new TextCharacters(text.AsMemory(textSourceIndex), props)
        : null;
}
