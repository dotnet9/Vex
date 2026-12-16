using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Vex.Services;

public sealed class I18nService
{
    public const string DefaultCulture = "zh-CN";

    private static readonly string[] SupportedCultures = ["zh-CN", "zh-Hant", "en-US", "ja-JP"];

    private readonly Dictionary<string, Dictionary<string, string>> _resources = new(StringComparer.Ordinal);
    private Dictionary<string, string> _current;

    public I18nService()
    {
        foreach (var culture in SupportedCultures)
        {
            _resources[culture] = LoadCulture(culture);
        }
        _current = _resources[DefaultCulture];
        Culture = DefaultCulture;
    }

    public event Action? LanguageChanged;

    public string Culture { get; private set; }

    public IReadOnlyList<string> Cultures => SupportedCultures;

    public string DisplayName => T("language");

    public string T(string key)
    {
        return _current.TryGetValue(key, out var value) ? value : key;
    }

    public string T(string key, params object[] arguments)
    {
        var format = T(key);
        return arguments is { Length: > 0 } ? string.Format(CultureInfo.CurrentCulture, format, arguments) : format;
    }

    public void SetCulture(string culture)
    {
        if (string.Equals(Culture, culture, StringComparison.Ordinal))
        {
            return;
        }
        if (!_resources.ContainsKey(culture))
        {
            throw new ArgumentOutOfRangeException(nameof(culture), culture, "Unsupported culture.");
        }
        Culture = culture;
        _current = _resources[culture];
        LanguageChanged?.Invoke();
    }

    private static Dictionary<string, string> LoadCulture(string culture)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"Vex.I18n.{culture}.json";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing i18n resource {resourceName}.");
        using var document = JsonDocument.Parse(stream);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        Flatten(document.RootElement, string.Empty, map);
        return map;
    }

    private static void Flatten(JsonElement element, string prefix, Dictionary<string, string> target)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }
        foreach (var property in element.EnumerateObject())
        {
            var key = prefix.Length == 0 ? property.Name : prefix + "." + property.Name;
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                target[key] = property.Value.GetString() ?? string.Empty;
            }
            else if (property.Value.ValueKind == JsonValueKind.Object)
            {
                Flatten(property.Value, key, target);
            }
        }
    }
}
