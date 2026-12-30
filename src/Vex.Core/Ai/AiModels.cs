using System.Text.Json;

namespace Vex.Core.Ai;

public enum AiChatFailureKind
{
    Network,
    Timeout,
    Auth,
    Rejected,
    Protocol
}

public sealed class AiChatException : Exception
{
    public AiChatFailureKind Kind { get; }

    public AiChatException(AiChatFailureKind kind, string message) : base(message)
    {
        Kind = kind;
    }
}

public sealed record AiEndpointConfig(string BaseUrl, string ApiKey, string Model, double? Temperature = null);

public sealed record AiChatMessage(string Role, string Content);

public sealed record AiEndpointProbeResult(bool Ok, string? Detail, AiChatFailureKind? Kind = null);

public sealed record AiModelOption(string Id, string Name, bool Enabled);

public sealed record AiProvider(string Id, string Name, string BaseUrl, string ApiKey, IReadOnlyList<AiModelOption> Models);

public sealed record AiProviderPreset(string Id, string Name, string BaseUrl, IReadOnlyList<string> Models);

public static class AiProviderCatalog
{
    public static string Serialize(IReadOnlyList<AiProvider> providers)
    {
        return JsonSerializer.Serialize(providers.ToList(), AiJsonContext.Default.ListAiProvider);
    }

    public static IReadOnlyList<AiProvider> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize(json, AiJsonContext.Default.ListAiProvider) ?? [];
        }
        catch (JsonException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiProviderCatalog] {error.Message}", error);
            return [];
        }
    }

    public static AiEndpointConfig? Resolve(IReadOnlyList<AiProvider> providers, string? providerId, string? modelId, double? temperature = null)
    {
        if (string.IsNullOrEmpty(providerId) || string.IsNullOrEmpty(modelId)) return null;
        var provider = providers.FirstOrDefault(p => p.Id == providerId);
        if (provider is null || string.IsNullOrWhiteSpace(provider.BaseUrl) || string.IsNullOrWhiteSpace(provider.ApiKey)) return null;
        var model = provider.Models.FirstOrDefault(m => m.Id == modelId);
        if (model is null || !model.Enabled) return null;
        return new AiEndpointConfig(provider.BaseUrl, provider.ApiKey, model.Id, temperature);
    }

    public static AiProvider? FindProvider(IReadOnlyList<AiProvider> providers, string? providerId)
    {
        return string.IsNullOrEmpty(providerId) ? null : providers.FirstOrDefault(p => p.Id == providerId);
    }

    public static IReadOnlyList<AiProvider> AddProviderFromPreset(IReadOnlyList<AiProvider> providers, AiProviderPreset preset)
    {
        var next = providers.ToList();
        next.Add(new AiProvider("prov-" + Guid.NewGuid().ToString("N"), preset.Name, preset.BaseUrl, string.Empty,
            preset.Models.Select(m => new AiModelOption(m, m, true)).ToList()));
        return next;
    }

    public static IReadOnlyList<AiProvider> AddBlankProvider(IReadOnlyList<AiProvider> providers, string name)
    {
        var next = providers.ToList();
        next.Add(new AiProvider("prov-" + Guid.NewGuid().ToString("N"), name, string.Empty, string.Empty, []));
        return next;
    }

    public static IReadOnlyList<AiProvider> AddProvider(IReadOnlyList<AiProvider> providers, string name)
    {
        var next = providers.ToList();
        next.Add(new AiProvider("prov-" + Guid.NewGuid().ToString("N"), name, string.Empty, string.Empty, []));
        return next;
    }

    public static IReadOnlyList<AiProvider> RemoveProvider(IReadOnlyList<AiProvider> providers, string providerId)
    {
        return providers.Where(p => p.Id != providerId).ToList();
    }

    public static IReadOnlyList<AiProvider> UpdateProvider(IReadOnlyList<AiProvider> providers, string providerId, string? name, string? baseUrl, string? apiKey)
    {
        return providers
            .Select(p => p.Id == providerId ? p with { Name = name ?? p.Name, BaseUrl = baseUrl ?? p.BaseUrl, ApiKey = apiKey ?? p.ApiKey } : p)
            .ToList();
    }

    public static IReadOnlyList<AiProvider> AddModel(IReadOnlyList<AiProvider> providers, string providerId, string modelId, string name)
    {
        return providers
            .Select(p => p.Id == providerId ? p with { Models = p.Models.Append(new AiModelOption(modelId, name, true)).ToList() } : p)
            .ToList();
    }

    public static IReadOnlyList<AiProvider> RemoveModel(IReadOnlyList<AiProvider> providers, string providerId, string modelId)
    {
        return providers
            .Select(p => p.Id == providerId ? p with { Models = p.Models.Where(m => m.Id != modelId).ToList() } : p)
            .ToList();
    }

    public static IReadOnlyList<AiProvider> RenameModel(IReadOnlyList<AiProvider> providers, string providerId, string modelId, string name)
    {
        return providers
            .Select(p => p.Id == providerId ? p with { Models = p.Models.Select(m => m.Id == modelId ? m with { Name = name } : m).ToList() } : p)
            .ToList();
    }

    public static IReadOnlyList<AiProvider> SetModelEnabled(IReadOnlyList<AiProvider> providers, string providerId, string modelId, bool enabled)
    {
        return providers
            .Select(p => p.Id == providerId ? p with { Models = p.Models.Select(m => m.Id == modelId ? m with { Enabled = enabled } : m).ToList() } : p)
            .ToList();
    }
}
