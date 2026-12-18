using System.Text;
using StreamMark.AwAUI.Selection;

namespace Vex.Export;

internal sealed class PdfTextLayer
{
    private sealed record Line(float X, float Y, float Width, float Height, string Text);
    private readonly List<Line> _lines = [];
    private readonly Dictionary<Rune, int> _codes = [];

    public void Add(ISelectionHost host, int offset, int first, int end)
    {
        foreach (var segment in host.RealizedSegments())
        {
            if (segment.Element is not { } element || segment.Text.Length == 0) continue;
            var box = element.GetBoundingClientRect();
            if (box.Bottom + offset <= first || box.Top + offset >= end) continue;
            var text = segment.Text;
            for (var i = 0; i < text.Length;)
            {
                var start = i;
                var bounds = segment.GetCharacterBounds(i++);
                var right = bounds.X + bounds.Width;
                while (i <= text.Length)
                {
                    var caret = segment.GetCharacterBounds(i);
                    if (Math.Abs(caret.Y - bounds.Y) > 1) break;
                    right = Math.Max(right, caret.X);
                    if (i == text.Length) break;
                    i++;
                }
                var y = box.Y + offset + bounds.Y;
                var middle = y + bounds.Height / 2;
                if (middle < first || middle >= end) continue;
                var line = text[start..i].TrimEnd('\r', '\n');
                if (string.IsNullOrWhiteSpace(line)) continue;
                var width = right - bounds.X;
                if (width <= 1) width = Math.Max(1, bounds.Height * 0.65f * line.Length);
                _lines.Add(new Line(box.X + bounds.X, y, width, bounds.Height, line));
                foreach (var rune in line.EnumerateRunes())
                    if (!_codes.ContainsKey(rune)) _codes.Add(rune, checked((ushort)(_codes.Count + 1)));
            }
        }
    }

    public string UnicodeMap()
    {
        var map = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n/CMapName /VexUnicode def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
        foreach (var group in _codes.Chunk(100))
        {
            map.Append(group.Length).Append(" beginbfchar\n");
            foreach (var (rune, code) in group)
            {
                var value = Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(rune.ToString()));
                map.Append('<').Append(code.ToString("X4")).Append("> <").Append(value).Append(">\n");
            }
            map.Append("endbfchar\n");
        }
        return map.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString();
    }

    public string Draw(int start, int end, double scale, double left, double top)
    {
        var draw = new StringBuilder("BT\n/F1 1 Tf\n3 Tr\n");
        foreach (var line in _lines)
        {
            var middle = line.Y + line.Height / 2;
            if (middle < start || middle >= end) continue;
            var encoded = new StringBuilder();
            foreach (var rune in line.Text.EnumerateRunes()) encoded.Append(_codes[rune].ToString("X4"));
            var width = line.Width * scale / (encoded.Length / 4);
            var height = line.Height * scale;
            var x = left + line.X * scale;
            var y = top - (line.Y - start) * scale - height * 0.8;
            draw.Append(FormattableString.Invariant($"{width:F3} 0 0 {height:F3} {x:F3} {y:F3} Tm <{encoded}> Tj\n"));
        }
        return draw.Append("ET\n").ToString();
    }
}
