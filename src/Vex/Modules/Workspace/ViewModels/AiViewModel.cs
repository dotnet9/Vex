using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vex.Core.Ai;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.ViewModels;

public enum AiPermissionMode
{
    Auto,
    Plan,
    ConfirmEach,
    FullAccess
}

public sealed class AiChatEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Role { get; init; } = "assistant";
    public string Text { get; set; } = string.Empty;
    public bool Done { get; set; }
    public bool Stopped { get; set; }
    public bool IsResult { get; set; }
    public bool NeedsConfigure { get; set; }
    public string? Error { get; set; }
    public string? ContextKind { get; set; }
    public long Version { get; set; }
    public IReadOnlyList<string> Ops { get; set; } = [];
}

public sealed record AiSuggestedAction(string Kind, string Label);

public sealed class AiViewModel
{
    private const int RaiseThrottleMilliseconds = 120;
    private readonly IAppSettingsStore _settings;
    private readonly List<AiChatEntry> _messages = [];
    private readonly object _gate = new();
    private CancellationTokenSource? _streamCts;
    private DateTime _lastRaiseUtc = DateTime.MinValue;
    private long _version;
    private IAiChatClient? _client;

    public AiViewModel(WorkbenchViewModel vm, IAppSettingsStore settings)
    {
        Vm = vm;
        _settings = settings;
        _messages.Add(new AiChatEntry
        {
            Text = vm.T(Lang.AiWindow.Greeting),
            Done = true,
            Ops = ["theme-dark", "open-git", "view-read"],
        });
    }

    public WorkbenchViewModel Vm { get; }
    public IAiChatClient Client => _client ??= new OpenAiCompatibleChatClient();
    public void UseClient(IAiChatClient client) => _client = client;

    public IReadOnlyList<AiChatEntry> Messages => _messages.ToList();
    public bool IsStreaming => _streamCts is not null;
    public event Action? Changed;
    public event Action? CatalogChanged;
    public Func<string, bool>? CommandRunner { get; set; }

    public IReadOnlyList<AiProvider> Providers => AiProviderCatalog.Deserialize(_settings.Current.AiProviders);
    public string? ActiveProviderId => _settings.Current.AiActiveProvider;
    public string? ActiveModelId => _settings.Current.AiActiveModel;
    public double Temperature => _settings.Current.AiTemperature ?? 0.7;

    public AiPermissionMode PermissionMode => ParsePermissionMode(_settings.Current.AiPermissionMode);

    public void SetPermissionMode(AiPermissionMode mode)
    {
        var text = mode switch
        {
            AiPermissionMode.Plan => "plan",
            AiPermissionMode.ConfirmEach => "confirm",
            AiPermissionMode.FullAccess => "full",
            _ => "auto"
        };
        _settings.Update(s => s with { AiPermissionMode = text });
        RaiseNow();
    }

    private static AiPermissionMode ParsePermissionMode(string? text)
    {
        return text switch
        {
            "plan" => AiPermissionMode.Plan,
            "confirm" => AiPermissionMode.ConfirmEach,
            "full" => AiPermissionMode.FullAccess,
            _ => AiPermissionMode.Auto
        };
    }

    public AiProvider? ActiveProvider() => AiProviderCatalog.FindProvider(Providers, ActiveProviderId);
    public AiModelOption? ActiveModel()
    {
        var provider = ActiveProvider();
        if (provider is null || string.IsNullOrEmpty(ActiveModelId)) return null;
        return provider.Models.FirstOrDefault(m => m.Id == ActiveModelId && m.Enabled);
    }

    public AiEndpointConfig? ActiveConfig() => AiProviderCatalog.Resolve(Providers, ActiveProviderId, ActiveModelId, Temperature);

    public bool HasActiveModel() => ActiveConfig() is not null;

    public void AddProvider(string name) => Mutate(list => AiProviderCatalog.AddProvider(list, name));

    public IReadOnlyList<AiProviderPreset> Presets => _presets ??= LoadPresets();

    private IReadOnlyList<AiProviderPreset>? _presets;

    private static IReadOnlyList<AiProviderPreset> LoadPresets()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "ai-presets.json");
            return AiPresetsFile.Parse(File.ReadAllText(path));
        }
        catch (IOException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiViewModel] presets: {error.Message}", error);
            return [];
        }
    }

    public void AddProviderFromPreset(string presetId)
    {
        var preset = Presets.FirstOrDefault(p => p.Id == presetId);
        if (preset is null) return;
        Mutate(list => AiProviderCatalog.AddProviderFromPreset(list, preset));
    }

    public void RemoveProvider(string providerId)
    {
        Mutate(list => AiProviderCatalog.RemoveProvider(list, providerId));
        var current = _settings.Current;
        if (current.AiActiveProvider == providerId)
        {
            _settings.Update(s => s with { AiActiveProvider = null, AiActiveModel = null });
        }
        RaiseCatalog();
    }

    public void UpdateProvider(string providerId, string? name, string? baseUrl, string? apiKey)
        => Mutate(list => AiProviderCatalog.UpdateProvider(list, providerId, name, baseUrl, apiKey));

    public void AddModel(string providerId, string modelId, string name)
        => Mutate(list => AiProviderCatalog.AddModel(list, providerId, modelId, name));

    public void RemoveModel(string providerId, string modelId)
    {
        Mutate(list => AiProviderCatalog.RemoveModel(list, providerId, modelId));
        var current = _settings.Current;
        if (current.AiActiveProvider == providerId && current.AiActiveModel == modelId)
        {
            _settings.Update(s => s with { AiActiveModel = null });
        }
        RaiseCatalog();
    }

    public void RenameModel(string providerId, string modelId, string name)
        => Mutate(list => AiProviderCatalog.RenameModel(list, providerId, modelId, name));

    public void SetModelEnabled(string providerId, string modelId, bool enabled)
    {
        Mutate(list => AiProviderCatalog.SetModelEnabled(list, providerId, modelId, enabled));
        if (!enabled) ClearActiveModelIfMatches(providerId, modelId);
    }

    public void Activate(string providerId, string modelId)
    {
        _settings.Update(s => s with { AiActiveProvider = providerId, AiActiveModel = modelId });
        RaiseCatalog();
    }

    public void SetTemperature(double value)
    {
        _settings.Update(s => s with { AiTemperature = Math.Round(value, 2) });
        RaiseCatalog();
    }

    private void Mutate(Func<IReadOnlyList<AiProvider>, IReadOnlyList<AiProvider>> change)
    {
        _settings.Update(s => s with { AiProviders = AiProviderCatalog.Serialize(change(AiProviderCatalog.Deserialize(s.AiProviders))) });
        RaiseCatalog();
    }

    private void RaiseCatalog() => CatalogChanged?.Invoke();

    private void ClearActiveModelIfMatches(string providerId, string modelId)
    {
        var current = _settings.Current;
        if (current.AiActiveProvider == providerId && current.AiActiveModel == modelId)
        {
            _settings.Update(s => s with { AiActiveModel = null });
        }
    }

    public async Task<AiEndpointProbeResult> ProbeProviderAsync(string providerId)
    {
        var provider = AiProviderCatalog.FindProvider(Providers, providerId);
        if (provider is null) return new AiEndpointProbeResult(false, Vm.T(Lang.AiWindow.MissingProvider));
        if (string.IsNullOrWhiteSpace(provider.BaseUrl) || string.IsNullOrWhiteSpace(provider.ApiKey) || provider.Models.Count == 0)
        {
            return new AiEndpointProbeResult(false, Vm.T(Lang.AiWindow.NeedFields));
        }
        var result = await Client.ProbeAsync(new AiEndpointConfig(provider.BaseUrl, provider.ApiKey, provider.Models[0].Id, Temperature)).ConfigureAwait(false);
        if (!result.Ok) return new AiEndpointProbeResult(false, FriendlyError(result.Kind, result.Detail));
        return result;
    }

    public async Task SendAsync(string userText)
    {
        if (IsStreaming) return;
        userText = userText.Trim();
        if (userText.Length == 0) return;
        var config = ActiveConfig();
        if (config is null)
        {
            _messages.Add(new AiChatEntry { Role = "user", Text = userText });
            _messages.Add(new AiChatEntry { Text = Vm.T(Lang.AiWindow.NeedConfigure), Done = true, NeedsConfigure = true, Version = NextVersion() });
            RaiseNow();
            return;
        }
        var selection = Vm.EditorSelection().Text ?? string.Empty;
        var hasSelection = selection.Trim().Length > 0;
        var context = hasSelection ? selection : Vm.Markdown;
        _messages.Add(new AiChatEntry { Role = "user", Text = userText, ContextKind = hasSelection ? "selection" : "document" });
        await StreamAssistantAsync(config, BuildPrompt(userText, context), MatchActions(userText).Select(action => action.Kind).ToList()).ConfigureAwait(true);
    }

    public void ClearConversation()
    {
        Stop();
        _messages.Clear();
        RaiseNow();
    }

    public void Stop() => _streamCts?.Cancel();

    private List<AiChatMessage> BuildPrompt(string userText, string context)
    {
        var list = new List<AiChatMessage> { new("system", Vm.T(Lang.AiWindow.SystemPrompt)) };
        if (PermissionMode == AiPermissionMode.Plan)
        {
            list.Add(new AiChatMessage("system", Vm.T(Lang.AiWindow.PlanDirective)));
        }
        if (!string.IsNullOrWhiteSpace(context))
        {
            list.Add(new AiChatMessage("user", Vm.T(Lang.AiWindow.ContextPrefix) + "\n" + context));
        }
        list.Add(new AiChatMessage("user", userText));
        return list;
    }

    private async Task StreamAssistantAsync(AiEndpointConfig config, IReadOnlyList<AiChatMessage> prompt, IReadOnlyList<string> ops)
    {
        var reply = new AiChatEntry { Text = string.Empty, IsResult = true, Ops = ops, Version = NextVersion() };
        _messages.Add(reply);
        RaiseNow();
        _streamCts = new CancellationTokenSource();
        try
        {
            await foreach (var delta in Client.StreamChatAsync(config, prompt, _streamCts.Token).ConfigureAwait(false))
            {
                reply.Text += delta;
                RaiseThrottled();
            }
            reply.Done = true;
            if (reply.Text.Length == 0)
            {
                reply.Error = Vm.T(Lang.AiWindow.EmptyReply);
                CodeWF.Toolkit.Logging.Logger.Warn("[AiChat] provider returned an empty stream");
            }
        }
        catch (AiChatException error)
        {
            reply.Error = FriendlyError(error.Kind, error.Message);
            reply.Done = true;
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiChat] {error.Kind}: {error.Message}", error);
        }
        catch (OperationCanceledException)
        {
            reply.Stopped = true;
            reply.Done = true;
        }
        finally
        {
            _streamCts?.Dispose();
            _streamCts = null;
            RaiseNow();
        }
    }

    private void RaiseThrottled()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastRaiseUtc).TotalMilliseconds < RaiseThrottleMilliseconds) return;
        _lastRaiseUtc = now;
        RaiseNow();
    }

    private void RaiseNow()
    {
        _lastRaiseUtc = DateTime.UtcNow;
        Changed?.Invoke();
    }

    private long NextVersion() => ++_version;

    public static readonly IReadOnlyList<AiSuggestedAction> KnownActions =
    [
        new AiSuggestedAction("view-read", Lang.AiWindow.OpViewRead),
        new AiSuggestedAction("view-edit", Lang.AiWindow.OpViewEdit),
        new AiSuggestedAction("insert-table", Lang.AiWindow.OpInsertTable),
        new AiSuggestedAction("export-html", Lang.AiWindow.OpExportHtml),
        new AiSuggestedAction("open-git", Lang.AiWindow.OpOpenGit),
        new AiSuggestedAction("focus", Lang.AiWindow.OpFocus),
        new AiSuggestedAction("presentation", Lang.AiWindow.OpPresent),
        new AiSuggestedAction("theme-dark", Lang.AiWindow.OpThemeDark),
        new AiSuggestedAction("theme-light", Lang.AiWindow.OpThemeLight)
    ];

    private IReadOnlyList<(string Kind, string Pattern)>? _intentCache;
    private string? _intentCacheCulture;

    public IReadOnlyList<AiSuggestedAction> MatchActions(string text)
    {
        var culture = Vm.I18n.Culture;
        if (_intentCache is null || _intentCacheCulture != culture)
        {
            _intentCacheCulture = culture;
            _intentCache = ParseIntents(Vm.T(Lang.AiWindow.IntentPatterns));
        }
        var kinds = new List<string>();
        foreach (var (kind, pattern) in _intentCache)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(text, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase)) kinds.Add(kind);
        }
        return kinds.Select(kind => KnownActions.First(action => action.Kind == kind)).ToList();
    }

    internal static List<(string Kind, string Pattern)> ParseIntents(string resource)
    {
        var list = new List<(string Kind, string Pattern)>();
        foreach (var entry in resource.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var eq = entry.IndexOf('=');
            if (eq <= 0) continue;
            var kind = entry[..eq].Trim();
            var pattern = entry[(eq + 1)..].Trim();
            if (kind.Length > 0 && pattern.Length > 0) list.Add((kind, pattern));
        }
        return list;
    }

    public bool ExecuteAction(string kind)
    {
        return kind switch
        {
            "view-read" => RunCommand("view.layout-read"),
            "view-edit" => RunCommand("view.layout-instant"),
            "insert-table" => RunCommand("insert.table"),
            "export-html" => RunCommand("file.export-html"),
            "open-git" => RunCommand("view.git"),
            "focus" => RunCommand("view.focus"),
            "presentation" => RunCommand("view.present"),
            "theme-dark" => SetTheme("dark"),
            "theme-light" => SetTheme("light"),
            _ => false
        };
    }

    private bool RunCommand(string key)
    {
        return CommandRunner?.Invoke(key) ?? false;
    }

    private bool SetTheme(string mode)
    {
        Vm.ThemeService.Set(mode);
        return true;
    }

    private string FriendlyError(AiChatFailureKind? kind, string? detail)
    {
        var text = kind switch
        {
            AiChatFailureKind.Network => Lang.AiWindow.ErrorNetwork,
            AiChatFailureKind.Timeout => Lang.AiWindow.ErrorTimeout,
            AiChatFailureKind.Auth => Lang.AiWindow.ErrorAuth,
            AiChatFailureKind.Rejected => Lang.AiWindow.ErrorRejected,
            AiChatFailureKind.Protocol => Lang.AiWindow.ErrorProtocol,
            _ => null
        };
        return text is null ? detail ?? string.Empty : Vm.T(text) + " · " + detail;
    }

    public string DocumentText() => Vm.Markdown;

    public string SelectionText() => Vm.EditorSelection().Text ?? string.Empty;

    public bool ReplaceSelectionWith(string text)
    {
        var selection = Vm.EditorSelection();
        if (selection.Length == 0 || selection.Text.Length == 0) return false;
        ReplaceRange(selection.StartOffset, selection.Length, text);
        return true;
    }

    public void InsertAtDocumentEnd(string text)
    {
        var markdown = Vm.Markdown;
        ReplaceRange(markdown.Length, 0, "\n\n" + text);
    }

    public void ReplaceRange(int start, int length, string text)
    {
        var markdown = Vm.Markdown;
        if (start < 0 || length < 0 || start + length > markdown.Length) return;
        Vm.Store.CommitContent(markdown[..start] + text + markdown[(start + length)..]);
        Vm.SelectEditorRange(start, text.Length);
    }
}
