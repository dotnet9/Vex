namespace StreamMark.AwAUI.Images;

/// <summary>图片加载策略（宿主可配置，不可变）。</summary>
public sealed record ImagePolicy
{
    public static ImagePolicy Default { get; } = new();

    public bool AutoLoad { get; init; } = true;
    public bool AutoLoadHttps { get; init; } = true;
    public bool AllowHttp { get; init; }
    public IReadOnlyCollection<string>? AllowedHosts { get; init; }
    public IReadOnlyCollection<string>? BlockedHosts { get; init; }
    public IReadOnlyList<string> AllowedFileRoots { get; init; } = [];
    public long MaxBytes { get; init; } = 20L * 1024 * 1024;
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
    public int MaxRedirects { get; init; } = 5;
    public string? UserAgent { get; init; } = "StreamMark";

    public string? CheckUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri)
        {
            return "relative url";
        }
        var scheme = uri.Scheme;
        if (string.Equals(scheme, "http", StringComparison.OrdinalIgnoreCase) && !AllowHttp)
        {
            return "http not allowed";
        }
        if (uri.IsFile)
        {
            return null;
        }
        var host = NormalizeHost(uri);
        if (host.Length == 0)
        {
            return null;
        }
        if (BlockedHosts is { Count: > 0 } && MatchesAny(host, BlockedHosts))
        {
            return "host blocked: " + host;
        }
        if (AllowedHosts is not null && !MatchesAny(host, AllowedHosts))
        {
            return "host not allowed: " + host;
        }
        return null;
    }

    internal bool RequiresConsent(Uri? uri)
    {
        if (!AutoLoad)
        {
            return true;
        }
        if (!AutoLoadHttps && uri is not null
            && (string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }
        return false;
    }

    internal static string NormalizeHost(Uri uri)
    {
        var host = uri.IdnHost;
        return string.IsNullOrEmpty(host) ? "" : host.ToLowerInvariant();
    }

    private static bool MatchesAny(string host, IReadOnlyCollection<string> patterns)
    {
        foreach (var raw in patterns)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }
            var pattern = raw.Trim();
            if (pattern.StartsWith("*.", StringComparison.Ordinal))
            {
                pattern = pattern[1..];
            }
            if (pattern.StartsWith('.'))
            {
                if (host.EndsWith(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            else if (string.Equals(host, pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
