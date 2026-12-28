using System;
using System.Collections.Generic;
using Vex.Services;

namespace Vex.Modules.Help.Services;

public static class ChangelogMarkers
{
    public static IReadOnlyDictionary<string, string> For(I18nService i18n)
    {
        var markers = new Dictionary<string, string>(StringComparer.Ordinal);
        Collect(markers, i18n.T(Lang.ReleaseTags.UpdateTagSourceNew), Vex.Core.Services.UpdateChangelog.KindNew);
        Collect(markers, i18n.T(Lang.ReleaseTags.UpdateTagSourceOpt), Vex.Core.Services.UpdateChangelog.KindOpt);
        Collect(markers, i18n.T(Lang.ReleaseTags.UpdateTagSourceFix), Vex.Core.Services.UpdateChangelog.KindFix);
        Collect(markers, i18n.T(Lang.ReleaseTags.UpdateTagSourceRemove), Vex.Core.Services.UpdateChangelog.KindRemove);
        return markers;
    }

    private static void Collect(Dictionary<string, string> markers, string spec, string kind)
    {
        foreach (var marker in spec.Split('|'))
        {
            var trimmed = marker.Trim();
            if (trimmed.Length > 0) markers[trimmed] = kind;
        }
    }
}
