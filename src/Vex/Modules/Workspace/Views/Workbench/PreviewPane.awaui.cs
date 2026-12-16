using System;
using AwA.Arc;
using StreamMark.AwAUI;
using AwAUI.Mvvm;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class PreviewPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public MarkdownServices Services { get; } = new()
    {
        Plugins = [new MermaidPlugin()],
    };

    private State<string>? _preview;
    private MarkdownView? _view;
    private string? _lastBody;

    protected override void OnMount()
    {
        _preview = ObservableStateAdapter.ToState(Vm, nameof(WorkbenchViewModel.PreviewMarkdown), x => x.PreviewMarkdown);
        EventBus.Default.Subscribe(this);
    }

    protected override void OnUnmount()
    {
        EventBus.Default.Unsubscribe(this);
        _preview = null;
        _view = null;
    }

    private void OnMarkdownReady(Markdown markdown)
    {
        _view = markdown.View;
    }

    private void OnTaskToggle(StreamMark.AwAUI.TaskToggleRequestedEventArgs request)
    {
        var updated = request.ApplyTo(Vm.Markdown);
        if (updated is not null)
        {
            Vm.SetMarkdown(updated);
        }
    }

    [CodeWF.Toolkit.EventBus.EventHandler]
    private void Handle(NavigateToLineCommand command)
    {
        if (_view is null)
        {
            return;
        }
        var offset = OffsetOfLine(Vm.PreviewMarkdown, command.Line);
        _view.ScrollToSourceOffset(offset);
    }

    private static int OffsetOfLine(string text, int line)
    {
        var target = Math.Max(1, line);
        var offset = 0;
        var current = 1;
        foreach (var segment in text.Split('\n'))
        {
            if (current >= target)
            {
                break;
            }
            offset += segment.Length + 1;
            current++;
        }
        return offset;
    }

    private string T(string key) => Vm.T(key);
}
