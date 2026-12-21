namespace StreamMark.AwAUI.Extensions;

public enum LinkDecision
{
    /// <summary>可以打开。</summary>
    Allow,

    /// <summary>可以打开，但宿主应先请用户确认。</summary>
    Confirm,

    /// <summary>禁止：显示为普通文字，不可点击。</summary>
    Block,
}

/// <summary>
/// 链接安全策略（<see cref="MarkdownServices.Links"/>）：默认只允许 https / http / mailto，
/// 文内锚点（<c>#…</c>）和相对地址交给宿主。
/// </summary>
public sealed record LinkPolicy
{
    public static LinkPolicy Default { get; } = new();

    /// <summary>允许的协议（不区分大小写）。</summary>
    public IReadOnlyCollection<string> AllowedSchemes { get; init; } = ["https", "http", "mailto"];

    /// <summary>允许相对地址与文内锚点。</summary>
    public bool AllowRelative { get; init; } = true;

    /// <summary>允许的链接也要求宿主先确认。</summary>
    public bool RequireConfirmation { get; init; }

    /// <summary>链接文字看起来像另一个网址时要求确认。</summary>
    public bool ConfirmMismatchedText { get; init; } = true;

    /// <summary>宿主的附加判断（在内置规则之后调用，可以收紧或放宽）。</summary>
    public Func<string, LinkDecision, LinkDecision>? Override { get; init; }

    public LinkDecision Evaluate(string url, string? text = null)
    {
        var decision = EvaluateCore(url.Trim(), text);
        return Override?.Invoke(url, decision) ?? decision;
    }

    private LinkDecision EvaluateCore(string url, string? text)
    {
        if (url.Length == 0)
        {
            return LinkDecision.Block;
        }
        var colon = url.IndexOf(':');
        var slash = url.IndexOfAny(['/', '?', '#']);
        if (colon < 0 || (slash >= 0 && slash < colon))
        {
            return AllowRelative ? LinkDecision.Allow : LinkDecision.Block;
        }
        var scheme = url[..colon];
        if (scheme.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('+' or '-' or '.')))
        {
            return LinkDecision.Block;
        }
        if (!AllowedSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase))
        {
            return LinkDecision.Block;
        }
        if (RequireConfirmation)
        {
            return LinkDecision.Confirm;
        }
        if (ConfirmMismatchedText && text is not null && LooksMismatched(url, text))
        {
            return LinkDecision.Confirm;
        }
        return LinkDecision.Allow;
    }

    private static bool LooksMismatched(string url, string text)
    {
        text = text.Trim();
        if (!text.Contains('.') || text.Contains(' '))
        {
            return false;
        }
        var candidate = text.Contains("://", StringComparison.Ordinal) ? text : "https://" + text;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var shown) || !Uri.TryCreate(url, UriKind.Absolute, out var actual))
        {
            return false;
        }
        if (shown.Host.Length == 0 || !shown.Host.Contains('.'))
        {
            return false;
        }
        static string Strip(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
        return !string.Equals(Strip(shown.Host), Strip(actual.Host), StringComparison.OrdinalIgnoreCase);
    }
}
