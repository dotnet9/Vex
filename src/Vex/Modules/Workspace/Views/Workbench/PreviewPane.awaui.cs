using System;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Rendering;
using AwAUI.Mvvm;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class PreviewPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    private string? _checkedBody;
    private bool _useBlocks;

    private bool UseDocumentBlocks()
    {
        var body = _preview?.Value;
        if (_checkedBody == body) return _useBlocks;
        _checkedBody = body;
        _useBlocks = !string.IsNullOrWhiteSpace(body) && body.Length <= 24000 && CanRender(Vm.InstantBlocks());
        return _useBlocks;
    }

    private static bool CanRender(System.Collections.Generic.IReadOnlyList<InstantBlock> blocks)
    {
        if (blocks.Count is 0 or > 100) return false;
        foreach (var block in blocks)
        {
            if (block.Kind is "frontmatter" or "code" or "math" || block.IsPlainHeading || block.IsPlainParagraph ||
                block.IsPlainTask || block.IsPlainQuote || block.Table is not null) continue;
            return false;
        }
        return true;
    }

    public DocumentMarkdownPipeline Pipeline { get; } = new();

    private ObservableStateAdapter<string>? _previewAdapter;
    private State<string>? _preview;
    private MarkdownView? _view;
    private string? _lastBody;
    private readonly State<double> _typeSize = new(16);
    private readonly State<double> _typeLeading = new(30.4);

    protected override void OnMount()
    {
        _previewAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.PreviewMarkdown), x => x.PreviewMarkdown);
        _preview = _previewAdapter.State;
        Pipeline.Update(Vm.FilePath);
        Vm.ThemeService.ThemeChanged += OnAppThemeChanged;
        Vm.PropertyChanged += OnVmPropertyChanged;
        EventBus.Default.Subscribe(this);
        RefreshWritingMetrics();
        Invalidate();
    }

    private void RefreshWritingMetrics()
    {
        var (size, leading) = Vm.TypographyService.ReadingMetrics(Vm.TypographyKey, Vm.ThemeService.Density);
        size *= Vm.ReadingZoom / 100;
        Reactive.Batch(() =>
        {
            _typeSize.Value = size;
            _typeLeading.Value = size * leading;
        });
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.TypographyKey) or nameof(WorkbenchViewModel.ReadingZoom) or nameof(WorkbenchViewModel.TypographyThemes))
        {
            OnAppThemeChanged();
            Invalidate();
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.CurrentMatch) && _view is not null)
        {
            if (Vm.CurrentMatch is { } match)
            {
                _view.ScrollToSourceOffset(match.Start);
            }
            Invalidate();
        }
        if (e.PropertyName == nameof(WorkbenchViewModel.FilePath))
        {
            Pipeline.Update(Vm.FilePath);
            Invalidate();
        }
    }

    protected override void OnUnmount()
    {
        Vm.ThemeService.ThemeChanged -= OnAppThemeChanged;
        Vm.PropertyChanged -= OnVmPropertyChanged;
        Pipeline.Dispose();
        EventBus.Default.Unsubscribe(this);
        _previewAdapter?.Dispose();
        _previewAdapter = null;
        _preview = null;
        _view = null;
    }

    private void OnAppThemeChanged()
    {
        RefreshWritingMetrics();
        if (_view is not null)
        {
            _view.Theme = BuildTheme();
        }
    }

    private StreamMark.AwAUI.Themes.StreamMarkTheme BuildTheme()
    {
        return Vm.TypographyService.ReadingTheme(Vm.TypographyKey, Vm.ThemeService.IsDark);
    }

    private string AccentStyle()
    {
        var theme = Vm.TypographyService.Find(Vm.TypographyKey);
        var accent = Vm.ThemeService.IsDark ? theme?.DarkColor : theme?.LightColor;
        var decoration = Vm.TypographyService.Decoration(Vm.TypographyKey, Vm.ThemeService.IsDark);
        return FormattableString.Invariant($"--typography-accent:{accent};--type-decoration:{decoration};");
    }

    private void OnMarkdownReady(Markdown markdown)
    {
        _view = markdown.View;
        if (_view is not null)
        {
            _view.Theme = BuildTheme();
        }
    }

    private void OnLinkClicked(LinkClickedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Url)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(args.Url)
            {
                UseShellExecute = true,
            });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Preview] {error}", error);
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
