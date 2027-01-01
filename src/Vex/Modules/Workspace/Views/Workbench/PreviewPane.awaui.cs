using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwA.Arc;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Rendering;
using AwAUI.Mvvm;
using AwAUI.UI;
using CodeWF.Toolkit.EventBus;
using Vex.Core.FrontMatter;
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

    public DocumentMarkdownPipeline Pipeline { get; } = new();

    private ObservableStateAdapter<string>? _previewAdapter;
    private State<string>? _preview;
    private MarkdownView? _view;
    private readonly ReadingBlockStyles _readingBlocks = new();
    private ReadingTableLayout? _tables;
    private Ref<Element>? _bodyRef;
    private State<DocumentTable?>? _tablePreviewState;
    private ReadingTableLayout TableLayout => _tables ??= new();
    private Ref<Element> BodyRef => _bodyRef ??= new();
    private State<DocumentTable?> TablePreview => _tablePreviewState ??= new((DocumentTable?)null);
    private ScrollController? _scrollController;
    private bool _mounted;
    private bool _scrollSyncQueued;

    public void RefreshRemoteImages()
    {
        Pipeline.RefreshRemoteImages();
        Invalidate();
    }

    private void OnRemoteImagesRefresh() => RefreshRemoteImages();

    private bool OnDiagramSourceEdit(StreamMark.Core.Model.CodeBlock code, string newSource)
    {
        var markdown = Vm.Markdown;
        var fenceTag = "```mermaid";
        var index = 0;
        while ((index = markdown.IndexOf(fenceTag, index, System.StringComparison.Ordinal)) >= 0)
        {
            var bodyStart = markdown.IndexOf('\n', index);
            if (bodyStart < 0) break;
            var bodyEnd = markdown.IndexOf("\n```", bodyStart, System.StringComparison.Ordinal);
            if (bodyEnd < 0) break;
            var body = markdown[(bodyStart + 1)..bodyEnd].TrimEnd('\r');
            if (body == code.Code.TrimEnd('\r'))
            {
                Vm.Markdown = markdown[..(bodyStart + 1)] + newSource.TrimEnd('\r', '\n') + markdown[bodyEnd..];
                return true;
            }
            index = bodyEnd;
        }
        return false;
    }

    private PointerEvent? _press;
    private AwAUI.Css.Cascade.CascadeStyleSheet? _typographySheet;
    private readonly State<double> _typeSize = new(16);
    private readonly State<double> _typeLeading = new(30.4);
    private readonly State<bool> _frontMatterExpanded = new(false);

    private void ToggleFrontMatter() => _frontMatterExpanded.Value = !_frontMatterExpanded.Value;

    private string? CoverSource(string cover)
    {
        if (string.IsNullOrWhiteSpace(cover)) return null;
        var candidate = cover.Trim().Trim('"', '\'');
        if (Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && (uri.Scheme is "http" or "https" || uri.IsFile))
        {
            return uri.IsFile ? uri.LocalPath : candidate;
        }
        if (Vm.FilePath is not { } documentPath) return null;
        var directory = Path.GetDirectoryName(documentPath);
        if (string.IsNullOrEmpty(directory)) return null;
        var full = Path.Combine(directory, candidate);
        return File.Exists(full) ? full : null;
    }

    private string ChipClass(string kind) => "fm-chip fm-chip-" + kind;

    private string FrontMatterMoreLabel(int count)
    {
        var template = T(_frontMatterExpanded.Value ? Lang.InstantPane.FrontMatterLess : Lang.InstantPane.FrontMatterMore);
        return template + " (" + count.ToString(System.Globalization.CultureInfo.CurrentCulture) + ")";
    }

    protected override void OnMount()
    {
        _mounted = true;
        _previewAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.PreviewMarkdown), x => x.PreviewMarkdown);
        _preview = _previewAdapter.State;
        Pipeline.OnDiagramSourceEdit = OnDiagramSourceEdit;
        Pipeline.MenuTextResolver = command => MarkdownMenuText.Resolve(Vm, command);
        Pipeline.ConfigureTableActions(Vm.T(Lang.DocumentGrid.TableDownloadCsv), ExportTableAsync);
        Pipeline.Configure(Vm.Writing.Markdown);
        Pipeline.Update(Vm.FilePath);
        Vm.ThemeService.ThemeChanged += OnAppThemeChanged;
        Vm.PropertyChanged += OnVmPropertyChanged;
        Vm.RemoteImagesRefreshRequested += OnRemoteImagesRefresh;
        EventBus.Default.Subscribe(this);
        if (Root is { } root)
        {
            root.Input.PreviewPointerDown += ReaderPointerDown;
            root.LayoutCompleted += RefreshReadingBlocks;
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
        if (e.PropertyName is nameof(WorkbenchViewModel.PreviewMarkdown) or nameof(WorkbenchViewModel.FilePath))
            CloseTablePreview();
        if (e.PropertyName == nameof(WorkbenchViewModel.LanguageVersion))
        {
            Pipeline.ConfigureTableActions(Vm.T(Lang.DocumentGrid.TableDownloadCsv), ExportTableAsync);
            Invalidate();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.TypographyKey) or nameof(WorkbenchViewModel.ReadingZoom) or nameof(WorkbenchViewModel.TypographyThemes))
        {
            OnAppThemeChanged();
            Invalidate();
        }
        if (e.PropertyName is nameof(WorkbenchViewModel.FindMatches) or nameof(WorkbenchViewModel.CurrentMatch) or nameof(WorkbenchViewModel.PreviewMarkdown)
            && _view is not null)
        {
            Root?.RequestAfterLayout(() =>
            {
                HighlightPreview();
                Pipeline.NotifyDocumentChanged();
            });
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
            root.LayoutCompleted -= RefreshReadingBlocks;
            root.Input.PreviewKeyDown -= ReaderKeyDown;
        }
        _readers.Clear();
        if (_typographySheet is not null && Root?.Pipeline is RenderPipeline pipeline)
        {
            pipeline.RemoveStyleSheet(_typographySheet);
            _typographySheet = null;
        }
        _mounted = false;
        _scrollSyncQueued = false;
        Vm.ThemeService.ThemeChanged -= OnAppThemeChanged;
        Vm.PropertyChanged -= OnVmPropertyChanged;
        Vm.RemoteImagesRefreshRequested -= OnRemoteImagesRefresh;
        if (_view is not null)
        {
            _view.ImageClicked -= OnImageClicked;
        }
        if (_scrollController is not null)
        {
            _scrollController.Scrolled -= OnScrollContainerScrolled;
            _scrollController = null;
        }
        Pipeline.Dispose();
        EventBus.Default.Unsubscribe(this);
        _previewAdapter?.Dispose();
        _previewAdapter = null;
        _preview = null;
        _view = null;
        ReaderSelectionCopyQuery = null;
    }

    private void OnAppThemeChanged()
    {
        RefreshWritingMetrics();
        ApplyTypographyStylesheet();
        Invalidate();
    }

    private string AccentStyle()
    {
        var theme = Vm.TypographyService.Find(Vm.TypographyKey);
        var accent = Vm.ThemeService.IsDark ? theme?.DarkColor : theme?.LightColor;
        var decoration = Vm.TypographyService.Decoration(Vm.TypographyKey, Vm.ThemeService.IsDark);
        return FormattableString.Invariant($"--typography-accent:{accent};--type-decoration:{decoration};");
    }

    private StreamMark.AwAUI.Themes.StreamMarkTheme BuildTheme()
    {
        return Vm.TypographyService.ReadingTheme(Vm.TypographyKey, Vm.ThemeService.IsDark);
    }

    private StreamMark.AwAUI.Rendering.MarkdownStyle BuildMarkdownStyle()
    {
        var (size, leading) = Vm.TypographyService.ReadingMetrics(Vm.TypographyKey, Vm.ThemeService.MarkdownDensity);
        size *= Vm.ReadingZoom / 100;
        var style = Vm.TypographyService.BuildMarkdownStyle(Vm.TypographyKey, Vm.ThemeService.IsDark, size, leading);
        return AlignHeadingRule(style, size);
    }

    private StreamMark.AwAUI.Rendering.MarkdownStyle AlignHeadingRule(StreamMark.AwAUI.Rendering.MarkdownStyle style, double size)
    {
        if (Vm.TypographyKey != "Simple") return style;
        if (style.HeadingRules is not { } rules || !rules.TryGetValue(1, out var h1) || h1.BorderColor is null) return style;
        var computed = BodyRef.Current?.ComputedStyle;
        var border = computed?.GetCustomPropertyText("--border");
        var adjusted = new Dictionary<int, StreamMark.AwAUI.Rendering.MarkdownStyle.HeadingRule>(rules)
        {
            [1] = h1 with
            {
                TopMargin = -size * 0.5,
                BorderBottomPadding = size * 0.375,
                BorderColor = border is { Length: > 0 } && AwAUI.Color.TryParse(border, out var parsed) ? parsed : h1.BorderColor,
            }
        };
        return new StreamMark.AwAUI.Rendering.MarkdownStyle
        {
            IsDark = style.IsDark,
            ForegroundColor = style.ForegroundColor,
            SecondaryForegroundColor = style.SecondaryForegroundColor,
            LinkForegroundColor = style.LinkForegroundColor,
            SelectionBackgroundColor = style.SelectionBackgroundColor,
            CodeBackgroundColor = style.CodeBackgroundColor,
            CodeBorderColor = style.CodeBorderColor,
            InlineCodeBackgroundColor = style.InlineCodeBackgroundColor,
            InlineCodeForegroundColor = style.InlineCodeForegroundColor,
            ListMarkerForegroundColor = style.ListMarkerForegroundColor,
            MarkBackgroundColor = style.MarkBackgroundColor,
            SearchHighlightBackgroundColor = style.SearchHighlightBackgroundColor,
            SearchCurrentBackgroundColor = style.SearchCurrentBackgroundColor,
            QuoteBorderColor = style.QuoteBorderColor,
            TableBorderColor = style.TableBorderColor,
            TableHeaderBackgroundColor = style.TableHeaderBackgroundColor,
            HoverBackgroundColor = style.HoverBackgroundColor,
            FontFamilies = style.FontFamilies,
            MonospaceFontFamilies = style.MonospaceFontFamilies,
            FontSize = style.FontSize,
            LineHeight = style.LineHeight,
            CodeFontSize = style.CodeFontSize,
            CodeLineHeight = style.CodeLineHeight,
            BlockSpacing = style.BlockSpacing,
            CornerRadius = style.CornerRadius,
            HeadingRules = adjusted,
            QuoteBackgroundColor = style.QuoteBackgroundColor,
            QuoteCornerRadius = style.QuoteCornerRadius,
            ParagraphTextIndent = style.ParagraphTextIndent,
        };
    }

    private void OnMarkdownReady(Markdown markdown)
    {
        if (_view is not null)
        {
            _view.ImageClicked -= OnImageClicked;
        }
        _view = markdown.View;
        Pipeline.AttachView(_view);
        if (_view is not null)
        {
            RegisterReader(_view);
            ReaderSelectionCopyQuery = () => _view?.SelectionController.GetSelectedText();
            _view.ImageClicked += OnImageClicked;
            Root?.RequestAfterLayout(() =>
            {
                HookViewportScroll();
                HighlightPreview();
                Pipeline.NotifyDocumentChanged();
                RestorePendingReadingOffset();
            });
        }
    }

    private void RestorePendingReadingOffset()
    {
        if (_view is null) return;
        if (Vm.ConsumePendingReadingOffset() is not { } offset) return;
        var origin = Vm.Markdown.Length - Vm.PreviewMarkdown.Length;
        _view.ScrollToSourceOffset(Math.Max(0, offset - origin));
    }

    private void OnImageClicked(object? sender, ImageClickedEventArgs args)
    {
        if (!Pipeline.MediaZoom)
        {
            args.Handled = true;
        }
    }

    private async System.Threading.Tasks.Task ExportTableAsync(string markdown)
    {
        if (Root?.Host?.Window.StorageProvider is not { } provider) return;
        try
        {
            var table = DocumentTable.ParseForExport(markdown) ?? throw new FormatException(nameof(DocumentTable));
            var file = await provider.SaveFileAsync(new AwAUI.Platform.FilePickerOptions
            {
                Title = Vm.T(Lang.DocumentGrid.TableDownloadCsv),
                SuggestedFileName = System.IO.Path.ChangeExtension(Vm.FileName ?? "table", "csv"),
                DefaultExtension = "csv",
            });
            if (file is not null) await table.ExportAsync(file.Path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[PreviewPane] {error}", error);
            Vm.SetStatus(Vm.T(Lang.WorkbenchView.ErrorMessageActionFailed));
        }
    }

    private void HookViewportScroll()
    {
        if (!_mounted || _view is null) return;
        var host = ((StreamMark.AwAUI.Selection.ISelectionHost)_view).HostElement;
        var sc = host?.GetScrollContainer();
        if (sc is null || ReferenceEquals(sc, _scrollController)) return;
        if (_scrollController is not null)
        {
            _scrollController.Scrolled -= OnScrollContainerScrolled;
        }
        _scrollController = sc;
        sc.Scrolled += OnScrollContainerScrolled;
    }

    private void RefreshReadingBlocks(UIRoot root)
    {
        if (!_mounted) return;
        var view = _view?.Root == root ? _view : null;
        _readingBlocks.Apply(Vm.TypographyKey == "Simple" ? view : null, _typeSize.Peek());
        if (TableLayout.Update(view, BodyRef.Current)) Invalidate();
    }

    private void ShowTablePreview(DocumentTable table) => TablePreview.Value = table;

    private void CloseTablePreview() => TablePreview.Value = null;

    private void OnScrollContainerScrolled(ScrollEvent _)
    {
        if (!_mounted || _scrollSyncQueued) return;
        if (Root is { } root)
        {
            _scrollSyncQueued = true;
            root.RequestAfterLayout(FlushViewportScroll);
        }
        else
        {
            OnViewportScrolled();
        }
    }

    private void FlushViewportScroll()
    {
        _scrollSyncQueued = false;
        if (_mounted) OnViewportScrolled();
    }

    private void OnViewportScrolled()
    {
        if (_view?.FirstVisibleSourceOffset() is not { } offset) return;
        var origin = Vm.Markdown.Length - (_preview?.Peek().Length ?? Vm.Markdown.Length);
        Vm.UpdateOutlineFollow(Math.Max(0, offset + origin));
        Vm.RecordReadingPosition(offset + origin);
    }

    private void HighlightPreview()
    {
        if (_view is null || _preview is null) return;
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

    private bool _wheelHookWarned;

    private void OnPreviewWheel(WheelEvent e)
    {
        if (e.Modifiers.HasFlag(AwAUI.Platform.KeyModifiers.Control))
        {
            e.PreventDefault();
            var step = e.DeltaY < 0 ? 10 : -10;
            var next = Math.Clamp(Vm.ReadingZoom + step, 50, 200);
            if (next != Vm.ReadingZoom) Vm.SetReadingZoom(next);
            return;
        }
        if (_scrollController is null)
        {
            if (!_wheelHookWarned)
            {
                _wheelHookWarned = true;
                CodeWF.Toolkit.Logging.Logger.Warn("[PreviewPane] wheel dropped: reading scroll controller is not hooked");
            }
            return;
        }
        if (InPreviewBody(e.Target))
        {
            var inner = e.Target?.GetScrollContainer();
            if (inner is not null && !ReferenceEquals(inner, _scrollController)) return;
        }
        e.PreventDefault();
        var offsetX = _scrollController.OffsetX;
        var before = _scrollController.OffsetY;
        var target = before + e.DeltaY;
        if (!float.IsFinite((float)offsetX) || !float.IsFinite((float)target))
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[PreviewPane] wheel ignored on non-finite offset: x={offsetX} target={target}");
            return;
        }
        _scrollController.JumpTo(offsetX, target);
        var applied = _scrollController.OffsetY;
        if (Math.Abs(applied - before) <= 0.001 && Math.Abs(target - before) > 0.5)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[PreviewPane] wheel write had no effect: target={target:0.#} offset={applied:0.#}");
        }
    }

    private static bool InPreviewBody(Element? target)
    {
        for (var node = target; node is not null; node = node.Parent)
        {
            if (node.Classes.Contains("preview-body")) return true;
        }
        return false;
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
        if (_view is null || !_view.IsCurrent(request) || request.Marker.Length != 3) return;
        var body = Vm.PreviewMarkdown;
        if (_view.Snapshot?.SourceLength != body.Length ||
            !string.Equals(body, ((StreamMark.AwAUI.Selection.ISelectionHost)_view).GetSource(0, 0, body.Length), StringComparison.Ordinal)) return;
        Vm.ToggleRenderedTask(body, Vm.Markdown.Length - body.Length, request.Marker.Start, request.IsChecked);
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
