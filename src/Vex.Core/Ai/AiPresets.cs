using System.Text.Json;

namespace Vex.Core.Ai;

public static class AiPresetsFile
{
    public static IReadOnlyList<AiProviderPreset> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var providers = document.RootElement.GetProperty("providers");
            var list = new List<AiProviderPreset>();
            foreach (var provider in providers.EnumerateArray())
            {
                var id = provider.GetProperty("id").GetString() ?? string.Empty;
                var name = provider.GetProperty("name").GetString() ?? id;
                var baseUrl = provider.GetProperty("baseUrl").GetString() ?? string.Empty;
                var models = new List<string>();
                if (provider.TryGetProperty("models", out var modelsElement) && modelsElement.ValueKind == JsonValueKind.Array)
                {
                    models.AddRange(modelsElement.EnumerateArray().Select(m => m.GetString() ?? string.Empty).Where(m => m.Length > 0));
                }
                if (id.Length > 0 && baseUrl.Length > 0) list.Add(new AiProviderPreset(id, name, baseUrl, models));
            }
            return list;
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[AiPresetsFile] {error.Message}", error);
            return [];
        }
    }
}
