using System.Text.RegularExpressions;

namespace Vex.Modules.Shell.ViewModels;

public sealed record UpdateNoteVersion(string Version, string Date, IReadOnlyList<UpdateNoteEntry> Entries)
{
    public bool ShowHeader { get; init; }
}

public sealed record UpdateNoteEntry(string? TagKey, string TagText, string Text)
{
    public bool HasTag => TagKey is not null;

    
    
    public bool IsNew => TagKey == VexL.UpdateTagNew;
    public bool IsOptimized => TagKey == VexL.UpdateTagOpt;
    public bool IsFixed => TagKey == VexL.UpdateTagFix;
    public bool IsRemoved => TagKey == VexL.UpdateTagRemove;
}

public sealed record UpdateBubbleGroup(string? TagKey, string TagText, IReadOnlyList<string> Items)
{
    public bool IsNew => TagKey == VexL.UpdateTagNew;
    public bool IsOptimized => TagKey == VexL.UpdateTagOpt;
    public bool IsFixed => TagKey == VexL.UpdateTagFix;
    public bool IsRemoved => TagKey == VexL.UpdateTagRemove;
}

public static partial class UpdateReleaseNotesParser
{
    
    
    [GeneratedRegex(@"\n## V(\d+(?:\.\d+)+)（([^）\n]+)）\n([\s\S]*?)(?=\n## V\d+(?:\.\d+)+（|$)")]
    private static partial Regex SectionPattern();

    
    
    
    
    [GeneratedRegex(@"^- (?:[^\[]*)\[([^]]+)\]-(.*)$")]
    private static partial Regex EntryPattern();

        public static IReadOnlyList<UpdateNoteVersion> Parse(string? notes, Func<string, string> resolve)
    {
        if (string.IsNullOrWhiteSpace(notes)) return [];
        
        
        notes = notes.Replace("\r\n", "\n");
        var sections = SectionPattern().Matches("\n" + notes).Select(section => new UpdateNoteVersion(
            section.Groups[1].Value, section.Groups[2].Value.Trim(), Entries(section.Groups[3].Value, resolve))).ToList();
        
        
        return sections.Count > 0 ? sections : [new UpdateNoteVersion("", "", Entries(notes, resolve))];
    }

    private static IReadOnlyList<UpdateNoteEntry> Entries(string body, Func<string, string> resolve) => body
        .Split('\n')
        .Select(line => line.Trim())
        .Where(line => line.Length > 0)
        .Select(line =>
        {
            var match = EntryPattern().Match(line);
            var key = match.Success ? VexReleaseTag.KeyOf(match.Groups[1].Value, resolve) : null;
            return key is not null
                ? new UpdateNoteEntry(key, resolve(key), match.Groups[2].Value.Trim())
                : new UpdateNoteEntry(null, string.Empty, line.StartsWith("- ") ? line[2..].Trim() : line);
        })
        .ToList();
}
