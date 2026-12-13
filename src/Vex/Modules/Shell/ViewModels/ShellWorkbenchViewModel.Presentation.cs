using Avalonia.Input;
using ReactiveUI;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Shell.ViewModels;

public sealed partial class ShellWorkbenchViewModel
{
    private MarkdownPresentationDocument? _presentationDocument;
    private int _presentationIndex;
    private bool _presentationOutline;
    private bool _presentationMap;
    private string _presentationMarkdown = string.Empty;
    public IReadOnlyList<MarkdownPresentationDocument.Section> PresentationSections => _presentationDocument?.Sections ?? [];
    public int PresentationIndex => _presentationIndex;
    public string PresentationMarkdown => IsPresenting ? _presentationMarkdown : _document.Markdown;
    public string PresentationProgress => $"{_presentationIndex + 1} / {PresentationSections.Count}";
        public double PresentationProgressValue => PresentationSections.Count == 0 ? 1 : (_presentationIndex + 1.0) / PresentationSections.Count;
    public bool PresentationOutline => IsPresenting && _presentationOutline;
    public bool PresentationMap => IsPresenting && _presentationMap;
        public bool PresentationDocument => IsPresenting && !_presentationMap;
        public Avalonia.Thickness WorkspaceContentMargin => IsPresenting
        ? new(0, 0, DeckNavWidth, 0)
        : default;

        public double DeckNavWidth => PresentationOutline ? Math.Min(280, Math.Max(0, _layout.WorkspaceWidth) * .25) : 0;

        public Avalonia.Thickness DeckChromeMargin => new(0, 0, DeckNavWidth, 0);

        public Avalonia.Thickness DeckDockMargin => new(0, 0, PresentationOutline ? 12 : 40, 0);

        public Avalonia.Thickness DeckOutlineToggleMargin => new(0, 0, PresentationOutline ? Math.Max(0, DeckNavWidth - 32) : 8, 18);

        public double DeckZoomMin => PresentationMap ? .15 : 1;
    public double DeckZoomMax => PresentationMap ? 3 : 2.5;
    public double DeckZoomStep => PresentationMap ? .05 : .1;

        public double DeckScale
    {
        get => PresentationMap ? PresentationMapScale : PresentationZoom;
        set
        {
            if (PresentationMap) PresentationMapScale = value;
            else PresentationZoomValue = Math.Round(value, 1);
        }
    }

    public string DeckZoomLabel => L(PresentationMap ? VexL.ZoomMap : VexL.ZoomPresentation);
    public string DeckResetLabel => L(PresentationMap ? VexL.WBFit : VexL.ZoomRestoreFont);
    public bool DeckShowsProgress => IsPresenting;
    public void ResetPresentationZoom() => PresentationZoomValue = _presentationInitialZoom;

    public bool CanPreviousPresentation => _presentationIndex > 0;
    public bool CanNextPresentation => _presentationIndex + 1 < PresentationSections.Count;
    
    public void TogglePresentationOutline() { _presentationOutline = !_presentationOutline; NotifyPresentation(); }
    public void ShowPresentationDocument() { _presentationMap = false; NotifyPresentation(); }
    public void ShowPresentationOutline() { _presentationOutline = true; NotifyPresentation(); }
    public void ShowPresentationMap() { _presentationMap = true; NotifyPresentation(); }
    public void PreviousPresentation() => NavigatePresentation(_presentationIndex - 1);
    public void NextPresentation() => NavigatePresentation(_presentationIndex + 1);
    public void NavigatePresentation(int index)
    {
        if (!IsPresenting || index < 0 || index >= PresentationSections.Count) return;
        if (_presentationIndex != index) _presentationMarkdown = _presentationDocument!.MarkdownAt(index);
        _presentationIndex = index;
        NotifyPresentation();
    }
    private void BuildPresentation()
    {
        _presentationDocument = new(_document.Markdown, Path.GetFileNameWithoutExtension(_document.FilePath) ?? "Vex");
        _presentationIndex = 0;
        _presentationMarkdown = _presentationDocument.MarkdownAt(0);
        this.RaisePropertyChanged(nameof(PresentationSections));
    }
    public bool HandlePresentationKey(Key key)
    {
        if (!IsPresenting) return false;
        if (key is Key.Escape or Key.F11 or Key.F6) { StopPresentation(); return true; }
        if (key is Key.Add or Key.OemPlus) { IncreasePresentationText(); return true; }
        if (key is Key.Subtract or Key.OemMinus) { DecreasePresentationText(); return true; }
        if (key == Key.O) { TogglePresentationOutline(); return true; }
        if (key == Key.M) { if (PresentationMap) ShowPresentationDocument(); else ShowPresentationMap(); return true; }
        if (key == Key.D) { ShowPresentationDocument(); return true; }
        if (PresentationMap) return false;
        if (key is Key.Right or Key.PageDown || key == Key.Space && !PresentationOutline) { NextPresentation(); return true; }
        if (key is Key.Left or Key.PageUp) { PreviousPresentation(); return true; }
        if (key == Key.Home) { NavigatePresentation(0); return true; }
        if (key == Key.End) { NavigatePresentation(PresentationSections.Count - 1); return true; }
        return false;
    }
}
