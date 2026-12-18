using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vex.Core.Export;

public enum WechatAuditSeverity
{
    Info,
    Warning,
}

public enum WechatAuditCode
{
    ExternalLinks,
    RemoteImages,
    MermaidBlocks,
    MathBlocks,
    HtmlBlocks,
    WordCount,
}

public sealed record WechatAuditIssue(WechatAuditSeverity Severity, WechatAuditCode Code, int Count);

public sealed record WechatAuditReport(
    int ExternalLinks,
    int AnchorLinks,
    int RemoteImages,
    int LocalImages,
    int MermaidBlocks,
    int MathBlocks,
    int HtmlBlocks,
    int WordCount,
    int ReadingMinutes,
    IReadOnlyList<WechatAuditIssue> Issues)
{
    public bool HasWarnings => Issues.Any(issue => issue.Severity == WechatAuditSeverity.Warning);
}

public static partial class WechatPublishAudit
{
    public const int ReadingWordsPerMinute = 400;

    [GeneratedRegex("```[\\s\\S]*?```|~~~[\\s\\S]*?~~~")]
    private static partial Regex FencePattern();

    [GeneratedRegex("\\$\\$[\\s\\S]+?\\$\\$")]
    private static partial Regex MathBlockPattern();

    [GeneratedRegex("!\\[[^\\]\\n]*\\]\\([^)\\n]*\\)")]
    private static partial Regex ImagePattern();

    [GeneratedRegex("(?<!!)\\[[^\\]\\n]*\\]\\(([^)\\n]*)\\)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex("<[^>]+\\s*/?>")]
    private static partial Regex HtmlTagPattern();

    [GeneratedRegex("[\\u4e00-\\u9fff\\u3040-\\u30ff\\uac00-\\ud7af]")]
    private static partial Regex CjkPattern();

    [GeneratedRegex("[A-Za-z0-9][A-Za-z0-9'_\\-]*")]
    private static partial Regex LatinWordPattern();

    public static WechatAuditReport Analyze(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);

        var externalLinks = 0;
        var anchorLinks = 0;
        foreach (var match in LinkPattern().Matches(markdown).Cast<Match>())
        {
            var url = match.Groups[1].Value.Trim();
            if (url.Length == 0)
            {
                continue;
            }
            var isRemote = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
            if (isRemote) externalLinks += 1;
            else anchorLinks += 1;
        }

        var remoteImages = 0;
        var localImages = 0;
        foreach (var match in ImagePattern().Matches(markdown).Cast<Match>())
        {
            var opening = match.Value.LastIndexOf("](", StringComparison.Ordinal);
            var url = match.Value[(opening + 2)..^1].Trim();
            var isRemote = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
            if (isRemote) remoteImages += 1;
            else if (!url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) localImages += 1;
        }

        var mermaidBlocks = FencePattern().Matches(markdown)
            .Cast<Match>()
            .Count(match => match.Value.StartsWith("```mermaid", StringComparison.OrdinalIgnoreCase)
                || match.Value.StartsWith("~~~mermaid", StringComparison.OrdinalIgnoreCase));
        var htmlBlocks = HtmlTagPattern().Matches(markdown).Count;

        var fencedFree = FencePattern().Replace(markdown, string.Empty);
        var mathBlocks = MathBlockPattern().Matches(fencedFree).Count;
        var prose = HtmlTagPattern().Replace(ImagePattern().Replace(fencedFree, string.Empty), string.Empty);
        var wordCount = CjkPattern().Matches(prose).Count + LatinWordPattern().Matches(prose).Count;
        var readingMinutes = wordCount == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(wordCount / (double)ReadingWordsPerMinute));

        var issues = new List<WechatAuditIssue>();
        if (externalLinks > 0) issues.Add(new(WechatAuditSeverity.Warning, WechatAuditCode.ExternalLinks, externalLinks));
        if (remoteImages > 0) issues.Add(new(WechatAuditSeverity.Warning, WechatAuditCode.RemoteImages, remoteImages));
        if (mermaidBlocks > 0) issues.Add(new(WechatAuditSeverity.Warning, WechatAuditCode.MermaidBlocks, mermaidBlocks));
        if (mathBlocks > 0) issues.Add(new(WechatAuditSeverity.Warning, WechatAuditCode.MathBlocks, mathBlocks));
        if (htmlBlocks > 0) issues.Add(new(WechatAuditSeverity.Warning, WechatAuditCode.HtmlBlocks, htmlBlocks));
        if (wordCount > 0) issues.Add(new(WechatAuditSeverity.Info, WechatAuditCode.WordCount, wordCount));

        return new WechatAuditReport(
            externalLinks, anchorLinks, remoteImages, localImages,
            mermaidBlocks, mathBlocks, htmlBlocks, wordCount, readingMinutes,
            issues);
    }
}
