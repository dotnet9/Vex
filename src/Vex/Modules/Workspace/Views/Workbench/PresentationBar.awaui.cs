using System;
using System.ComponentModel;
using AwAUI;
using AwAUI.UI;
using StreamMark.AwAUI.Extensions;
using StreamMark.Mermaid;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class PresentationBar
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    private readonly Ref<Element> _deck = new();
    private readonly ScrollController _scroll = new();
    private readonly State<bool> _outline = new(true);
    private readonly State<bool> _map = new(false);
    private readonly State<double> _scale = new(150);
    private readonly DocumentMarkdownPipeline _pipeline = new();
    private static readonly Func<object?, object> SlideKey = value => ((PresentationSlide)value!).Index;
    private Func<object?, Node>? _template;

    protected override void OnMount()
    {
        _template = RenderSlide;
        _pipeline.MenuTextResolver = command => MarkdownMenuText.Resolve(Vm, command);
        _pipeline.Configure(Vm.Writing.Markdown);
        _pipeline.Update(Vm.FilePath);
        Vm.PropertyChanged += OnChanged;
        Root?.RequestAfterLayout(FocusDeck);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        Vm.PropertyChanged -= OnChanged;
        _pipeline.Dispose();
    }

    private void FocusDeck() => _deck.Current?.Focus();

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(WorkbenchViewModel.PresentationIndex) || !Vm.IsPresenting) return;
        _map.Value = false;
        if (_outline.Peek())
        {
            var height = _deck.Current?.BoundingRect.Height ?? 0;
            _scroll.JumpTo(0, Math.Max(0, Vm.PresentationIndex * 44 - height / 2));
        }
        Invalidate();
    }

    private Node RenderSlide(object? value) => new SlideEntry { Vm = Vm, Slide = (PresentationSlide)value! };
    private PresentationSlide? Slide => Vm.PresentationIndex >= 0 && Vm.PresentationIndex < Vm.Slides.Length
        ? Vm.Slides[Vm.PresentationIndex] : null;

    private string T(string key) => Vm.T(key);
    private void Close() => Vm.ExitPresentation();
    private void ToggleOutline() => _outline.Value = !_outline.Peek();
    private void ShowContent() => _map.Value = false;
    private void ShowMap() => _map.Value = true;
    private void SetZoom(double value) => _scale.Value = Math.Clamp(value, 100, 250);
    private void ResetZoom() => SetZoom(150);
    private void OnMarkdownReady(AwA.Arc.Markdown markdown)
    {
        if (markdown.View is { } view)
            view.Theme = Vm.TypographyService.ReadingTheme(Vm.TypographyKey, Vm.ThemeService.IsDark);
    }

    private string Progress() => FormattableString.Invariant($"width:{100d * (Vm.PresentationIndex + 1) / Math.Max(1, Vm.PresentationSections.Count)}%;");
    private string TitleSize() => FormattableString.Invariant($"font-size:{_scale.Value * 0.30}px;");
}
