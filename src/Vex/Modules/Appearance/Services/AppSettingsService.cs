using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Vex.Serialization;

namespace Vex.Modules.Appearance.Services;

public sealed class CustomTypographySetting
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Light { get; set; } = "#4338CA";
    public string Dark { get; set; } = "#818CF8";
    public string DecorationLight { get; set; } = string.Empty;
    public string DecorationDark { get; set; } = string.Empty;
    public double Leading { get; set; } = 1.9;
    public string HeadingStyle { get; set; } = "bar";
    public string FontFamily { get; set; } = "sans";

    public Vex.Modules.Appearance.Services.CustomTypographySpec ToSpec() => new(
        Key, Name, Light, Dark, DecorationLight, DecorationDark, Leading, HeadingStyle, FontFamily);
}

public sealed class AppSettings
{
    public string Theme { get; set; } = "light";
    public string Density { get; set; } = "normal";
    public WritingPreferences Writing { get; set; } = new();
    public string Typography { get; set; } = "Simple";
    public string Palette { get; set; } = "teal";
    public CustomPalette[] CustomPalettes { get; set; } = [];
    public CustomTypographySetting[] CustomTypographies { get; set; } = [];
    public string Language { get; set; } = "zh-CN";
    public string Layout { get; set; } = "instant";
    public List<string> WorkspaceRoots { get; set; } = [];
    public Dictionary<string, string> WorkspaceAssignments { get; set; } = [];
    public string? ActiveWorkspaceRoot { get; set; }
    public bool AutoSave { get; set; }
    public int AutoSaveDelayMilliseconds { get; set; } = 2000;
    public double EditorFontSize { get; set; } = 15;
    public string EditorFontFamily { get; set; } = "\"Cascadia Code\", Consolas, \"Microsoft YaHei UI\", monospace";
    public bool McpEnabled { get; set; }
    public int McpPort { get; set; } = 17891;
    public string McpToken { get; set; } = string.Empty;
    public bool McpRequireConfirmation { get; set; } = true;
    public string McpAccessScope { get; set; } = "CurrentDocument";
    public string? McpAllowedWorkspacePath { get; set; }
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }
    public int? MindMapSummaryLength { get; set; }
    public bool? MindMapShowParagraphs { get; set; }
    public bool? MindMapShowLists { get; set; }
    public bool? MindMapShowBlocks { get; set; }
    public string? MapStyle { get; set; }
    public string? MapLayout { get; set; }
    public bool IsFocusMode { get; set; }
    public bool IsTypewriterMode { get; set; }
    public bool AlwaysOnTop { get; set; }
    public string DefaultEncoding { get; set; } = "utf-8";
    public string DefaultNewline { get; set; } = "system";
    public string DefaultExportFormat { get; set; } = "html";
    public string? DefaultExportDirectory { get; set; }
    public bool ExportOpenAfter { get; set; }
    public string PdfSize { get; set; } = "A4";
    public double PdfMargin { get; set; } = 10;
    public string ImagePasteMode { get; set; } = "file";
    public bool GitAutoCommit { get; set; }
    public int GitAutoCommitIntervalMinutes { get; set; } = 10;
    public string GitAutoCommitMessage { get; set; } = "chore: auto commit {date}";
    public List<string> ExpandedFolders { get; set; } = [];
    public string FileSortKey { get; set; } = "group";
    public string FileListKey { get; set; } = "tree";
    public string LinkOpenMode { get; set; } = "app";
    public string ExternalEditorPath { get; set; } = string.Empty;
    public List<string> CollapsedOutlineSections { get; set; } = [];
    public double? SidebarWidth { get; set; }
}

public sealed class AppSettingsService
{
    private readonly string _storePath;
    private readonly object _gate = new();

    public AppSettingsService(string storePath)
    {
        _storePath = storePath;
    }

    public static AppSettingsService CreateDefault()
    {
        return new AppSettingsService(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VexNext", "settings.json"));
    }

    public AppSettings Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_storePath))
                {
                    return new AppSettings();
                }
                var settings = JsonSerializer.Deserialize(File.ReadAllText(_storePath), VexJsonContext.Default.AppSettings);
                return settings ?? new AppSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Load] {error}", error);
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            try
            {
                var directory = Path.GetDirectoryName(_storePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                var temporary = _storePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(settings, VexJsonContext.Default.AppSettings));
                File.Move(temporary, _storePath, overwrite: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Save] {error}", error);
            }
        }
    }

    public void Update(Action<AppSettings> update)
    {
        lock (_gate)
        {
            var settings = Load();
            update(settings);
            Save(settings);
        }
    }
}
