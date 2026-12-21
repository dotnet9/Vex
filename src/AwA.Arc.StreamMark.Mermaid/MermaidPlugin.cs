using StreamMark.AwAUI.Plugins;

namespace StreamMark.Mermaid;

/// <summary>Mermaid 图表插件：为 <c>```mermaid</c> 围栏提供离线矢量渲染。</summary>
public sealed class MermaidPlugin(MermaidDiagramRenderer? renderer = null) : IMarkdownPlugin
{
    public string Name => "mermaid";

    public void Configure(MarkdownPluginBuilder builder) =>
        builder.AddDiagramRenderer(renderer ?? new MermaidDiagramRenderer());
}
