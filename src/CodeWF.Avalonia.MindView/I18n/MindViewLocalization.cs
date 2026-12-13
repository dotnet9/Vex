using CodeWF.Toolkit.Lang.Json;

namespace CodeWF.Avalonia.MindView.I18n;

public static class MindViewLocalization
{
    private static readonly JsonLocalizer Resources = new(typeof(MindViewLocalization).Assembly);
    public static string GetResource(string key, string? cultureName = null) => Resources.GetResource(key, cultureName);
}
