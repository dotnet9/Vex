using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using AwAUI;
using AwAUI.Svg;
using StreamMark.AwAUI.Extensions;
using StreamMark.AwAUI.Rendering;

namespace Vex.Modules.Workspace.Services;

public sealed record BlockMediaToken(int Start, int Length, string Label, string Url, bool Image);

public static class BlockMediaMenuService
{
    private static readonly Regex ImageToken = new("^!\\[([^\\]]*)\\]\\(([^)\\s]+)\\)", RegexOptions.Compiled);
    private static readonly Regex LinkToken = new("^\\[([^\\]]*)\\]\\(([^)\\s]+)\\)", RegexOptions.Compiled);
    private static readonly Regex InvalidUrl = new("\\s|[()]", RegexOptions.Compiled);
    private static readonly Regex InvalidLabel = new("[\\[\\]\\r\\n]", RegexOptions.Compiled);

    public static string? DetectKind(string raw)
    {
        var trimmed = raw.TrimStart();
        if (trimmed.StartsWith("![", StringComparison.Ordinal))
        {
            return ImageToken.Match(trimmed).Success ? "image" : null;
        }
        if (trimmed.StartsWith("$$", StringComparison.Ordinal)) return "math";
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed.StartsWith("```mermaid", StringComparison.Ordinal) ? "mermaid" : "code";
        }
        var link = LinkToken.Match(trimmed);
        return link.Success && !link.Groups[1].Value.StartsWith("!", StringComparison.Ordinal) ? "link" : null;
    }

    public static BlockMediaToken? ParseToken(string raw)
    {
        var trimmed = raw.TrimStart();
        var offset = raw.Length - trimmed.Length;
        if (trimmed.StartsWith("![", StringComparison.Ordinal))
        {
            var match = ImageToken.Match(trimmed);
            if (!match.Success) return null;
            return new BlockMediaToken(offset + match.Index, match.Length, match.Groups[1].Value, match.Groups[2].Value, true);
        }
        var link = LinkToken.Match(trimmed);
        if (!link.Success || link.Groups[1].Value.StartsWith("!", StringComparison.Ordinal)) return null;
        return new BlockMediaToken(offset + link.Index, link.Length, link.Groups[1].Value, link.Groups[2].Value, false);
    }

    public static string ReplaceToken(string raw, BlockMediaToken token, string label, string url)
    {
        var head = raw[..token.Start] + (token.Image ? "!" : string.Empty) + "[" + label + "](" + url + ")";
        return head + raw[(token.Start + token.Length)..];
    }

    public static string DiagramCode(string raw)
    {
        var lines = raw.Replace("\r\n", "\n").Split('\n');
        if (lines.Length < 2) return string.Empty;
        return string.Join("\n", lines.Skip(1).TakeWhile(line => !line.TrimStart().StartsWith("```", StringComparison.Ordinal)));
    }

    public static bool IsValidUrl(string url) =>
        url.Length > 0 && !InvalidUrl.IsMatch(url);

    public static bool IsValidLabel(string label) => !InvalidLabel.IsMatch(label);

    public static SvgDocument? RenderDiagramSvg(string code, MarkdownStyle style)
    {
        try
        {
            var backdrop = style.IsDark ? Color.FromRgb(0x1E, 0x1E, 0x1E) : Color.White;
            var surface = DiagramRenderContext.Flatten(style.CodeBackgroundColor, backdrop);
            var context = new DiagramRenderContext(
                style.IsDark,
                DiagramRenderContext.Flatten(style.ForegroundColor, surface),
                surface,
                DiagramRenderContext.Flatten(style.LinkForegroundColor, surface),
                style.FontFamilies.Count > 0 ? style.FontFamilies[0] : null,
                style.FontSize);
            if (VexMermaidDiagramRenderer.Shared.Render(code, context, CancellationToken.None) is not { } result) return null;
            using (result)
            {
                return VexMermaidDiagramRenderer.ExtractSvg(result) is { } svg
                    ? SvgDocument.Parse(svg, VexSvgDiagramResult.SharedParseOptions.Value)
                    : null;
            }
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[BlockMediaMenu] {error}", error);
            return null;
        }
    }
}
