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

    private ObservableStateAdapter<string>? _previewAdapter;
    private State<string>? _preview;
    private MarkdownView? _view;
    private string? _lastBody;
    private readonly State<double> _typeSize = new(16);
    private readonly State<double> _typeLeading = new(1.9);

    protected override void OnMount()
    {
        _previewAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.PreviewMarkdown), x => x.PreviewMarkdown);
        _preview = _previewAdapter.State;
        Vm.ThemeService.ThemeChanged += OnAppThemeChanged;
        Vm.PropertyChanged += OnVmPropertyChanged;
        EventBus.Default.Subscribe(this);
        RefreshWritingMetrics();
        Invalidate();
    }

    private void RefreshWritingMetrics()
    {
        var (size, leading) = Vm.TypographyService.GetWritingMetrics(Vm.TypographyKey);
        _typeSize.Value = size;
        _typeLeading.Value = leading;
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkbenchViewModel.TypographyKey))
        {
            RefreshWritingMetrics();
            Invalidate();
        }
    }

    protected override void OnUnmount()
    {
        Vm.ThemeService.ThemeChanged -= OnAppThemeChanged;
        Vm.PropertyChanged -= OnVmPropertyChanged;
        EventBus.Default.Unsubscribe(this);
        _previewAdapter?.Dispose();
        _previewAdapter = null;
        _preview = null;
        _view = null;
    }

    private void OnAppThemeChanged()
    {
        if (_view is not null)
        {
            _view.Theme = BuildTheme();
        }
    }

    private StreamMark.AwAUI.Themes.StreamMarkTheme BuildTheme()
    {
        return Vm.ThemeService.IsDark
            ? StreamMark.AwAUI.Themes.StreamMarkTheme.Dark
            : StreamMark.AwAUI.Themes.StreamMarkTheme.Light;
    }

    private void OnMarkdownReady(Markdown markdown)
    {
        _view = markdown.View;
        if (_view is not null)
        {
            _view.Theme = BuildTheme();
        }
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
