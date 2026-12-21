using StreamMark.AwAUI.Selection;
using StreamMark.Core.Model;

namespace StreamMark.AwAUI.Plugins;

/// <summary>块级组件的复制 / 选区 / 搜索文本收集委托。</summary>
public delegate void ComponentTextCollector(ComponentBlock component, ComponentTextContext text);

public sealed class ComponentTextContext
{
    private readonly List<BlockText.Segment> _segments;
    private readonly PluginRegistry _plugins;

    internal ComponentTextContext(List<BlockText.Segment> segments, PluginRegistry plugins)
    {
        _segments = segments;
        _plugins = plugins;
    }

    public void AddText(string text) => _segments.Add(new BlockText.Segment(null, text, "\n"));

    public void AddInline(InlineContent content) => _segments.Add(new BlockText.Segment(content, null, "\n"));

    public void AddBlocks(IEnumerable<MarkdownBlock> blocks)
    {
        foreach (var block in blocks)
        {
            BlockText.CollectInto(block, _segments, _plugins);
        }
    }
}
