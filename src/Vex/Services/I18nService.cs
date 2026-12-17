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
    private static readonly string[] LanguageKeys = [VexL.LanguageZhCn, VexL.LanguageZhHant, VexL.LanguageEnUs, VexL.LanguageJaJp];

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
        LanguageNames = Array.ConvertAll(LanguageKeys, key => _resources[DefaultCulture][key]);
    }

    public event Action? LanguageChanged;

    public string Culture { get; private set; }

    public IReadOnlyList<string> Cultures => SupportedCultures;
    public IReadOnlyList<string> LanguageNames { get; }
    public int SelectedIndex => Array.IndexOf(SupportedCultures, Culture);
    public CultureInfo FormatCulture => CultureInfo.GetCultureInfo(Culture);

    public void Select(int index)
    {
        if ((uint)index < SupportedCultures.Length) SetCulture(SupportedCultures[index]);
    }

    public static string ResolvePreference(string? culture) => culture?.Trim().Replace('_', '-').ToLowerInvariant() switch
    {
        "zh-hant" or "zh-tw" or "zh-hk" or "zh-mo" or "zh-hant-tw" => "zh-Hant",
        "en" or "en-us" or "en-gb" => "en-US",
        "ja" or "ja-jp" => "ja-JP",
        _ => DefaultCulture
    };

    public string DisplayName => T("language");

    public string T(string key)
    {
        return _current.TryGetValue(key, out var value) ? value : _resources[DefaultCulture].GetValueOrDefault(key, key);
    }

    public string T(string key, params object[] arguments)
    {
        var format = T(key);
        return arguments is { Length: > 0 } ? string.Format(FormatCulture, format, arguments) : format;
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
