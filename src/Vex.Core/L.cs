using System.Globalization;
using CodeWF.Toolkit.Lang.Json;

namespace Vex.Core;

public static partial class L
{
    private static readonly JsonLocalizer Resources = new(typeof(L).Assembly, "zh-CN");

    public static string T(string key) => Resources.GetResource(key);

    public static string T(string key, params object[] arguments) =>
        arguments is { Length: > 0 } ? string.Format(CultureInfo.CurrentCulture, T(key), arguments) : T(key);

    public static string MermaidSource(string key) =>
        T(Prefix + "Mermaid.Source." + (key.Length == 0 ? key : char.ToUpperInvariant(key[0]) + key[1..]));
}
