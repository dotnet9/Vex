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
            if (block.Kind is "frontmatter" or "code" or "math" or "heading" or "paragraph" or "quote" or
                "alert" or "rule" or "list" || block.Table is not null) continue;
            return false;
        }
        return true;
    }

    public DocumentMarkdownPipeline Pipeline { get; } = new();

    private ObservableStateAdapter<string>? _previewAdapter;
    private State<string>? _preview;
    private MarkdownView? _view;
    private PointerEvent? _press;
    private AwAUI.Css.Cascade.CascadeStyleSheet? _typographySheet;
    private readonly State<double> _typeSize = new(16);
    private readonly State<double> _typeLeading = new(30.4);

    protected override void OnMount()
    {
        _previewAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.PreviewMarkdown), x => x.PreviewMarkdown);
        _preview = _previewAdapter.State;
        Pipeline.Configure(Vm.Writing.Markdown);
        Pipeline.Update(Vm.FilePath);
        Vm.ThemeService.ThemeChanged += OnAppThemeChanged;
        Vm.PropertyChanged += OnVmPropertyChanged;
        EventBus.Default.Subscribe(this);
        if (Root is { } root)
        {
            root.Input.PreviewPointerDown += ReaderPointerDown;
            root.Input.PreviewKeyDown += ReaderKeyDown;
        }
        RefreshWritingMetrics();
        ApplyTypographyStylesheet();
        Invalidate();
    }

    private void ApplyTypographyStylesheet()
    {
        var pipeline = Root?.Pipeline as RenderPipeline;
        if (pipeline is null) return;
        if (_typographySheet is not null)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
        var css = Vm.TypographyService.BuildBlockCss(Vm.TypographyKey);
        if (css.Length == 0) return;
        _typographySheet = pipeline.AddStyleSheet(css, "vex-preview-typography-" + Vm.TypographyKey);
    }

    private void RefreshWritingMetrics()
    {
        var (size, leading) = Vm.TypographyService.ReadingMetrics(Vm.TypographyKey, Vm.ThemeService.MarkdownDensity);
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
        if (e.PropertyName is nameof(WorkbenchViewModel.FindMatches) or nameof(WorkbenchViewModel.CurrentMatch) or nameof(WorkbenchViewModel.PreviewMarkdown)
            && _view is not null)
        {
            Root?.RequestAfterLayout(HighlightPreview);
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.FilePath) or nameof(WorkbenchViewModel.Writing))
        {
            Pipeline.Configure(Vm.Writing.Markdown);
            Pipeline.Update(Vm.FilePath);
            Invalidate();
        }
    }

    protected override void OnUnmount()
    {
        if (Root is { } root)
        {
            root.Input.PreviewPointerDown -= ReaderPointerDown;
            root.Input.PreviewKeyDown -= ReaderKeyDown;
        }
        _readers.Clear();
        if (_typographySheet is not null && Root?.Pipeline is RenderPipeline pipeline)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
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
        ApplyTypographyStylesheet();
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
            RegisterReader(_view);
            Root?.RequestAfterLayout(HighlightPreview);
        }
    }

    private void HighlightPreview()
    {
        if (_view is null || _useBlocks || _preview is null) return;
        var body = _preview.Peek();
        var origin = Vm.Markdown.Length - body.Length;
        RenderedFindHighlights.Apply(_view, body, origin, Vm.FindMatches, Vm.CurrentMatch);
        if (Vm.CurrentMatch is { } match && match.Start >= origin)
            _view.ScrollToSourceOffset(match.Start - origin);
    }

    private void RecordPress(PointerEvent press)
    {
        _press = press;
    }

    private void OnLinkClicked(LinkClickedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Url)) return;
        args.Handled = true;
        Vex.Services.MarkdownSelectionInterop.EndStalePress(_view, _press);
        Vm.OpenMarkdownLink(args.Url, args.Text, args.RequiresConfirmation);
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
        if (command.DocumentSource is { } source && source != Vm.Store.SourceId) return;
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
