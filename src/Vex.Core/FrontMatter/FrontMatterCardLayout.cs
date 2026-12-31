using System;
using System.Collections.Generic;
using System.Linq;

namespace Vex.Core.FrontMatter;

public sealed record FrontMatterChip(string Label, string Kind);

public sealed record FrontMatterCardLayout(
    string Cover,
    string Title,
    IReadOnlyList<FrontMatterChip> Chips,
    IReadOnlyList<FrontMatterEntry> Others)
{
    private static readonly string[] CoverKeys = ["cover", "banner", "image"];
    private static readonly string[] TitleKeys = ["title"];
    private static readonly string[] CategoryKeys = ["categories", "category"];
    private static readonly string[] TagKeys = ["tags", "tag", "keywords"];
    private static readonly string[] DateKeys = ["date"];
    private static readonly string[] ImageExtensions =
        [".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".avif", ".bmp", ".ico"];

    public static FrontMatterCardLayout Create(IReadOnlyList<FrontMatterEntry> entries)
    {
        var cover = string.Empty;
        var coverTaken = false;
        var title = string.Empty;
        var chips = new List<FrontMatterChip>();
        var others = new List<FrontMatterEntry>();
        foreach (var entry in entries)
        {
            var key = entry.Key.Trim();
            var value = entry.Value.Trim();
            if (Matches(key, CoverKeys))
            {
                if (!coverTaken && LooksLikeImage(value))
                {
                    cover = value;
                    coverTaken = true;
                    continue;
                }
            }
            else if (Matches(key, TitleKeys))
            {
                if (title.Length == 0 && value.Length > 0)
                {
                    title = value;
                    continue;
                }
            }
            else if (Matches(key, CategoryKeys))
            {
                AddChips(chips, value, "category");
                continue;
            }
            else if (Matches(key, TagKeys))
            {
                AddChips(chips, value, "tag");
                continue;
            }
            else if (Matches(key, DateKeys) && value.Length > 0)
            {
                AddChip(chips, value, "date");
                continue;
            }
            others.Add(entry);
        }
        return new FrontMatterCardLayout(cover, title, chips, others);
    }

    private static bool Matches(string key, string[] keys) =>
        keys.Contains(key, StringComparer.OrdinalIgnoreCase);

    private static void AddChips(List<FrontMatterChip> chips, string value, string kind)
    {
        var normalized = value.Trim();
        if (normalized.StartsWith('[') && normalized.EndsWith(']'))
        {
            normalized = normalized[1..^1];
        }
        var parts = normalized.Split([',', '，', ';', '；', '、'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            AddChip(chips, part, kind);
        }
    }

    private static void AddChip(List<FrontMatterChip> chips, string label, string kind)
    {
        var trimmed = label.Trim();
        if (trimmed.Length == 0) return;
        if (chips.Any(chip => chip.Kind == kind && string.Equals(chip.Label, trimmed, StringComparison.OrdinalIgnoreCase))) return;
        chips.Add(new FrontMatterChip(trimmed, kind));
    }

    public static bool LooksLikeImage(string value)
    {
        var candidate = value.Trim().Trim('"', '\'');
        if (candidate.Length == 0) return false;
        var queryIndex = candidate.IndexOfAny(['?', '#']);
        var path = queryIndex >= 0 ? candidate[..queryIndex] : candidate;
        return HasImageExtension(path);
    }

    private static bool HasImageExtension(string value)
    {
        var dot = value.LastIndexOf('.');
        if (dot < 0 || dot == value.Length - 1) return false;
        var extension = value[dot..].ToLowerInvariant();
        return ImageExtensions.Contains(extension);
    }
}
