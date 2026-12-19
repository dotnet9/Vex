using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Toolkit.EventBus;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Services;
using Vex.Core.Messaging;
using Vex.Modules.Workspace.ViewModels;
using Vex.Modules.Shell.ViewModels;

using Microsoft.Extensions.DependencyInjection;
namespace Vex.Modules.Workspace.Views;

public partial class MarkdownEditorView : UserControl
{
    private ShellWindowLayoutViewModel? _layout;
    private bool _caretTrackingAttached;
    public MarkdownEditorView()
    {
        InitializeComponent();
        
        DataContext = App.Services.GetRequiredService<MarkdownEditorViewModel>();
        
        MarkdownEditor.ConfigureHtmlPaste(App.Services.GetRequiredService<IMarkdownHtmlPasteConverter>());
        MarkdownEditor.Editor.FontFamily = Vex.Core.Services.VexFonts.Code;
        
        
        MarkdownEditor.Editor.TextArea.FocusAdorner = new Avalonia.Controls.Templates.FuncTemplate<Control>(() =>
            new Vex.Modules.Shell.Views.FocusRingBorder { Margin = new Avalonia.Thickness(2), BorderThickness = new Avalonia.Thickness(2), IsHitTestVisible = false });
        DataContextChanged += (_, _) => AttachViewModel();
        AttachedToVisualTree += (_, _) => AttachViewModel();
        DetachedFromVisualTree += (_, _) =>
        {
            DetachCaretTracking();
            ViewModel?.DetachEditor(MarkdownEditor);
            if (_layout is not null) _layout.PropertyChanged -= LayoutChanged;
            _layout = null;
        };
        
        MarkdownEditor.MarkdownChanged += (_, _) => ViewModel?.PublishTextChanged();
        MarkdownEditor.SearchResultProduced += (_, result) =>
            EventBus.Default.Publish(
                new EditorSearchResultCommand(result.Message, result.CurrentIndex, result.TotalCount));
        MarkdownEditor.Navigated += (_, caret) =>
            ViewModel?.PublishSelectionChanged(caret.Line, caret.Column, caret.LineCount);
        MarkdownEditor.LinkActivated += url =>
            _ = App.Services.GetRequiredService<Vex.Modules.Workspace.Services.MarkdownLinkService>().OpenAsync(url);
        EventBus.Default.Subscribe<MarkdownDocumentSwitchedCommand>(OnDocumentSwitched);
    }

    private void OnDocumentSwitched(MarkdownDocumentSwitchedCommand command)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var editor = MarkdownEditor.Editor;
            if (editor.Document is null) return;
            editor.CaretOffset = 0;
            editor.TextArea.Caret.BringCaretToView();
            var scroll = editor.FindAncestorOfType<ScrollViewer>(true);
            if (scroll is not null) scroll.Offset = new Avalonia.Vector(scroll.Offset.X, 0);
        }, DispatcherPriority.Loaded);
    }

    private MarkdownEditorViewModel? ViewModel => DataContext as MarkdownEditorViewModel;

    private void AttachViewModel()
    {
        var viewModel = ViewModel;
        if (viewModel is null)
        {
            return;
        }

        viewModel.AttachEditor(MarkdownEditor);
        var layout = (this.FindAncestorOfType<Window>()?.DataContext as MainWindowViewModel)?.Layout;
        if (!ReferenceEquals(layout, _layout))
        {
            if (_layout is not null) _layout.PropertyChanged -= LayoutChanged;
            _layout = layout;
            if (_layout is not null) _layout.PropertyChanged += LayoutChanged;
        }
        MarkdownEditor.Editor.Options.AllowScrollBelowDocument = _layout?.IsTypewriterMode == true;
        AttachCaretTracking();
    }

    private void AttachCaretTracking()
    {
        if (_caretTrackingAttached) return;
        MarkdownEditor.Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        _caretTrackingAttached = true;
    }

    private void DetachCaretTracking()
    {
        if (!_caretTrackingAttached) return;
        MarkdownEditor.Editor.TextArea.Caret.PositionChanged -= OnCaretPositionChanged;
        _caretTrackingAttached = false;
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e) =>
        CenterCaret();

    private void LayoutChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ShellWindowLayoutViewModel.IsTypewriterMode)) return;
        MarkdownEditor.Editor.Options.AllowScrollBelowDocument = _layout?.IsTypewriterMode == true;
        CenterCaret();
    }

    private void CenterCaret()
    {
        if (_layout?.IsTypewriterMode != true || !IsEffectivelyVisible) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_layout?.IsTypewriterMode != true || !IsEffectivelyVisible) return;
            var editor = MarkdownEditor.Editor;
            editor.UpdateLayout();
            editor.TextArea.TextView.EnsureVisualLines();
            var caret = editor.TextArea.Caret.CalculateCaretRectangle();
            if (editor.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault() is { } scroll)
                scroll.Offset = new Avalonia.Vector(
                    scroll.Offset.X,
                    TypewriterScroll.GetTargetOffset(caret.Center.Y, scroll.Viewport.Height));
        }, DispatcherPriority.Background);
    }

}
