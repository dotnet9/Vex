using System.Globalization;
using CodeWF.Toolkit.Lang;
using CodeWF.Toolkit.Lang.Json;

namespace Vex.Core;

public static partial class Lang
{
    private static readonly JsonLangPlugin<LocalizationLanguage> Resources = CreatePlugin();

    public static string T(string key) => Resources.GetResource(key, I18nManager.Instance.Culture?.Name);

    public static string T(string key, params object[] arguments) =>
        arguments is { Length: > 0 } ? string.Format(CultureInfo.CurrentCulture, T(key), arguments) : T(key);

    public static string MermaidSource(string key) =>
        T(Prefix + "Mermaid.Source." + (key.Length == 0 ? key : char.ToUpperInvariant(key[0]) + key[1..]));

    public static void Reload() => Resources.Load(I18nManager.Instance.Culture ?? new CultureInfo("zh-CN"));

    private static JsonLangPlugin<LocalizationLanguage> CreatePlugin()
    {
        var plugin = new JsonLangPlugin<LocalizationLanguage> { ScanResourceFolder = true };
        plugin.Load(new CultureInfo("zh-CN"));
        return plugin;
    }
}
