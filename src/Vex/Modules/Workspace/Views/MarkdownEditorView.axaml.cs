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

/// <summary>
/// 源码编辑器宿主视图：AvaloniaEdit 宿主、语法着色、自动配对、动作与查找全部由
/// 库控件提供；应用菜单通过 AXAML 命令绑定到 ViewModel。
/// </summary>
public partial class MarkdownEditorView : UserControl
{
    private ShellWindowLayoutViewModel? _layout;
    private bool _caretTrackingAttached;
    public MarkdownEditorView()
    {
        InitializeComponent();
        // 原 ViewModelLocator 反射装配改为构造自取容器单例。
        DataContext = App.Services.GetRequiredService<MarkdownEditorViewModel>();
        // 源码编辑器粘贴网页转 Markdown：库控件默认不传 converter（原为死接线），宿主 DI 解析后注入。
        MarkdownEditor.ConfigureHtmlPaste(App.Services.GetRequiredService<IMarkdownHtmlPasteConverter>());
        MarkdownEditor.Editor.FontFamily = Vex.Core.Services.VexFonts.Code;
        // 原型 .source-scroll textarea:focus-visible 是 outline-offset:-2 的内环（盒内 2px、无圆角），
        // 与别处外环相反；键盘焦点落在 TextArea（TextEditor 本身不可聚焦），故挂在 TextArea 上。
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
        // 控件正文变化统一由 ViewModel 回抛，文档载入期间的回抛会在 ViewModel 里被抑制。
        MarkdownEditor.MarkdownChanged += (_, _) => ViewModel?.PublishTextChanged();
        MarkdownEditor.SearchResultProduced += (_, result) =>
            EventBus.Default.Publish(
                new EditorSearchResultCommand(result.Message, result.CurrentIndex, result.TotalCount));
        MarkdownEditor.Navigated += (_, caret) =>
            ViewModel?.PublishSelectionChanged(caret.Line, caret.Column, caret.LineCount);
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
