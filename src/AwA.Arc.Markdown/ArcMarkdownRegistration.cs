using System.Runtime.CompilerServices;

namespace AwA.Arc;

internal static class ArcMarkdownRegistration
{
    #pragma warning disable CA2255
    [ModuleInitializer]
    #pragma warning restore CA2255
    internal static void Initialize()
    {
        ArcMarkdownRenderer.Factory ??= static (markdown, className) =>
            new Markdown { Text = markdown, Class = className };
    }
}
