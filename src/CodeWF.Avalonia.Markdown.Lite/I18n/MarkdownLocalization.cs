using CodeWF.Toolkit.Lang.Json;

namespace CodeWF.Avalonia.Markdown;

public static class MarkdownLocalization
{
    private static readonly JsonLocalizer Resources = new(typeof(MarkdownLocalization).Assembly);

        public static string GetResource(string key, string? cultureName = null) => Resources.GetResource(key, cultureName);
}
