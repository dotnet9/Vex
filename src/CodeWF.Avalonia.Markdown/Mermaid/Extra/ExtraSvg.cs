using System.Globalization;
using System.Text;

namespace CodeWF.Avalonia.Markdown.Mermaid.Extra;

/// <summary>自建家族共享的 SVG 字符串构建器。只产 Mermaider 同款词汇的 SVG：
/// 结构色用 CSS 变量引用（交 InlineCssVariables 内联），数据色用渲染期烘焙的字面量。
/// 文本一律预先换行/省略（Svg.Skia 不做排版），坐标以 InvariantCulture 输出。</summary>
internal sealed class ExtraSvgBuilder
{
    public enum ArrowKind { None, Open, Cross }

    public const string FontFamily = "Inter";

    private readonly StringBuilder _body = new();

    public void Rect(double x, double y, double w, double h, string fill, string stroke,
        double strokeWidth = 1, double rx = 8, string? dash = null, double opacity = 1)
    {
        var attributes = $"x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(h)}\" rx=\"{F(rx)}\" ry=\"{F(rx)}\""
            + $" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{F(strokeWidth)}\"";
        if (rx <= 0) attributes = attributes.Replace($" rx=\"{F(rx)}\" ry=\"{F(rx)}\"", string.Empty);
        if (dash is not null) attributes += $" stroke-dasharray=\"{dash}\"";
        if (opacity < 1) attributes += $" fill-opacity=\"{F(opacity)}\"";
        _body.Append("<rect ").Append(attributes).Append("/>");
    }

    public void Ellipse(double cx, double cy, double rx, double ry, string fill, string stroke, double strokeWidth = 1)
        => _body.Append($"<ellipse cx=\"{F(cx)}\" cy=\"{F(cy)}\" rx=\"{F(rx)}\" ry=\"{F(ry)}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{F(strokeWidth)}\"/>");

    public void Polygon(string points, string fill, string stroke, double strokeWidth = 1)
        => _body.Append($"<polygon points=\"{points}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{F(strokeWidth)}\"/>");

    public void Path(string data, string fill, string stroke, double strokeWidth = 1, string? dash = null)
    {
        var attributes = $"d=\"{data}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{F(strokeWidth)}\"";
        if (dash is not null) attributes += $" stroke-dasharray=\"{dash}\"";
        _body.Append("<path ").Append(attributes).Append(" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>");
    }

    public void Line(double x1, double y1, double x2, double y2, string stroke,
        double strokeWidth = 1, string? dash = null)
    {
        var attributes = $"x1=\"{F(x1)}\" y1=\"{F(y1)}\" x2=\"{F(x2)}\" y2=\"{F(y2)}\" stroke=\"{stroke}\" stroke-width=\"{F(strokeWidth)}\"";
        if (dash is not null) attributes += $" stroke-dasharray=\"{dash}\"";
        _body.Append("<line ").Append(attributes).Append(" stroke-linecap=\"round\"/>");
    }

    /// <summary>单行文本（需要多行请先 ExtraText.Wrap 再逐行调用）。</summary>
    public void Text(double x, double y, string text, string fill,
        float size = 14, int weight = 400, string anchor = "middle")
        => _body.Append($"<text x=\"{F(x)}\" y=\"{F(y)}\" font-family=\"{FontFamily}\" font-size=\"{F(size)}\"")
            .Append(weight >= 600 ? $" font-weight=\"600\"" : string.Empty)
            .Append($" text-anchor=\"{anchor}\" fill=\"{fill}\" xml:space=\"preserve\">{E(text)}</text>");

    /// <summary>带底色小胶囊的边标签（Mermaider 边标签同观感）：bg 传 null 则只画文字。</summary>
    public void EdgeLabel(double cx, double cy, string text, string fill, string? bg,
        float size = 12, int weight = 400)
    {
        if (bg is not null)
        {
            var width = ExtraText.Measure(text, size, weight) + 12;
            var height = size + 8;
            Rect(cx - width / 2, cy - height / 2, width, height, bg, "none", 0, rx: 6);
        }
        Text(cx, cy + size * 0.35, text, fill, size, weight);
    }

    /// <summary>线段 + 端部箭头（终点处）。Cross 是 --x 的叉头，Open 是实心三角，None 无端部。</summary>
    public void Edge(double x1, double y1, double x2, double y2, string stroke,
        double strokeWidth = 1.5, string? dash = null, ArrowKind arrow = ArrowKind.Open)
    {
        Line(x1, y1, x2, y2, stroke, strokeWidth, dash);
        var angle = Math.Atan2(y2 - y1, x2 - x1);
        switch (arrow)
        {
            case ArrowKind.Open:
                const double size = 9;
                var tip1 = (x2, y2);
                var wing1 = (x2 - size * Math.Cos(angle - 0.44), y2 - size * Math.Sin(angle - 0.44));
                var wing2 = (x2 - size * Math.Cos(angle + 0.44), y2 - size * Math.Sin(angle + 0.44));
                Polygon($"{F(wing1.Item1)},{F(wing1.Item2)} {F(tip1.Item1)},{F(tip1.Item2)} {F(wing2.Item1)},{F(wing2.Item2)}", stroke, stroke, 1);
                break;
            case ArrowKind.Cross:
                const double arm = 6;
                for (var i = 0; i < 4; i++)
                {
                    var a = angle + Math.PI / 4 + i * Math.PI / 2;
                    Line(x2, y2, x2 + arm * Math.Cos(a), y2 + arm * Math.Sin(a), stroke, strokeWidth);
                }
                break;
        }
    }

    /// <summary>收口：viewBox 与宽高一致（缩放交给宿主 Image 的 DownOnly + MaxWidth 钳制）。</summary>
    public string Build(double width, double height)
    {
        var header = new StringBuilder()
            .Append("<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\"")
            .Append($" viewBox=\"0 0 {F(width)} {F(height)}\" width=\"{F(width)}\" height=\"{F(height)}\">");
        return header.Append(_body).Append("</svg>").ToString();
    }

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string E(string text) => text
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;");
}
