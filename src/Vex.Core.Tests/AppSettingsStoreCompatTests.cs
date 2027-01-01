using System.Text.Json;
using Vex.Core.Models;
using Vex.Core.Services;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class AppSettingsStoreCompatTests : IDisposable
{
    private readonly string _storePath;

    public AppSettingsStoreCompatTests()
    {
        _storePath = Path.Combine(Path.GetTempPath(), "vex-settings-tests", Guid.NewGuid().ToString("N"), "settings.json");
        AppSettingsStore.ConfigFilePathOverride = _storePath;
    }

    public void Dispose()
    {
        AppSettingsStore.ConfigFilePathOverride = TestSettingsGuard.ProcessDefaultPath;
        var directory = Path.GetDirectoryName(_storePath)!;
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void ReadsLegacyDictionaryFileWrittenByReleasedVersions()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        File.WriteAllText(_storePath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["ThemeKey"] = "dark",
            ["PaletteKey"] = "aurora",
            ["CultureName"] = "ja-JP",
            ["WindowX"] = "120",
            ["WindowY"] = "80",
            ["BodyFontSize"] = "18",
            ["GitAutoCommit"] = "True",
            ["GitAutoCommitInterval"] = "15",
            ["CollapsedOutlineSections"] = "2:引言\n2:背景",
            ["McpServerPort"] = "18000",
        }));

        var settings = new AppSettingsStore().Current;

        Assert.Equal("dark", settings.ThemeKey);
        Assert.Equal("aurora", settings.PaletteKey);
        Assert.Equal("ja-JP", settings.CultureName);
        Assert.Equal(120, settings.WindowX);
        Assert.Equal(80, settings.WindowY);
        Assert.Equal(18, settings.BodyFontSize);
        Assert.True(settings.GitAutoCommit);
        Assert.Equal(15, settings.GitAutoCommitInterval);
        Assert.Equal("2:引言\n2:背景", settings.CollapsedOutlineSections);
        Assert.Equal(18000, settings.McpServerPort);
    }

    [Fact]
    public void UnknownChoiceValuesFallBackToDefaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        File.WriteAllText(_storePath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["UiDensity"] = "giant",
            ["MdSize"] = "huge",
            ["DefaultEncoding"] = "utf-16",
            ["MotionMode"] = "extreme",
        }));

        var settings = new AppSettingsStore().Current;

        Assert.Equal("normal", settings.UiDensity);
        Assert.Equal("normal", settings.MdSize);
        Assert.Equal("utf-8", settings.DefaultEncoding);
        Assert.Equal("full", settings.MotionMode);
    }

    [Fact]
    public void ExportFormatPersistedValuesRoundTrip()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        File.WriteAllText(_storePath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["ExportFormat"] = "EPUB",
        }));
        Assert.Equal("EPUB", new AppSettingsStore().Current.ExportFormat);

        File.WriteAllText(_storePath, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["ExportFormat"] = "HTML",
        }));
        Assert.Equal("HTML", new AppSettingsStore().Current.ExportFormat);
    }

    [Fact]
    public void UpdatePersistsNewKeysForOtherConsumers()
    {
        var store = new AppSettingsStore();
        store.Update(s => s with
        {
            ThemeKey = "dark",
            WorkbenchLayout = "source-map",
            LinkOpenMode = "editor",
            ExternalEditorPath = @"D:\编辑器\edit.exe",
            ImagePasteMode = "clipboard",
            MindMapShowBlocks = true,
            FileListKey = "list",
            EditorFontFamily = "Consolas",
            WorkspaceAssignments = """{"a":"b"}""",
            ExpandedFolders = ["D:\\笔记\\章节", "D:\\笔记\\草稿"],
            WorkspaceRoots = ["D:\\笔记"],
        });

        var reloaded = new AppSettingsStore().Current;

        Assert.Equal("dark", reloaded.ThemeKey);
        Assert.Equal("source-map", reloaded.WorkbenchLayout);
        Assert.Equal("editor", reloaded.LinkOpenMode);
        Assert.Equal(@"D:\编辑器\edit.exe", reloaded.ExternalEditorPath);
        Assert.Equal("clipboard", reloaded.ImagePasteMode);
        Assert.True(reloaded.MindMapShowBlocks);
        Assert.Equal("list", reloaded.FileListKey);
        Assert.Equal("Consolas", reloaded.EditorFontFamily);
        Assert.Equal("""{"a":"b"}""", reloaded.WorkspaceAssignments);
        Assert.Equal(2, reloaded.ExpandedFolders!.Count);
        Assert.Contains("D:\\笔记\\章节", reloaded.ExpandedFolders);
        Assert.Equal(["D:\\笔记"], reloaded.WorkspaceRoots);
    }

    [Fact]
    public void UpdatePersistsUpdateToggleAndLastDocumentPath()
    {
        var store = new AppSettingsStore();
        store.Update(s => s with { AutoCheckUpdates = false, LastDocumentPath = @"D:\笔记\demo.md" });

        var reloaded = new AppSettingsStore().Current;

        Assert.False(reloaded.AutoCheckUpdates);
        Assert.Equal(@"D:\笔记\demo.md", reloaded.LastDocumentPath);
    }

    [Fact]
    public void UpdatePersistsShortcutOverrides()
    {
        var store = new AppSettingsStore();
        const string payload = """{"file.save":"Ctrl+Shift+S"}""";
        store.Update(s => s with { ShortcutOverrides = payload });

        var reloaded = new AppSettingsStore().Current;

        Assert.Equal(payload, reloaded.ShortcutOverrides);
    }

    [Fact]
    public void PartialUpdateKeepsOtherFields()
    {
        var store = new AppSettingsStore();
        store.Update(s => s with { ThemeKey = "dark", TypographyKey = "Serif" });
        store.Update(s => s with { TypographyKey = "Simple" });

        var settings = new AppSettingsStore().Current;

        Assert.Equal("dark", settings.ThemeKey);
        Assert.Equal("Simple", settings.TypographyKey);
    }

    [Fact]
    public void CorruptFileFallsBackToDefaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        File.WriteAllText(_storePath, "{ 不是 JSON");

        var settings = new AppSettingsStore().Current;

        Assert.Null(settings.ThemeKey);
        Assert.Equal("group", settings.FileSortKey);
    }

    [Fact]
    public void McpAuthorizationTokenIsEncryptedAtRestOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        var store = new AppSettingsStore();
        store.Update(s => s with { McpAuthorizationToken = "secret-token" });

        var raw = File.ReadAllText(_storePath);

        Assert.Contains("dpapi:", raw);
        Assert.DoesNotContain("secret-token", raw);
        Assert.Equal("secret-token", new AppSettingsStore().Current.McpAuthorizationToken);
    }

    [Fact]
    public void MissingFileReturnsDefaults()
    {
        var settings = new AppSettingsStore().Current;

        Assert.Null(settings.ThemeKey);
        Assert.Null(settings.WorkbenchLayout);
        Assert.Null(settings.WorkspaceRoots);
    }
}
