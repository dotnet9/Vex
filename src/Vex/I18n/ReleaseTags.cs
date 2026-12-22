
#nullable enable
using System;
using System.Collections.Generic;

namespace Vex;

public static class VexReleaseTag
{
        public static string? KeyOf(string source, Func<string, string> resolve)
    {
        foreach (var pair in Pairs)
        {
            if (string.Equals(resolve(pair.SourceKey), source, StringComparison.Ordinal)) return pair.LabelKey;
        }

        return null;
    }

    private static readonly IReadOnlyList<(string SourceKey, string LabelKey)> Pairs =
    [
        (Lang.ReleaseTags.UpdateTagSourceNew, Lang.ReleaseTags.UpdateTagNew),
        (Lang.ReleaseTags.UpdateTagSourceOpt, Lang.ReleaseTags.UpdateTagOpt),
        (Lang.ReleaseTags.UpdateTagSourceFix, Lang.ReleaseTags.UpdateTagFix),
        (Lang.ReleaseTags.UpdateTagSourceRemove, Lang.ReleaseTags.UpdateTagRemove),
    ];
}
