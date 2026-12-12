using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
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

    private double EffectiveParagraphLineHeight =>
        double.IsFinite(ParagraphLineHeight) && ParagraphLineHeight > 0 ? ParagraphLineHeight :
        double.IsFinite(LineHeight) && LineHeight > 0 ? LineHeight : 30.4;

    /// <summary>行内图片 URL（与文字同段的软换行图；空=无图）。P1.5 内嵌绘制。</summary>
    public static readonly StyledProperty<string?> ImageUrlProperty =
        AvaloniaProperty.Register<IncrementalTextPresenter, string?>(nameof(ImageUrl));

    public string? ImageUrl
    {
        get => GetValue(ImageUrlProperty);
        set => SetValue(ImageUrlProperty, value);
    }

    /// <summary>图片相对路径解析基准（文档完整路径，契约与旧叠绘一致）。</summary>
    public static readonly StyledProperty<string?> ImageBasePathProperty =
        AvaloniaProperty.Register<IncrementalTextPresenter, string?>(nameof(ImageBasePath));

    public string? ImageBasePath
    {
        get => GetValue(ImageBasePathProperty);
        set => SetValue(ImageBasePathProperty, value);
    }

    /// <summary>已解析的图片位图（P1.5 单图语义；加载/栅格化失败为 null → 显示源码文本）。</summary>
    private Bitmap? _resolvedImage;
    private string? _resolvedImageUrl;
    private string? _resolvedImageBasePath;
    private string composed = string.Empty;
    private int imageStartForRender;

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
        //    行内图片（ImageUrl 命中语法区间）：位图经 InlineImageDrawableRun 内嵌排版，
        //    排版源在图片区间放 U+FFFC 对象符——权威与绘制两本都用同一替换文本。
        //    无 IME 组合期文本才做增量权威排版（组合期官方 TextLayout 自带组合串绘制）。
        Bitmap? inlineImage = null;
        var layoutText = text;
        var imageStart = -1;
        var imageSyntaxLength = 0;
        composed = text;
        imageStartForRender = -1;
        if (ImageUrl is { } imageUrl)
        {
            imageStart = text.IndexOf("![", StringComparison.Ordinal);
            if (imageStart >= 0)
            {
                var close = text.IndexOf(')', imageStart);
                if (close > imageStart)
                {
                    imageSyntaxLength = close - imageStart + 1;
                    inlineImage = ResolveInlineImage(imageUrl);
                    if (inlineImage is not null)
                    {
                        layoutText = text.Remove(imageStart, imageSyntaxLength).Insert(imageStart, "\uFFFC");
                        imageStartForRender = imageStart;
                    }
                }
            }
        }

        if (string.IsNullOrEmpty(PreeditText))
        {
            _authoritativeCache?.Dispose();
            _authoritativeCache = new TextRunCache();
            _authoritative = new IncrementalTextLayout();
            var runProps = new GenericTextRunProperties(
                new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations),
                fontRenderingEmSize: FontSize, foregroundBrush: Foreground, cultureInfo: CultureInfo.CurrentCulture);
            var fixedProps = new GenericTextParagraphProperties(runProps, TextAlignment, TextWrapping, EffectiveParagraphLineHeight);
            var naturalProps = new GenericTextParagraphProperties(runProps, TextAlignment, TextWrapping);
            if (inlineImage is not null)
            {
                _authoritative.Format(new ImagePlaceholderSource(layoutText, runProps, inlineImage, imageStart, imageSyntaxLength, _lastConstraint),
                    layoutText.Length, _lastConstraint, fixedProps, naturalProps, 0, _authoritativeCache);
            }
            else
            {
                _authoritative.Format(new PresenterTextSource(text, runProps), text.Length, _lastConstraint, fixedProps, naturalProps, 0, _authoritativeCache);
            }
        }
        else
        {
            _authoritative = null;
        }

        // 2) 二分反推官方 maxWidth：官方 TextLayout 在此宽度下断行与权威一致（行数与每行
        //    起始索引全同）。官方度量与增量排版差 ~5%，直接给约束宽会得到不同断行。
        var drawWidth = ResolveMatchingMaxWidth(layoutText.Length > 0 ? layoutText : text);

        // 3) 官方 TextLayout（携带 IME 组合、选区覆盖等基类能力）以反推宽度构造——
        //    断行与权威一致；IME 光标/选区命中全走基类既有逻辑。
        var layout = new TextLayout(
            layoutText,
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

    /// <summary>外部更新排版输入（ImageUrl 等非基类属性）后调用：基类 TextLayout 缓存
    /// 不感知这些属性，必须显式失效否则排版停留注入前形态。</summary>
    public void RefreshExternalInputs()
    {
        // 图片源或相对路径基准变化时，不能复用旧位图（同一编辑块替换图片此前会继续显示旧图）。
        if (!string.Equals(_resolvedImageUrl, ImageUrl, StringComparison.Ordinal)
            || !string.Equals(_resolvedImageBasePath, ImageBasePath, StringComparison.Ordinal))
        {
            _resolvedImage?.Dispose();
            _resolvedImage = null;
            _resolvedImageUrl = ImageUrl;
            _resolvedImageBasePath = ImageBasePath;
        }
        InvalidateTextLayout();
    }

    /// <summary>行内图片解析：本地（含 SVG 光栅化），失败 null（远程图暂回退源码显示）。</summary>
    private Bitmap? ResolveInlineImage(string url)
    {
        if (_resolvedImage is not null) return _resolvedImage;
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var remote) && remote.Scheme is "http" or "https")
            {
                return null; // 远程行内图暂不内嵌（保持源码显示，避免同步网络）
            }
            var baseDir = ImageBasePath is { } bp
                ? (File.Exists(bp) ? Path.GetDirectoryName(bp) ?? bp : bp)
                : null;
            var path = Path.IsPathRooted(url) ? url
                : baseDir is not null ? Path.GetFullPath(Path.Combine(baseDir, url)) : url;
            if (!File.Exists(path)) return null;
            if (path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                using var png = new MemoryStream(CodeWF.Avalonia.Markdown.MarkdownSvgRasterizer.RenderToPngBytes(File.ReadAllBytes(path)));
                _resolvedImage = new Bitmap(png);
            }
            else
            {
                using var stream = File.OpenRead(path);
                _resolvedImage = new Bitmap(stream);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[IncrementalTextPresenter] {ex}", ex);
            _resolvedImage = null;
        }
        return _resolvedImage;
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

    /// <summary>行内图片占位（FFFC）的控件内矩形；无图或未排版返回 null。
    /// 宿主据此定位兄弟 Image 控件（presenter Render 被基类 sealed，位图在兄弟层画）。</summary>
    public Rect? GetImagePlaceholderRect()
    {
        if (_resolvedImage is null || _authoritative is null || imageStartForRender < 0) return null;
        var rect = _authoritative.HitTestTextPosition(Math.Clamp(imageStartForRender, 0, composed.Length));
        var scale = Math.Min(1, _lastConstraint / Math.Max(1, _resolvedImage.PixelSize.Width));
        var w = Math.Max(1, _resolvedImage.PixelSize.Width * scale);
        var h = Math.Max(1, _resolvedImage.PixelSize.Height * scale);
        var yBase = rect.Top + Math.Max(0, (rect.Height - h) / 2);
        return new Rect(new Point(rect.Left, yBase), new Size(w, h));
    }

    /// <summary>行内图片位图（宿主 Image 控件的 Source）。</summary>
    public Bitmap? ResolvedImage => _resolvedImage;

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

/// <summary>行内图片占位文本源：FFFC 位置产出 InlineImageDrawableRun（等比缩放位图），
/// 其余字符照常 TextCharacters——TextFormatter 据此把图排进行内并撑行高。</summary>
internal sealed class ImagePlaceholderSource(
    string text,
    GenericTextRunProperties props,
    Bitmap image,
    int imageStart,
    int imageSyntaxLength,
    double maxWidth) : ITextSource
{
    public TextRun? GetTextRun(int textSourceIndex)
    {
        if (textSourceIndex >= text.Length) return null;

        // 命中图片占位区间：返回 drawable run（TextFormatter 把它当作单个对象字符）
        if (textSourceIndex >= imageStart && textSourceIndex < imageStart + 1)
        {
            return new InlineImageDrawableRun(image, maxWidth);
        }
        if (textSourceIndex == imageStart + 1)
        {
            // 占位符之后：剩余文本（图片 run 的 TextSourceLength=1 已被消费）
            var rest = text[(imageStart + 1)..];
            return rest.Length == 0 ? null : new TextCharacters(rest.AsMemory(), props);
        }
        if (textSourceIndex < imageStart)
        {
            var head = text[..imageStart];
            return head.Length == 0 ? null : new TextCharacters(head.AsMemory(), props);
        }
        return null;
    }
}
