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

    private string[] _cultures = ["zh-CN", "zh-Hant", "en-US", "ja-JP"];

    private readonly Dictionary<string, Dictionary<string, string>> _resources = new(StringComparer.Ordinal);
    private Dictionary<string, string> _current;

    public I18nService()
    {
        foreach (var culture in _cultures)
        {
            _resources[culture] = LoadCulture(culture);
        }
        LoadExternalCultures();
        _cultures = [.. _resources.Keys];
        _current = _resources[DefaultCulture];
        Culture = DefaultCulture;
        SyncEngineCulture(DefaultCulture);
        LanguageNames = _cultures.Select(name => _resources[name].GetValueOrDefault("language", name)).ToArray();
    }

    public event Action? LanguageChanged;

    public string Culture { get; private set; }

    public IReadOnlyList<string> Cultures => _cultures;
    public IReadOnlyList<string> LanguageNames { get; private set; }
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
        SyncEngineCulture(culture);
        LanguageChanged?.Invoke();
    }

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

    private void LoadExternalCultures()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "i18n");
        if (!Directory.Exists(root)) return;
        foreach (var file in Directory.GetFiles(root, "*.json"))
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

    private static Dictionary<string, string> LoadCulture(string culture)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"Vex.I18n.Vex_{culture}.json";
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
