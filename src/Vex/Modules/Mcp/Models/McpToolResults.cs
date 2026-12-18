using System.Text.Json.Serialization;

namespace Vex.Modules.Mcp.Models;

public sealed record CommittedResult([property: JsonPropertyName("committed")] bool Committed);
public sealed record PushedResult([property: JsonPropertyName("pushed")] bool Pushed);
public sealed record TagCreatedResult([property: JsonPropertyName("created")] bool Created, [property: JsonPropertyName("pushed")] bool Pushed);
public sealed record PulledResult([property: JsonPropertyName("pulled")] bool Pulled);
public sealed record HtmlResult([property: JsonPropertyName("html")] string Html);
public sealed record AuditEntriesResult([property: JsonPropertyName("entries")] string[] Entries, [property: JsonPropertyName("logPath")] string LogPath);
public sealed record FilesResult([property: JsonPropertyName("files")] string[] Files);
public sealed record ReplaceCharactersResult([property: JsonPropertyName("replaced")] bool Replaced, [property: JsonPropertyName("characters")] int Characters);
public sealed record ApplyInsertResult([property: JsonPropertyName("applied")] bool Applied, [property: JsonPropertyName("offset")] int Offset, [property: JsonPropertyName("inserted")] int Inserted);
public sealed record InsertedResult([property: JsonPropertyName("inserted")] bool Inserted, [property: JsonPropertyName("offset")] int Offset);
public sealed record ReplacedOffsetResult([property: JsonPropertyName("replaced")] bool Replaced, [property: JsonPropertyName("offset")] int Offset);
public sealed record ReplacedCountResult([property: JsonPropertyName("replaced")] int Replaced);
public sealed record UndoResult([property: JsonPropertyName("undone")] bool Undone, [property: JsonPropertyName("characters")] int Characters);
public sealed record RedoResult([property: JsonPropertyName("redone")] bool Redone, [property: JsonPropertyName("characters")] int Characters);
public sealed record OpenedResult([property: JsonPropertyName("opened")] bool Opened, [property: JsonPropertyName("filePath")] string FilePath);
public sealed record CreatedResult([property: JsonPropertyName("created")] bool Created, [property: JsonPropertyName("filePath")] string FilePath);
public sealed record SavedResult([property: JsonPropertyName("saved")] bool Saved, [property: JsonPropertyName("filePath")] string FilePath);
public sealed record RefreshedResult([property: JsonPropertyName("refreshed")] bool Refreshed);
public sealed record ThemeResult([property: JsonPropertyName("theme")] string Theme);
public sealed record TypographyResult([property: JsonPropertyName("typography")] string Typography);
public sealed record LanguageResult([property: JsonPropertyName("language")] string Language);
public sealed record LayoutResult([property: JsonPropertyName("applied")] bool Applied, [property: JsonPropertyName("layout")] string Layout);
public sealed record TabResult([property: JsonPropertyName("tab")] string Tab, [property: JsonPropertyName("applied")] bool Applied, [property: JsonPropertyName("note")] string Note);
public sealed record PanelResult([property: JsonPropertyName("panel")] string Panel, [property: JsonPropertyName("opened")] bool Opened);
public sealed record CommandResult([property: JsonPropertyName("command")] string Command, [property: JsonPropertyName("applied")] bool Applied);
public sealed record ExportedResult([property: JsonPropertyName("exported")] bool Exported, [property: JsonPropertyName("target")] string Target);
public sealed record CopyTextResult([property: JsonPropertyName("target")] string Target, [property: JsonPropertyName("text")] string Text, [property: JsonPropertyName("html")] string Html);
public sealed record CopyHtmlResult([property: JsonPropertyName("target")] string Target, [property: JsonPropertyName("html")] string Html);
public sealed record McpChangeRow([property: JsonPropertyName("path")] string Path, [property: JsonPropertyName("kindLabel")] string KindLabel);
public sealed record McpGitStatusResult(
    [property: JsonPropertyName("hasRepo")] bool HasRepo,
    [property: JsonPropertyName("repoName")] string RepoName,
    [property: JsonPropertyName("branch")] string Branch,
    [property: JsonPropertyName("aheadBy")] int? AheadBy,
    [property: JsonPropertyName("behindBy")] int? BehindBy,
    [property: JsonPropertyName("changes")] McpChangeRow[] Changes);
public sealed record McpDocumentResult(
    [property: JsonPropertyName("filePath")] string? FilePath,
    [property: JsonPropertyName("fileName")] string? FileName,
    [property: JsonPropertyName("markdown")] string Markdown,
    [property: JsonPropertyName("isDirty")] bool IsDirty);
public sealed record McpOutlineRow(
    [property: JsonPropertyName("level")] int Level,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("line")] int Line);
public sealed record McpOutlineResult([property: JsonPropertyName("outline")] McpOutlineRow[] Outline);
public sealed record McpSelectionResult(
    [property: JsonPropertyName("startOffset")] int StartOffset,
    [property: JsonPropertyName("length")] int Length,
    [property: JsonPropertyName("text")] string Text);
public sealed record McpAppStatusResult(
    [property: JsonPropertyName("statusText")] string StatusText,
    [property: JsonPropertyName("layout")] string Layout,
    [property: JsonPropertyName("theme")] string Theme,
    [property: JsonPropertyName("palette")] string Palette,
    [property: JsonPropertyName("typography")] string Typography,
    [property: JsonPropertyName("language")] string Language,
    [property: JsonPropertyName("filePath")] string? FilePath,
    [property: JsonPropertyName("isDirty")] bool IsDirty,
    [property: JsonPropertyName("wordCount")] int WordCount,
    [property: JsonPropertyName("characterCount")] int CharacterCount);
public sealed record McpUiStateResult(
    [property: JsonPropertyName("layout")] string Layout,
    [property: JsonPropertyName("theme")] string Theme,
    [property: JsonPropertyName("palette")] string Palette,
    [property: JsonPropertyName("typography")] string Typography,
    [property: JsonPropertyName("language")] string Language,
    [property: JsonPropertyName("isFocusMode")] bool IsFocusMode,
    [property: JsonPropertyName("isTypewriterMode")] bool IsTypewriterMode,
    [property: JsonPropertyName("isGitVisible")] bool IsGitVisible,
    [property: JsonPropertyName("wordCount")] int WordCount);
