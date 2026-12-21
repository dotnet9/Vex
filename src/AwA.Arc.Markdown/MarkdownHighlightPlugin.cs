using StreamMark.AwAUI.Plugins;

namespace AwA.Arc;

/// <summary>
/// StreamMark plugin that highlights fenced code blocks with Arc's Monarch syntax provider
/// (<c>ArcHighlighting.Enable()</c>) and Arc's OKLCH syntax palette.
/// </summary>
public sealed class MarkdownHighlightPlugin : IMarkdownPlugin
{
    public string Name => "arc-highlight";

    public void Configure(MarkdownPluginBuilder builder) => builder.UseHighlighter(MarkdownCodeHighlighter.Shared);
}
