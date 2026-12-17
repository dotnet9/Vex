using System.ComponentModel;
using Avalonia;
using CodeWF.Toolkit.EventBus;
using ReactiveUI;
using Vex.Core.Messaging;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.ViewModels;

public sealed class MarkdownPreviewViewModel : ReactiveObject
{
    public EditorPreferences Preferences { get; }
    public double BodyFontSize => IsPresenting ? 15 * PresentationZoom : Preferences.ResolveBodyFontSize(TypographyTheme);
    public double CodeBlockFontSize => IsPresenting ? BodyFontSize * 14 / 15 : Preferences.CodeFontSize;
    private readonly IEditorAppearanceState _appearanceState;
    private readonly Vex.Modules.Shell.ViewModels.ShellWorkbenchViewModel _workbench;
    public bool IsTaskEditingEnabled => _workbench.IsSourceEditing;
        public bool IsDiagramEditingEnabled => !_workbench.IsReading;
    public bool IsPresenting => _workbench.IsPresenting;
        public bool IsPreviewVisible => _workbench.IsPreviewVisible;
    public double PresentationZoom => IsPresenting ? _workbench.PresentationZoom : 1;
        public double DocumentScale => IsPresenting ? 1 : Preferences.ContentZoomFactor;
    private double _displayWidth = 1920;
        public double MaximumReadingWidth => _displayWidth / 2 / Math.Max(.1, DocumentScale);

    public void UpdateDisplayMetrics(double pixelWidth, double scaling)
    {
        if (!double.IsFinite(pixelWidth) || pixelWidth <= 0 || !double.IsFinite(scaling) || scaling <= 0) return;
        var width = pixelWidth / scaling;
        if (Math.Abs(width - _displayWidth) < .1) return;
        _displayWidth = width;
        this.RaisePropertyChanged(nameof(MaximumReadingWidth));
    }
    private string? _imageBasePath;
    private string _markdown;
    private string _sourceMarkdown;
    private string? _sourceImageBasePath;
    private int _previewSourceLine = 1;
    private int _remoteImageRefreshVersion;
    private string _typographySize;
    private string? _typographyTheme;
    private double _notifiedPresentationZoom = 1;
    private bool _notifiedIsPresenting;

    public MarkdownPreviewViewModel(
        IWorkspaceDocumentState documentState,
        EditorPreferences preferences,
        IEditorAppearanceState appearanceState,
        Vex.Modules.Shell.ViewModels.ShellWorkbenchViewModel workbench)
    {
        Preferences = preferences;
        preferences.PreferencesChanged += (_, _) =>
        {
            this.RaisePropertyChanged(nameof(BodyFontSize));
            this.RaisePropertyChanged(nameof(CodeBlockFontSize));
            this.RaisePropertyChanged(nameof(DocumentScale));
            this.RaisePropertyChanged(nameof(MaximumReadingWidth));
        };
        _workbench = workbench;
        _notifiedIsPresenting = workbench.IsPresenting;
        workbench.PropertyChanged += OnWorkbenchPropertyChanged;
        _appearanceState = appearanceState;
        _sourceImageBasePath = documentState.FilePath;
        _imageBasePath = workbench.IsPreviewVisible ? _sourceImageBasePath : null;
        _sourceMarkdown = documentState.Markdown;
        _markdown = workbench.IsPreviewVisible ? _sourceMarkdown : string.Empty;
        _typographySize = appearanceState.TypographySize;
        _typographyTheme = appearanceState.TypographyTheme;
        _appearanceState.Changed += OnAppearanceChanged;
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe(this);
    }

    public string Markdown
    {
        get => _markdown;
        private set => this.RaiseAndSetIfChanged(ref _markdown, value);
    }

    public string? ImageBasePath
    {
        get => _imageBasePath;
        private set => this.RaiseAndSetIfChanged(ref _imageBasePath, value);
    }

        public int PreviewSourceLine
    {
        get => _previewSourceLine;
        set => this.RaiseAndSetIfChanged(ref _previewSourceLine, value);
    }

        public int RemoteImageRefreshVersion
    {
        get => _remoteImageRefreshVersion;
        private set => this.RaiseAndSetIfChanged(ref _remoteImageRefreshVersion, value);
    }

    public string TypographySize
    {
        get => _typographySize;
        private set => this.RaiseAndSetIfChanged(ref _typographySize, value);
    }

    public string? TypographyTheme
    {
        get => _typographyTheme;
        private set { this.RaiseAndSetIfChanged(ref _typographyTheme, value); this.RaisePropertyChanged(nameof(BodyFontSize)); }
    }

        public Thickness ReadingDockMargin => new(0, 0, _workbench.ShowOutlineSidebar ? 12 : 31, 0);

        public bool ShowReadingDock => !IsPresenting;

        public bool ShowStatusZoom => !IsPresenting && _workbench.IsPreviewVisible;

        public void ResetReadingZoom() => Preferences.ContentZoom = 100;

    [EventHandler]
    public void ApplyMarkdownDocumentChanged(MarkdownDocumentChangedCommand command)
    {
        SetDocument(command.Markdown, command.FilePath);
    }

    [EventHandler]
    public void ApplyMarkdownPreviewRefresh(MarkdownPreviewRefreshCommand command)
    {
        SetDocument(command.Markdown, command.FilePath);
        
        RemoteImageRefreshVersion++;
    }

    [EventHandler]
    public void ApplyMarkdownTextChanged(MarkdownTextChangedCommand command)
    {
        PreviewSourceLine = command.CaretLine;
    }

    public void CommitDiagramEdit(string original, string markdown, int start)
    {
        if (Markdown != original || markdown == original) return;
        var line = original.AsSpan(0, Math.Clamp(start, 0, original.Length)).Count('\n') + 1;
        _workbench.History.BreakGroup();
        EventBus.Default.Publish(new MarkdownTextChangedCommand(markdown, line, 1));
        _workbench.History.BreakGroup();
    }

    public Vex.Modules.Shell.ViewModels.ShellWorkbenchViewModel Workbench => _workbench;

    public bool CommitDocumentEdit(string original, string markdown)
    {
        if (Markdown != original || markdown == original) return false;
        _workbench.History.BreakGroup();
        EventBus.Default.Publish(new MarkdownTextChangedCommand(markdown, 1, 1));
        _workbench.History.BreakGroup();
        return true;
    }

    private void OnAppearanceChanged(object? sender, EventArgs e)
    {
        TypographySize = _appearanceState.TypographySize;
        TypographyTheme = _appearanceState.TypographyTheme;
    }

    private void SetDocument(string? markdown, string? filePath)
    {
        _sourceMarkdown = markdown ?? string.Empty;
        _sourceImageBasePath = filePath;
        SynchronizeVisibleDocument();
    }

    private void SynchronizeVisibleDocument(bool restoreHidden = false)
    {
        
        if (!restoreHidden && !_workbench.IsPreviewVisible && !IsPresenting) return;
        ImageBasePath = _sourceImageBasePath;
        Markdown = IsPresenting ? _workbench.PresentationMarkdown : _sourceMarkdown;
    }

    private void OnWorkbenchPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        
        var enteringPresentation = e.PropertyName == nameof(_workbench.IsPresenting) && IsPresenting;
        if (enteringPresentation) this.RaisePropertyChanged(nameof(IsPresenting));
        
        
        if (e.PropertyName is nameof(_workbench.PresentationMarkdown) or nameof(_workbench.IsPresenting)
            || e.PropertyName == nameof(_workbench.IsPreviewVisible) && _notifiedIsPresenting == IsPresenting)
            
            
            SynchronizeVisibleDocument(restoreHidden: !IsPresenting && _notifiedIsPresenting);
        if (e.PropertyName == nameof(_workbench.IsPresenting)) _notifiedIsPresenting = IsPresenting;
        if (e.PropertyName == nameof(_workbench.IsPresenting)) this.RaisePropertyChanged(nameof(ShowReadingDock));
        if (e.PropertyName is nameof(_workbench.IsPresenting) or nameof(_workbench.IsPreviewVisible))
            this.RaisePropertyChanged(nameof(ShowStatusZoom));
        if (e.PropertyName == nameof(_workbench.ShowOutlineSidebar)) this.RaisePropertyChanged(nameof(ReadingDockMargin));
        if (e.PropertyName == nameof(_workbench.IsPresenting) && !enteringPresentation) this.RaisePropertyChanged(nameof(IsPresenting));
        if (e.PropertyName is nameof(_workbench.IsPresenting) or nameof(_workbench.PresentationZoom)
            && _notifiedPresentationZoom != PresentationZoom)
        { _notifiedPresentationZoom = PresentationZoom; this.RaisePropertyChanged(nameof(PresentationZoom)); this.RaisePropertyChanged(nameof(DocumentScale)); }
        if (e.PropertyName is nameof(_workbench.IsPresenting) or nameof(_workbench.PresentationZoom))
        {
            this.RaisePropertyChanged(nameof(BodyFontSize));
            this.RaisePropertyChanged(nameof(CodeBlockFontSize));
        }
        if (e.PropertyName == nameof(_workbench.IsSourceEditing))
        {
            this.RaisePropertyChanged(nameof(IsTaskEditingEnabled));
        }
        if (e.PropertyName == nameof(_workbench.IsReading))
        {
            this.RaisePropertyChanged(nameof(IsDiagramEditingEnabled));
        }
        if (e.PropertyName == nameof(_workbench.IsPreviewVisible))
        {
            this.RaisePropertyChanged(nameof(IsPreviewVisible));
        }
    }

}
