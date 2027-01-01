using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using AwAUI;
using AwAUI.UI;
using AwAUI.Platform;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class SettingsPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public Action? Closed { get; set; }
    public Action? McpToggleRequested { get; set; }
    public Action? OpenAiAssistantRequested { get; set; }
    public Func<IReadOnlyList<Vex.Modules.Mcp.Services.McpAuditEntry>>? AuditProvider { get; set; }
    public Vex.Core.Shell.IFolderLauncher FolderLauncher { get; set; } = Vex.Core.Shell.ShellFolderLauncher.Shared;
    public Vex.Core.Services.IExternalEditorDetector EditorDetector { get; set; } = Vex.Core.Services.ExternalEditorDetectorFactory.Shared;
    private readonly State<int> _section = new(0);
    private readonly State<int> _mcpTab = new(0);
    private readonly State<bool> _editColor = new(false);
    private readonly State<string> _color = new(string.Empty);
    private readonly State<string> _folder = new(string.Empty);
    private readonly State<string> _httpConfig = new(string.Empty);
    private readonly State<string> _stdioConfig = new(string.Empty);
    private readonly State<string> _probeStatus = new(string.Empty);
    private readonly State<string> _gitName = new(string.Empty);
    private readonly State<string> _gitEmail = new(string.Empty);
    private readonly State<bool> _gitAutoOn = new(false);
    private readonly State<string> _gitAutoMinutes = new("10");
    private readonly State<string> _gitAutoTemplate = new("chore: auto commit {date}");
    private readonly State<string> _gitStatus = new(string.Empty);
    private readonly State<string> _exportDirectory = new(string.Empty);
    private Vex.Modules.Mcp.Services.McpAuditEntry[] _auditEntries = [];
    private static readonly int[] McpTabChoices = [0, 1, 2];
    private static readonly string[] McpTabKeys = [Lang.SettingsPane.PrefMcpServer, Lang.SettingsPane.PrefMcpClients, Lang.SettingsPane.McpTabAudit];
    private readonly State<int> _mcpClientTab = new(0);
    private static readonly string[] McpClientTabKeys = [Lang.SettingsPane.McpHttpConfig, Lang.SettingsPane.McpStdioBridge];

    private string McpClientTabClass(int index) => _mcpClientTab.Value == index ? "pref-tab on" : "pref-tab";

    private int[] McpClientTabChoices => [0, 1];

    private void SelectMcpClientTab(int index) => _mcpClientTab.Value = index;
    private string[] _weights = [];
    private readonly Ref<Element> _dialog = new();
    private WritingPreferences Options => Vm.Writing;
    private string T(string key) => Vm.T(key);
    private string T(string key, params object[] arguments) => Vm.T(key, arguments);
    private static readonly int[] Weights = [300, 400, 700];
    private static readonly string[] MotionKeys = [Lang.SettingsPane.MotionFull, Lang.SettingsPane.MotionReduced, Lang.SettingsPane.MotionOff];
    private static readonly string[] RadiusKeys = [Lang.SettingsPane.RadiusSquare, Lang.SettingsPane.RadiusCompact, Lang.SettingsPane.RadiusStandard];
    private static readonly int[] Choices = [0, 1, 2];
    private static readonly int[] BodyFontChoices = [0, 1, 2];
    private static readonly string[] BodyFontKeys = ["system", "serif", "mono"];
    private static readonly string[] BodyFontLabelKeys = [Lang.SettingsPane.PrefSystemFont, Lang.SettingsPane.PrefSerifFont, Lang.SettingsPane.PrefMonoFont];
    private static readonly int[] EncodingChoices = [0, 1, 2];    private static readonly string[] EncodingKeys = ["utf-8", "utf-8-bom", "GB18030"];
    private static readonly string[] EncodingLabelKeys = [Lang.SettingsPane.EncodingUtf8, Lang.SettingsPane.EncodingUtf8Bom, Lang.SettingsPane.EncodingGb18030];
    private static readonly int[] NewlineChoices = [0, 1, 2];
    private static readonly string[] NewlineKeys = ["system", "lf", "crlf"];
    private static readonly string[] NewlineLabelKeys = [Lang.SettingsPane.NewlineSystem, Lang.SettingsPane.NewlineLf, Lang.SettingsPane.NewlineCrlf];
    private static readonly int[] ExportFormatChoices = [0, 1, 2, 3, 4, 5, 6];
    private static readonly string[] ExportFormatKeys = ["html", "md", "pdf", "png", "docx", "pptx", "epub"];
    private static readonly int[] ImagePasteChoices = [0, 1, 2];
    private static readonly string[] ImagePasteModeKeys = ["file", "base64", "skip"];
    private static readonly string[] ImagePasteLabelKeys = [Lang.SettingsPane.ImagePasteFile, Lang.SettingsPane.ImagePasteBase64, Lang.SettingsPane.ImagePasteSkip];

    private readonly State<string> _linkOpenMode = new("app");
    private readonly State<string> _directoryAction = new("explorer");
    private readonly Dictionary<string, State<string>> _shortcutDrafts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _shortcutErrors = new(StringComparer.Ordinal);
    private readonly State<int> _shortcutErrorsVersion = new(0);

    private string ShortcutDraft(string key)
    {
        if (!_shortcutDrafts.TryGetValue(key, out var draft))
        {
            draft = new State<string>(Vm.Shortcuts.GestureOf(key));
            _shortcutDrafts[key] = draft;
        }
        return draft.Peek();
    }

    private void SetShortcutDraft(string key, string value)
    {
        if (!_shortcutDrafts.TryGetValue(key, out var draft))
        {
            draft = new State<string>(Vm.Shortcuts.GestureOf(key));
            _shortcutDrafts[key] = draft;
        }
        draft.Value = value;
        if (_shortcutErrors.Remove(key)) _shortcutErrorsVersion.Value++;
    }

    private string? ShortcutError(string key) =>
        _shortcutErrors.TryGetValue(key, out var error) ? error : null;

    private void ApplyShortcut(string key)
    {
        var gesture = ShortcutDraft(key).Trim();
        if (gesture.Length > 0)
        {
            try
            {
                KeyGesture.Parse(gesture);
            }
            catch
            {
                _shortcutErrors[key] = T(Lang.SettingsPane.ShortcutInvalidFormat);
                _shortcutErrorsVersion.Value++;
                return;
            }
        }
        if (Vm.Shortcuts.ConflictingCommand(key, gesture) is { } conflict)
        {
            _shortcutErrors[key] = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                T(Lang.SettingsPane.ShortcutConflictFormat), Vm.CommandTitle(conflict) ?? conflict);
            _shortcutErrorsVersion.Value++;
            return;
        }
        Vm.RebindShortcut(key, gesture);
        _shortcutErrors.Remove(key);
        _shortcutDrafts[key] = new State<string>(Vm.Shortcuts.GestureOf(key));
        _shortcutErrorsVersion.Value++;
    }

    private void ResetShortcut(string key)
    {
        Vm.Shortcuts.Reset(key);
        _shortcutErrors.Remove(key);
        _shortcutDrafts[key] = new State<string>(Vm.Shortcuts.GestureOf(key));
        _shortcutErrorsVersion.Value++;
    }

    private void ResetAllShortcuts()
    {
        Vm.ResetShortcuts();
        _shortcutErrors.Clear();
        _shortcutDrafts.Clear();
        _shortcutErrorsVersion.Value++;
    }
    private static readonly (string Key, string Label)[] DirectoryActions =
    [
        ("tree", Lang.SettingsPane.LinkAddToTree),
        ("explorer", Lang.SettingsPane.LinkOpenExplorer),
        ("editor", Lang.SettingsPane.LinkOpenEditor)
    ];
    private readonly State<string[]> _editorNames = new([]);
    private readonly List<string> _editorPaths = [];
    private string _externalEditorPath = string.Empty;
    private static readonly (string Key, string Label)[] LinkOpenModes =
    [
        ("app", Lang.SettingsPane.LinkOpenInApp),
        ("explorer", Lang.SettingsPane.LinkOpenExplorer),
        ("editor", Lang.SettingsPane.LinkOpenEditor),
    ];

    protected override void OnMount()
    {
        if (Vm.McpSettingsRequested) Select(6);
        Vm.McpSettingsRequested = false;
        Vm.SelectMcpSettings = () => Select(6);
        if (Vm.AiSettingsRequested) Select(7);
        Vm.AiSettingsRequested = false;
        Vm.Ai.CatalogChanged += OnAiCatalogChanged;
        RefreshMcpPort();
        _token.Value = Vex.Modules.Mcp.Services.McpTokenService.Current;
        _tokenError.Value = string.Empty;
        LoadBodyFont();
        LoadLinkSettings();
        UpdateLabels();
        _color.Value = Options.Color;
        _folder.Value = Options.AssetFolder;
        _gitName.Value = Vm.Git.IdentityName;
        _gitEmail.Value = Vm.Git.IdentityEmail;
        _gitAutoOn.Value = Vm.Git.AutoCommitEnabled;
        _gitAutoMinutes.Value = Vm.Git.AutoCommitIntervalMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _gitAutoTemplate.Value = Vm.Git.AutoCommitMessage;
        _exportDirectory.Value = Vm.DefaultExportDirectory;
        if (Vm.McpAccessScope == "CustomFolder") _mcpFolderInput.Value = Vm.McpDirectory ?? string.Empty;
        Vm.PropertyChanged += OnPropertyChanged;
        Root?.RequestAfterLayout(FocusDialog);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.SelectMcpSettings = null;
        Vm.Ai.CatalogChanged -= OnAiCatalogChanged;
        Vm.PropertyChanged -= OnPropertyChanged;
    }

    private void OnAiCatalogChanged()
    {
        RunOnUi(Invalidate);
    }
    private string[] _fileActions = [];
    private string[] _folderActions = [];

    private void UpdateLabels()
    {
        _weights = [T(Lang.SettingsPane.PrefWeightLight), T(Lang.SettingsPane.PrefWeightRegular), T(Lang.SettingsPane.PrefWeightBold)];
        _fileActions = LinkOpenModes.Select(option => T(option.Label)).ToArray();
        _folderActions = DirectoryActions.Select(option => T(option.Label)).ToArray();
    }
    private void FocusDialog() => _dialog.Current?.Focus();

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.RecoveryDrafts) or nameof(WorkbenchViewModel.RestoreWorkspace) or nameof(WorkbenchViewModel.AutoCheckUpdates)) Invalidate();
        if (e.PropertyName == nameof(WorkbenchViewModel.LanguageVersion))
        {
            UpdateLabels();
            Invalidate();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.PreferencesVersion) or nameof(WorkbenchViewModel.GitSettingsVersion) or nameof(WorkbenchViewModel.FileName))
        {
            _gitName.Value = Vm.Git.IdentityName;
            _gitEmail.Value = Vm.Git.IdentityEmail;
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.Writing) or nameof(WorkbenchViewModel.EditorFontSize)
            or nameof(WorkbenchViewModel.AutoSaveDelayMilliseconds) or nameof(WorkbenchViewModel.TypographyKey)
            or nameof(WorkbenchViewModel.McpStatusText) or nameof(WorkbenchViewModel.McpRunning)
            or nameof(WorkbenchViewModel.McpRequireConfirmation)
            or nameof(WorkbenchViewModel.McpAccessScope) or nameof(WorkbenchViewModel.PreferencesVersion)) Invalidate();
    }

    private void SetEncoding(string value) => Vm.SetDocumentDefaults(value, Vm.DefaultNewline);

    private void SetNewline(string value) => Vm.SetDocumentDefaults(Vm.DefaultEncoding, value);

    private void SetExportFormat(string value) => Vm.SetExportDefaults(value, Vm.DefaultExportDirectory, Vm.ExportOpenAfter);

    private void SetExportDirectory(string value) => _exportDirectory.Value = value;

    private void SaveExportDirectory() => Vm.SetExportDefaults(Vm.DefaultExportFormat, _exportDirectory.Value.Trim(), Vm.ExportOpenAfter);

    private void ToggleExportOpen() => Vm.SetExportDefaults(Vm.DefaultExportFormat, Vm.DefaultExportDirectory, !Vm.ExportOpenAfter);

    private void ToggleHtmlStyle() => Vm.SetHtmlTypographyExport(!Vm.HtmlTypographyExport);

    private void SetImagePaste(string value) => Vm.SetImagePasteMode(value);

    private void SetGitName(string value)
    {
        _gitName.Value = value;
        _gitStatus.Value = Vm.Git.SaveIdentity(_gitName.Value, _gitEmail.Value) ?? string.Empty;
    }

    private void SetGitEmail(string value)
    {
        _gitEmail.Value = value;
        _gitStatus.Value = Vm.Git.SaveIdentity(_gitName.Value, _gitEmail.Value) ?? string.Empty;
    }

    private void ToggleGitAutoCommit()
    {
        _gitAutoOn.Value = !_gitAutoOn.Value;
        ApplyGitAutoCommit();
    }

    private int GitAutoMinutesValue() => int.TryParse(_gitAutoMinutes.Value, out var parsed) ? parsed : 30;

    private void SetGitAutoMinutes(double value)
    {
        _gitAutoMinutes.Value = ((int)Math.Round(value)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        ApplyGitAutoCommit();
    }

    private void SetGitAutoTemplate(string value)
    {
        _gitAutoTemplate.Value = value;
        ApplyGitAutoCommit();
    }

    private void ApplyGitAutoCommit()
    {
        var minutes = int.TryParse(_gitAutoMinutes.Value, out var parsed) ? parsed : 10;
        Vm.SetGitAutoCommit(_gitAutoOn.Value, minutes, _gitAutoTemplate.Value);
        _gitStatus.Value = string.Empty;
    }

    private string Active(int index) => _section.Value == index ? "pref-tab on" : "pref-tab";
    private static string Choice(bool active) => active ? "pref-choice on" : "pref-choice";
    private string Switch(bool active) => T(active ? Lang.GitPane.SettingsOn : Lang.GitPane.SettingsOff);
    private void Select(int index) => _section.Value = index;
    private void Close() => Closed?.Invoke();
    private void Apply(WritingPreferences options) => Vm.ConfigureWriting(options);
    private void ChangeText(string value) => Apply(Options with { Watermark = value });
    private void ChangeSize(double value) => Apply(Options with { Size = (int)Math.Round(value) });
    private void ChangeOpacity(double value) => Apply(Options with { Opacity = (int)Math.Round(value) });
    private void ChangeWeight(int index)
    {
        if (index >= 0 && index < Weights.Length) Apply(Options with { Weight = Weights[index] });
    }
    private void ChangeColor(string value)
    {
        _color.Value = value;
        if (WritingPreferences.ValidColor(value)) Apply(Options with { Color = value });
    }

    private void SetFolder(string value)
    {
        _folder.Value = value;
        SaveFolder();
    }

    private void SaveFolder()
    {
        if (WritingPreferences.ValidFolder(_folder.Peek())) Apply(Options with { AssetFolder = _folder.Peek() });
    }

    private async void BrowseImageFolder()
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var folder = await storage.OpenFolderAsync(new AwAUI.Platform.FilePickerOptions { Title = T(Lang.SettingsPane.PrefImageFolder) });
            if (folder is null) return;
            _folder.Value = folder.Path;
            SaveFolder();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Settings.Folder] {error.Message}", error);
        }
    }

    private void SetIndentSize(double value) => Apply(Options with { IndentSize = (int)Math.Round(value) });

    private void ChangeFontSize(double value) => Vm.SetEditorPreferences(Math.Round(value), Vm.EditorFontFamily);
    private void ChangeFileListFontSize(double size) => Vm.SetFileListFontSize(Math.Round(size));
    private void LoadLinkSettings()
    {
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        _linkOpenMode.Value = string.IsNullOrWhiteSpace(settings.LinkOpenMode) ? "app" : settings.LinkOpenMode;
        _directoryAction.Value = settings.LinkDirectoryAction ?? "explorer";
        _externalEditorPath = settings.ExternalEditorPath ?? string.Empty;
        var scanned = EditorDetector.Detect();
        var names = scanned.Select(pair => pair.Name).ToList();
        var paths = scanned.Select(pair => pair.Path).ToList();
        if (!string.IsNullOrWhiteSpace(_externalEditorPath) && !paths.Contains(_externalEditorPath, StringComparer.OrdinalIgnoreCase))
        {
            names.Insert(0, T(Lang.SettingsPane.SettingsCustom));
            paths.Insert(0, _externalEditorPath);
        }
        _editorPaths.Clear();
        _editorPaths.AddRange(paths);
        _editorNames.Value = names.ToArray();
        Invalidate();
    }

    private int SelectedEditorIndex()
    {
        if (string.IsNullOrWhiteSpace(_externalEditorPath)) return -1;
        for (var i = 0; i < _editorPaths.Count; i++)
        {
            if (string.Equals(_editorPaths[i], _externalEditorPath, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private void SelectLinkAction(int index)
    {
        if (index < 0 || index >= LinkOpenModes.Length) return;
        var key = LinkOpenModes[index].Key;
        _linkOpenMode.Value = key;
        Vm.SetLinkOpenMode(key);
        Invalidate();
    }

    private void SelectDirectoryAction(int index)
    {
        if (index < 0 || index >= DirectoryActions.Length) return;
        var key = DirectoryActions[index].Key;
        _directoryAction.Value = key;
        Vm.SetLinkDirectoryAction(key);
    }

    private void SetExternalEditor(int index)
    {
        if (index < 0 || index >= _editorPaths.Count) return;
        _externalEditorPath = _editorPaths[index];
        Vm.SetExternalEditorPath(_externalEditorPath);
        Invalidate();
    }

    private void BrowseExternalEditor()
    {
        if (Root?.Host?.Platform.Files is not { } storage)
        {
            return;
        }
        _ = BrowseExternalEditorAsync();
    }

    private async System.Threading.Tasks.Task BrowseExternalEditorAsync()
    {
        try
        {
            if (Root?.Host?.Platform.Files is not { } storage) return;
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = T(Lang.SettingsPane.PrefExternalEditor),
                FileTypes = { new FilePickerFileType(T(Lang.SettingsPane.PrefExternalEditor)) { Patterns = { OperatingSystem.IsWindows() ? "*.exe" : "*" } } },
            });
            if (file is null) return;
            _externalEditorPath = file.Path;
            Vm.SetExternalEditorPath(_externalEditorPath);
            LoadLinkSettings();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Settings] {error}", error);
        }
    }

    private void ToggleAutoSave() => Vm.SetAutoSave(!Vm.AutoSaveEnabled, Vm.AutoSaveDelayMilliseconds);
    private void SetDelay(double value) => Vm.SetAutoSave(Vm.AutoSaveEnabled, (int)Math.Round(value) * 1000);

    private void OpenDataFolder()
    {
        var folder = Vex.Core.Shell.DataDirectoryService.Resolve();
        if (!FolderLauncher.Open(folder))
        {
            Vm.SetStatus(T(Lang.GitViewModel.ErrorMessageCannotOpenFolder));
        }
    }
    private async void ChooseMcpDirectory()
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var folder = await storage.OpenFolderAsync(new AwAUI.Platform.FilePickerOptions { Title = T(Lang.SettingsPane.McpAllowedFolder) });
            if (folder is not null) Vm.SetMcpAccess("CustomFolder", folder.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MCP.Scope] {error.Message}", error);
            Vm.SetStatus(T(Lang.GitViewModel.ErrorMessageCannotOpenFolder));
        }
    }

    private void ToggleMcpConfirmation() => Vm.SetMcpRequireConfirmation(!Vm.McpRequireConfirmation);

    private readonly State<string> _mcpFolderInput = new(string.Empty);
    private readonly State<string> _mcpFolderError = new(string.Empty);
    private readonly State<bool> _mcpCodeWrap = new(false);
    private static readonly System.Text.RegularExpressions.Regex JsonTokenPattern = new("(\"(?:\\\\.|[^\\\\\"])*\")(\\s*:)?", System.Text.RegularExpressions.RegexOptions.Compiled);

    private readonly record struct JsonSegment(string Text, string Kind);

    private static IEnumerable<JsonSegment> JsonSegments(string body)
    {
        var cursor = 0;
        foreach (System.Text.RegularExpressions.Match match in JsonTokenPattern.Matches(body))
        {
            if (match.Index > cursor) yield return new JsonSegment(body[cursor..match.Index], string.Empty);
            yield return match.Groups[2].Success
                ? new JsonSegment(match.Groups[1].Value, "key")
                : new JsonSegment(match.Groups[1].Value, "string");
            if (match.Groups[2].Value.Length > 0) yield return new JsonSegment(match.Groups[2].Value, string.Empty);
            cursor = match.Index + match.Length;
        }
        if (cursor < body.Length) yield return new JsonSegment(body[cursor..], string.Empty);
    }

    private string McpCodeClass() => _mcpCodeWrap.Value ? "vex-code json code-wrap" : "vex-code json";

    private void ToggleMcpCodeWrap() => _mcpCodeWrap.Value = !_mcpCodeWrap.Peek();

    private void SetMcpCustomFolder(string value)
    {
        _mcpFolderInput.Value = value;
        var path = value.Trim();
        if (System.IO.Path.IsPathFullyQualified(path) && System.IO.Directory.Exists(path))
        {
            Vm.SetMcpAccess("CustomFolder", path);
            _mcpFolderError.Value = string.Empty;
        }
        else
        {
            _mcpFolderError.Value = T(Lang.SettingsPane.McpErrorFolderAbsolute);
        }
        Invalidate();
    }

    private async void DownloadMcpConfig(State<string> config, string name)
    {
        if (Root?.Host?.Platform.Files is not { } storage) return;
        try
        {
            var file = await storage.SaveFileAsync(new FilePickerOptions
            {
                Title = T(Lang.SettingsPane.CodeDownload),
                SuggestedFileName = name,
                DefaultExtension = "json",
                FileTypes = { new FilePickerFileType(T(Lang.SettingsPane.CodeDownload)) { Patterns = { "*.json" } } }
            });
            if (file is null) return;
            await System.IO.File.WriteAllTextAsync(file.Path, config.Peek());
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Mcp.Config] {error.Message}", error);
        }
    }

    private string McpTabClass(int index) => _mcpTab.Value == index ? "pref-choice on" : "pref-choice";
    private void SelectMcpTab(int index)
    {
        _mcpTab.Value = index;
        if (index == 0)
        {
            RefreshMcpPort();
        }
        if (index == 1)
        {
            RefreshClientConfigs();
        }
        if (index == 2)
        {
            RefreshAudit();
        }
    }

    private void RefreshClientConfigs()
    {
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        _httpConfig.Value = Vex.Modules.Mcp.Services.McpClientConfigBuilder.BuildHttpConfig(Vm.McpEndpoint, settings.McpAuthorizationToken ?? string.Empty);
        _stdioConfig.Value = Vex.Modules.Mcp.Services.McpClientConfigBuilder.BuildStdioConfig(
            Vex.Modules.Mcp.Services.McpClientConfigBuilder.DefaultExecutable(), settings.McpAuthorizationToken ?? string.Empty, Vm.McpConfiguredPort);
    }

    private readonly State<string> _mcpPort = new(string.Empty);
    private readonly State<string> _token = new(string.Empty);
    private readonly State<bool> _tokenRevealed = new(false);
    private readonly State<string> _tokenError = new(string.Empty);
    private readonly State<string> _bodyFont = new("system");

    private void RefreshMcpPort()
    {
        _mcpPort.Value = Vm.McpConfiguredPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void ApplyMcpPort(string value)
    {
        if (int.TryParse(value.Trim(), out var port))
        {
            Vm.SetMcpPort(port);
        }
    }

    private void ToggleTokenReveal() => _tokenRevealed.Value = !_tokenRevealed.Peek();

    private void LoadBodyFont()
    {
        _bodyFont.Value = Vex.Core.Services.AppSettingsStore.Shared.Current.BodyFont ?? "system";
        LoadSystemFonts();
    }

    private readonly State<string[]> _systemFonts = new([]);
    private bool _systemFontsRequested;

    private void LoadSystemFonts()
    {
        if (_systemFontsRequested) return;
        _systemFontsRequested = true;
        Task.Run(() =>
        {
            var families = Vex.Modules.Appearance.Services.SystemFontCatalogFactory.Shared
                .GetFamilies()
                .Select(family => family.Name)
                .ToArray();
            RunOnUi(() => _systemFonts.Value = families);
        });
    }

    private void SelectSystemFont(int index)
    {
        var fonts = _systemFonts.Value;
        if (index < 0 || index >= fonts.Length) return;
        SetBodyFont(fonts[index]);
    }

    private int BodyFontComboIndex()
    {
        var fonts = _systemFonts.Value;
        var font = _bodyFont.Peek();
        for (var i = 0; i < fonts.Length; i++)
        {
            if (string.Equals(fonts[i], font, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private string BodyFontPreviewStyle()
    {
        var font = _bodyFont.Peek();
        var stack = font switch
        {
            "serif" => "var(--serif)",
            "mono" => "var(--mono)",
            "system" => "var(--font)",
            _ => "\"" + font.Replace("\"", "'") + "\",var(--font)"
        };
        return "font-family:" + stack + ";";
    }

    private void SetBodyFont(string value)
    {
        if (_bodyFont.Peek() == value) return;
        _bodyFont.Value = value;
        Vex.Core.Services.AppSettingsStore.Shared.Update(settings => settings with { BodyFont = value });
        Vm.SetEditorPreferences(Vm.EditorFontSize, Vex.Modules.Appearance.Services.TypographyService.EditorFontStack(value));
    }

    private void SetMcpToken(string value)
    {
        _token.Value = value;
        _tokenError.Value = Vex.Modules.Mcp.Services.McpTokenService.TrySave(value)
            ? string.Empty
            : Vm.T(Lang.SettingsPane.McpErrorTokenShort);
    }

    private void RegenerateToken()
    {
        _token.Value = Vex.Modules.Mcp.Services.McpTokenService.Regenerate();
        _tokenError.Value = string.Empty;
        Vm.SetStatus(T(Lang.WorkbenchView.SettingsMcpTokenGenerated));
    }

    private async void RunProbe()
    {
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        var result = await Vex.Modules.Mcp.Services.McpConnectionProbe.ProbeAsync(Vm.McpEndpoint, settings.McpAuthorizationToken ?? string.Empty);
        SetProbeStatus(result.StatusKey, result.Detail);
    }

    private async void ReadDocumentViaMcp()
    {
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        var result = await Vex.Modules.Mcp.Services.McpConnectionProbe.CallToolAsync(Vm.McpEndpoint, settings.McpAuthorizationToken ?? string.Empty, "vex_get_current_document");
        SetProbeStatus(result.StatusKey, result.Detail);
    }

    private async void WriteDocumentViaStdio()
    {
        var settings = Vex.Core.Services.AppSettingsStore.Shared.Current;
        var result = await Vex.Modules.Mcp.Services.McpConnectionProbe.CallStdioToolAsync(
            Vex.Modules.Mcp.Services.McpClientConfigBuilder.DefaultExecutable(),
            settings.McpAuthorizationToken ?? string.Empty, "vex_undo");
        SetProbeStatus(result.StatusKey, result.Detail);
    }

    private void SetProbeStatus(string statusKey, string detail)
    {
        var text = T(statusKey) + (detail.Length > 0 ? " · " + detail : string.Empty);
        RunOnUi(() => _probeStatus.Value = text);
    }

    private void RunOnUi(Action action)
    {
        var dispatcher = Root?.Host?.Dispatcher;
        if (dispatcher is null)
        {
            action();
            return;
        }
        dispatcher.Post(action);
    }

    private void CopyHttpConfig()
    {
        RefreshClientConfigs();
        CopyToClipboard(_httpConfig.Peek());
    }

    private void CopyStdioConfig()
    {
        RefreshClientConfigs();
        CopyToClipboard(_stdioConfig.Peek());
    }

    private void CopyToClipboard(string text)
    {
        var clipboard = Root?.Input?.Clipboard;
        if (clipboard is null)
        {
            return;
        }
        _ = clipboard.SetTextAsync(text);
        Vm.SetStatus(Vm.T(Lang.SettingsPane.StatusBlockCopied));
    }

    private void RefreshAudit()
    {
        _auditEntries = AuditProvider is { } provider
            ? [.. provider().Reverse()]
            : [];
        Invalidate();
    }

    private void Run(string command)
    {
        Close();
        Vm.RunCommand(command);
    }

    private readonly Dictionary<string, string> _aiProbeStatus = [];
    private readonly State<bool> _aiKeyRevealed = new(false);
    private readonly State<string> _aiProbeText = new(string.Empty);
    private readonly State<string> _aiNewModel = new(string.Empty);
    private readonly State<string> _aiSelectedProvider = new(string.Empty);

    private void SelectAiProvider(string id)
    {
        _aiSelectedProvider.Value = id;
        Invalidate();
    }

    private string SelectedAiProviderId()
    {
        var selected = _aiSelectedProvider.Peek();
        if (selected.Length > 0 && Vm.Ai.Providers.Any(p => p.Id == selected)) return selected;
        return Vm.Ai.Providers.FirstOrDefault()?.Id ?? string.Empty;
    }

    private Vex.Core.Ai.AiProvider? SelectedAiProvider()
    {
        return Vex.Core.Ai.AiProviderCatalog.FindProvider(Vm.Ai.Providers, SelectedAiProviderId());
    }

    private string AiDotClass(string providerId)
    {
        return _aiProbeStatus.TryGetValue(providerId, out var status) ? status : "warn";
    }

    private void AddAiProvider()
    {
        Vm.Ai.AddProvider(T(Lang.SettingsPane.AiProviderDefaultName) + " " + (Vm.Ai.Providers.Count + 1));
        _aiSelectedProvider.Value = Vm.Ai.Providers[^1].Id;
        Invalidate();
    }

    private void AddAiProviderFromPreset(string presetId)
    {
        Vm.Ai.AddProviderFromPreset(presetId);
        _aiSelectedProvider.Value = Vm.Ai.Providers[^1].Id;
        Invalidate();
    }

    private void RemoveAiProvider(string providerId)
    {
        Vm.Ai.RemoveProvider(providerId);
        if (_aiSelectedProvider.Peek() == providerId) _aiSelectedProvider.Value = string.Empty;
        Invalidate();
    }

    private void SetAiProviderName(string value) => UpdateSelectedAiProvider(value, null, null);

    private void SetAiProviderUrl(string value) => UpdateSelectedAiProvider(null, value, null);

    private void SetAiProviderKey(string value) => UpdateSelectedAiProvider(null, null, value);

    private void UpdateSelectedAiProvider(string? name, string? baseUrl, string? apiKey)
    {
        var current = SelectedAiProvider();
        if (current is null) return;
        Vm.Ai.UpdateProvider(current.Id, name, baseUrl, apiKey);
    }

    private void ToggleAiKeyReveal() => _aiKeyRevealed.Value = !_aiKeyRevealed.Peek();

    private void SetAiTemperature(double value) => Vm.Ai.SetTemperature(Math.Round(value, 2));

    private void SetAiNewModel(string value) => _aiNewModel.Value = value;

    private void AddAiModel()
    {
        var current = SelectedAiProvider();
        var name = _aiNewModel.Value.Trim();
        if (current is null || name.Length == 0) return;
        Vm.Ai.AddModel(current.Id, "model-" + DateTime.Now.ToString("yyyyMMddHHmmssfff", System.Globalization.CultureInfo.InvariantCulture), name);
        _aiNewModel.Value = string.Empty;
        Invalidate();
    }

    private void RemoveAiModel(string modelId)
    {
        var current = SelectedAiProvider();
        if (current is null) return;
        Vm.Ai.RemoveModel(current.Id, modelId);
        Invalidate();
    }

    private void SetAiModelEnabled(string modelId, bool enabled)
    {
        var current = SelectedAiProvider();
        if (current is null) return;
        Vm.Ai.SetModelEnabled(current.Id, modelId, enabled);
        Invalidate();
    }

    private async void RunAiProbe()
    {
        var provider = SelectedAiProvider();
        if (provider is null) return;
        _aiProbeText.Value = T(Lang.SettingsPane.AiTestingConnection);
        Invalidate();
        var result = await Vm.Ai.ProbeProviderAsync(provider.Id);
        _aiProbeStatus[provider.Id] = result.Ok ? "ok" : "fail";
        _aiProbeText.Value = (result.Ok ? T(Lang.SettingsPane.AiProbeOk) : T(Lang.SettingsPane.AiProbeFailed)) + " · " + result.Detail;
        if (result.Ok && Vm.Ai.ActiveModel() is null)
        {
            var firstEnabled = provider.Models.FirstOrDefault(m => m.Enabled);
            if (firstEnabled is not null) Vm.Ai.Activate(provider.Id, firstEnabled.Id);
        }
        RunOnUi(Invalidate);
    }

    private void OpenAiPanelFromSettings()
    {
        Close();
        OpenAiAssistantRequested?.Invoke();
    }
}
