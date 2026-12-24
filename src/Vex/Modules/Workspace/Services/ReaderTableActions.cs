using System;
using System.Threading.Tasks;
using AwAUI.Graphics;
using StreamMark.AwAUI.Plugins;
using StreamMark.AwAUI.Rendering;
using StreamMark.Core.Model;

namespace Vex.Modules.Workspace.Services;

internal sealed class ReaderTableActions(string label, Func<string, Task> export) : IMarkdownPlugin
{
    public string Name => "Vex.TableActions";

    public void Configure(MarkdownPluginBuilder builder)
    {
        var download = new PathBuilder()
            .MoveTo(12, 3).LineTo(12, 15).MoveTo(7, 10).LineTo(12, 15).LineTo(17, 10)
            .MoveTo(4, 15).LineTo(4, 20).LineTo(20, 20).LineTo(20, 15).ToPath();
        builder.AddBlockAction(new BlockActionDescriptor("vex.table.csv", label, download,
            block => block is TableBlock, ExportAsync) { Targets = BlockActionTargets.Table });
    }

    private Task ExportAsync(BlockActionContext context)
    {
        var markdown = TableBlockView.ToMarkdown((TableBlock)context.Block).TrimEnd('\r', '\n');
        return export(markdown);
    }
}
