using System.Xml;
using System.Xml.Linq;
using AwAUI;
using StreamMark.AwAUI.Extensions;
using RenderOptions = Mermaider.Models.RenderOptions;

namespace StreamMark.Mermaid;

internal enum DiagramKind
{
    Other,
    Flowchart,
    State,
    Class,
    Sequence,
    Block,
}

internal static class MermaidThemer
{
    private const int NeutralPaletteSize = 12;

    public static DiagramKind Detect(string code)
    {
        var inFrontMatter = false;
        foreach (var raw in code.AsSpan().EnumerateLines())
        {
            var line = raw.Trim();
            if (line.IsEmpty) continue;
            if (line.SequenceEqual("---")) { inFrontMatter = !inFrontMatter; continue; }
            if (inFrontMatter || line.StartsWith("%%", StringComparison.Ordinal)) continue;
            if (line.StartsWith("flowchart", StringComparison.Ordinal) || line.StartsWith("graph", StringComparison.Ordinal)) return DiagramKind.Flowchart;
            if (line.StartsWith("stateDiagram", StringComparison.Ordinal)) return DiagramKind.State;
            if (line.StartsWith("classDiagram", StringComparison.Ordinal)) return DiagramKind.Class;
            if (line.StartsWith("sequenceDiagram", StringComparison.Ordinal)) return DiagramKind.Sequence;
            return line.StartsWith("block", StringComparison.Ordinal) ? DiagramKind.Block : DiagramKind.Other;
        }
        return DiagramKind.Other;
    }

    public static RenderOptions Apply(RenderOptions options, MermaidPalette palette, DiagramKind kind)
    {
        var text = CssColorResolver.Format(palette.Text);
        var border = CssColorResolver.Format(palette.NodeBorder);
        options = options with
        {
            Fg = text,
            Muted = text,
            Line = CssColorResolver.Format(palette.Line),
            Accent = border,
            Surface = CssColorResolver.Format(palette.NodeFill),
            Border = border,
            Default = border,
            Gradient = false,
            Elevation = 0,
            Tint = null,
        };

        if (kind != DiagramKind.Other)
        {
            var neutral = CssColorResolver.Format(palette.Neutral);
            options = options with { DataPalette = Enumerable.Repeat(neutral, NeutralPaletteSize).ToArray() };
        }

        return options;
    }

    public static string PaintSvg(string svg, MermaidPalette palette, Color backdrop, DiagramKind kind)
    {
        XDocument document;
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(svg), settings);
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException)
        {
            return svg;
        }

        var paintClusters = kind is DiagramKind.Flowchart or DiagramKind.State or DiagramKind.Class;
        var paintNodes = kind is DiagramKind.Flowchart or DiagramKind.State;
        var clusterFill = CssColorResolver.Format(palette.ClusterFill);
        var clusterBorder = CssColorResolver.Format(palette.ClusterBorder);
        var nodeFill = CssColorResolver.Format(palette.NodeFill);
        var nodeBorder = CssColorResolver.Format(palette.NodeBorder);
        var labelFill = CssColorResolver.Format(DiagramRenderContext.Flatten(palette.EdgeLabel, backdrop));

        var changed = false;
        foreach (var group in document.Descendants().Where(e => e.Name.LocalName == "g").ToList())
        {
            var classes = (string?)group.Attribute("class");
            if (classes is null) continue;

            if (paintClusters && HasClass(classes, "subgraph"))
            {
                PaintCluster(group, clusterFill, clusterBorder);
                changed = true;
            }
            else if (HasClass(classes, "edge-label"))
            {
                PaintEdgeLabel(group, labelFill);
                changed = true;
            }
            else if (paintNodes && HasClass(classes, "node"))
            {
                PaintNode(group, nodeFill, nodeBorder);
                changed = true;
            }
        }

        return changed ? document.ToString(SaveOptions.DisableFormatting) : svg;
    }

    private static bool HasClass(string classes, string name)
    {
        foreach (var part in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == name) return true;
        }
        return false;
    }

    private static void PaintCluster(XElement group, string fill, string border)
    {
        foreach (var element in group.Elements().ToList())
        {
            switch (element.Name.LocalName)
            {
                case "rect":
                    element.SetAttributeValue("fill", fill);
                    element.SetAttributeValue("stroke", border);
                    element.SetAttributeValue("stroke-width", "1");
                    break;
                case "path":
                case "line":
                    element.Remove();
                    break;
            }
        }
    }

    private static void PaintNode(XElement group, string fill, string border)
    {
        foreach (var element in group.Elements())
        {
            var isShape = element.Name.LocalName is "rect" or "polygon" or "circle" or "ellipse" or "path";
            if (isShape && IsDerivedPaint((string?)element.Attribute("fill")))
            {
                element.SetAttributeValue("fill", fill);
            }
            if (IsDerivedPaint((string?)element.Attribute("stroke")))
            {
                element.SetAttributeValue("stroke", border);
            }
        }
    }

    private static bool IsDerivedPaint(string? paint) => paint is not null && paint.StartsWith("color-mix(", StringComparison.Ordinal);

    private static void PaintEdgeLabel(XElement group, string fill)
    {
        foreach (var rect in group.Elements().Where(e => e.Name.LocalName == "rect"))
        {
            rect.SetAttributeValue("fill", fill);
            rect.SetAttributeValue("stroke", "none");
            rect.SetAttributeValue("rx", "4");
            rect.SetAttributeValue("ry", "4");
        }
    }
}
