using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace Vex.Services;

public sealed class I18nService
{
    public const string DefaultCulture = "zh-CN";

    public static string RootFolder => Path.Combine(AppContext.BaseDirectory, "i18n");

    private string[] _cultures = [DefaultCulture];

    private readonly Dictionary<string, Dictionary<string, string>> _resources = new(StringComparer.Ordinal);
    private Dictionary<string, string> _current;

    public I18nService()
    {
        Reload();
        Culture = DefaultCulture;
        SyncEngineCulture(DefaultCulture);
    }

    public event Action? LanguageChanged;

    public string Culture { get; private set; }

    public IReadOnlyList<string> Cultures => _cultures;
    public IReadOnlyList<string> LanguageNames { get; private set; } = [DefaultCulture];
    public int SelectedIndex => Array.IndexOf(_cultures, Culture);
    public CultureInfo FormatCulture => CultureInfo.GetCultureInfo(Culture);

    public void Select(int index)
    {
        if ((uint)index < _cultures.Length) SetCulture(_cultures[index]);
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
        if (_current.TryGetValue(key, out var value)) return value;
        var culture = Culture;
        while (!string.IsNullOrEmpty(culture))
        {
            var parent = CultureInfo.GetCultureInfo(culture).Parent;
            if (string.IsNullOrEmpty(parent.Name)) break;
            culture = parent.Name;
            if (_resources.TryGetValue(culture, out var chain) && chain.TryGetValue(key, out value)) return value;
        }
        return _resources.TryGetValue(DefaultCulture, out var fallback)
            ? fallback.GetValueOrDefault(key, key)
            : key;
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
        SyncEngineCulture(culture);
        LanguageChanged?.Invoke();
    }

    public void Reload()
    {
        _resources.Clear();
        LoadCulturesFromFolder();
        var customs = _resources.Keys.Where(name => !IsBuiltin(name))
            .OrderBy(name => name, StringComparer.Ordinal);
        _cultures = LanguageFileStore.BuiltInCultures.Where(_resources.ContainsKey).Concat(customs).ToArray();
        var preferred = string.IsNullOrEmpty(Culture) ? DefaultCulture : Culture;
        _current = _resources.GetValueOrDefault(preferred)
            ?? _resources.GetValueOrDefault(DefaultCulture)
            ?? [];
        Culture = _resources.ContainsKey(preferred) ? preferred : DefaultCulture;
        LanguageNames = _cultures.Select(name => _resources.GetValueOrDefault(name)
            .GetValueOrDefault("language", name)).ToArray();
        SyncEngineCulture(Culture);
        LanguageChanged?.Invoke();
    }

    private static bool IsBuiltin(string culture) =>
        culture is "zh-CN" or "zh-Hant" or "en-US" or "ja-JP";

    private static void SyncEngineCulture(string culture)
    {
        try
        {
            CodeWF.Toolkit.Lang.I18nManager.Instance.Culture = new CultureInfo(culture);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[I18n] engine culture sync failed: {error.Message}", error);
        }
    }

    private void LoadCulturesFromFolder()
    {
        var root = RootFolder;
        if (!Directory.Exists(root)) return;
        foreach (var file in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories).OrderBy(name => name, StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var separator = name.LastIndexOf('_');
            if (separator <= 0 || separator == name.Length - 1) continue;
            var culture = name[(separator + 1)..];
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                if (!document.RootElement.TryGetProperty("cultureName", out var nameElement)) continue;
                var declared = nameElement.GetString();
                if (string.IsNullOrWhiteSpace(declared)) continue;
                if (!_resources.TryGetValue(culture, out var target))
                {
                    target = new Dictionary<string, string>(StringComparer.Ordinal);
                    _resources[culture] = target;
                }
                Flatten(document.RootElement, string.Empty, target);
            }
            catch (Exception error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[I18n] failed to load {Path.GetFileName(file)}: {error.Message}", error);
            }
        }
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
