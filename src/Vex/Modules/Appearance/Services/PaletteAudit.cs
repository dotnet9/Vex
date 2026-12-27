using System;
using System.Collections.Generic;

namespace Vex.Modules.Appearance.Services;

public sealed record PaletteAuditIssue(string Key, double Value, bool Dark);

public static class PaletteAudit
{
    private const double InkPaperMinimum = 10;
    private const double AccentMinimum = 3;
    private const double TextMinimum = 4.5;
    private const double LightPaperLuminance = 0.90;
    private const double DarkPaperLuminance = 0.12;

    public static IReadOnlyList<PaletteAuditIssue> Issues(PaletteColors colors, bool dark)
    {
        var issues = new List<PaletteAuditIssue>();
        var paper = colors.Paper;
        var surface = colors.Surface;
        Need(issues, Vex.Lang.AppearanceMenu.WBPaletteIssueInkPaper, Contrast(colors.Ink, paper), InkPaperMinimum, dark);
        Need(issues, Vex.Lang.AppearanceMenu.WBPaletteIssueAccentPaper, Contrast(colors.Accent, paper), AccentMinimum, dark);
        Need(issues, Vex.Lang.AppearanceMenu.WBPaletteIssueAccentSurface, Contrast(colors.Accent, surface), AccentMinimum, dark);
        Need(issues, Vex.Lang.AppearanceMenu.WBPaletteIssueOnAccent, Contrast(OnAccent(colors.Accent), colors.Accent), TextMinimum, dark);
        Need(issues, Vex.Lang.AppearanceMenu.WBPaletteIssueMutedPaper, Contrast(Mix(colors.Ink, paper, 0.66), paper), TextMinimum, dark);
        var luminance = Luminance(paper);
        if (dark && luminance > DarkPaperLuminance)
            issues.Add(new PaletteAuditIssue(Vex.Lang.AppearanceMenu.WBPaletteIssuePaperLumaDark, luminance, dark));
        if (!dark && luminance < LightPaperLuminance)
            issues.Add(new PaletteAuditIssue(Vex.Lang.AppearanceMenu.WBPaletteIssuePaperLumaLight, luminance, dark));
        return issues;
    }

    private static void Need(List<PaletteAuditIssue> issues, string key, double ratio, double minimum, bool dark)
    {
        if (ratio < minimum) issues.Add(new PaletteAuditIssue(key, ratio, dark));
    }

    internal static double Luminance(string color)
    {
        var channels = Rgb(color);
        double sum = 0;
        for (var index = 0; index < 3; index++)
        {
            var value = channels[index] / 255d;
            var linear = value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            sum += linear * (index == 0 ? 0.2126 : index == 1 ? 0.7152 : 0.0722);
        }
        return sum;
    }

    internal static double Contrast(string a, string b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static string OnAccent(string accent) => Contrast("#FFFFFF", accent) > Contrast("#000000", accent) ? "#FFFFFF" : "#000000";

    private static string Mix(string a, string b, double weightA)
    {
        var from = Rgb(a);
        var to = Rgb(b);
        return Hex((from[0] * weightA + to[0] * (1 - weightA),
            from[1] * weightA + to[1] * (1 - weightA),
            from[2] * weightA + to[2] * (1 - weightA)));
    }

    private static int[] Rgb(string color)
    {
        var value = color.AsSpan(1);
        return [Convert.ToInt32(value[0..2].ToString(), 16), Convert.ToInt32(value[2..4].ToString(), 16), Convert.ToInt32(value[4..6].ToString(), 16)];
    }

    private static string Hex((double R, double G, double B) channels) =>
        "#" + Channel(channels.R) + Channel(channels.G) + Channel(channels.B);

    private static string Channel(double value) =>
        ((int)Math.Round(Math.Min(255, Math.Max(0, value)))).ToString("X2");
}
