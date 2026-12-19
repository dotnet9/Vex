using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CodeWF.Toolkit.EventBus;
using Microsoft.Extensions.DependencyInjection;
using Vex.Core.Messaging;
using CodeWF.Avalonia.Markdown.Editor.Controls;
using CodeWF.Avalonia.Markdown.Editor.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Workspace.Views;

public partial class MarkdownInstantView
{
        private string LossCategoryResourceKey(string category) => category switch
    {
        Vex.Modules.Workspace.Services.MarkdownPasteLossSummarizer.CategoryStyles => VexL.PasteLossStyles,
        Vex.Modules.Workspace.Services.MarkdownPasteLossSummarizer.CategoryMetadata => VexL.PasteLossMetadata,
        Vex.Modules.Workspace.Services.MarkdownPasteLossSummarizer.CategoryImage => VexL.PasteLossImage,
        Vex.Modules.Workspace.Services.MarkdownPasteLossSummarizer.CategoryUnknown => VexL.PasteLossUnknown,
        _ => VexL.PasteLossOther,
    };
}

public sealed partial class MarkdownInstantView : UserControl
{
    public MarkdownLiveEditorView Editor => InstantEditor;
    public Vex.Modules.Workspace.ViewModels.MarkdownElementMenuViewModel MenuActions { get; } = new();
    private ShellWorkbenchViewModel? _workbench;
    private ShellWindowLayoutViewModel? _layout;

    public MarkdownInstantView()
    {
        InitializeComponent();
        
        
        
        
        
        this.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.Source is Avalonia.Visual source
                && source.GetVisualAncestors().OfType<MarkdownLiveEditorView>().Any()) return;
            if (e.GetPosition(Editor).Y <= Editor.Bounds.Height) return;
            Editor.FocusLastParagraph();
        }, RoutingStrategies.Tunnel);
        
        Editor.AsyncParseStarted += (_, e) =>
        {
            var text = this.FindControl<TextBlock>("InstantLoadText");
            if (text is not null)
            {
                text.Text = string.Format(
                    Vex.Core.Models.WorkbenchText.Get("LoadingLargeDocument"),
                    e.Length / 1024);
            }
            var indicator = this.FindControl<Border>("InstantLoadIndicator");
            if (indicator is not null) indicator.IsVisible = true;
        };
        Editor.AsyncParseFinished += (_, _) =>
        {
            var indicator = this.FindControl<Border>("InstantLoadIndicator");
            if (indicator is not null) indicator.IsVisible = false;
        };
        Editor.LinkActivated += (_, args) =>
        {
            args.Cancel = true;
            _ = App.Services.GetRequiredService<Vex.Modules.Workspace.Services.MarkdownLinkService>()
                .OpenAsync(args.Url, args.RequiresConfirmation);
        };
        
        
        var htmlPasteConverter = App.Services.GetService<IMarkdownHtmlPasteConverter>();
        if (htmlPasteConverter is not null)
        {
            var localizer = App.Services.GetRequiredService<Vex.Core.Services.IAppLocalizer>();
            Editor.HtmlPasteConverter = htmlPasteConverter;
            Editor.HtmlPasteCompleted += (_, e) =>
            {
                if (e.IssueCount <= 0) return;
                var summary = Vex.Modules.Workspace.Services.MarkdownPasteLossSummarizer.Summarize(e.Issues);
                var detail = string.Join("、", summary.Select(pair =>
                    $"{localizer.Get(LossCategoryResourceKey(pair.Category))}×{pair.Count}"));
                App.Services.GetRequiredService<IShellToastPublisher>()
                    .Publish(localizer.Format(VexL.PasteConvertedWithLossDetail, e.IssueCount, detail),
                        Avalonia.Controls.Notifications.NotificationType.Information);
            };
        }
        AttachedToVisualTree += (_, _) => EventBus.Default.Subscribe(this);
        DetachedFromVisualTree += (_, _) => EventBus.Default.Unsubscribe(this);
        SizeChanged += (_, _) => UpdatePadding();
        Editor.SelectionChanged += (_, _) => CenterCaret();
        
        
        
        PropertyChanged += (_, e) =>
        {
            if (e.Property != IsVisibleProperty) return;
            if (!IsVisible) { CloseElementMenu(); return; }
            Dispatcher.UIThread.Post(() =>
            {
                if (IsVisible && this.IsAttachedToVisualTree()) Editor.FocusBlankIfBlank();
            }, DispatcherPriority.Background);
        };
        DataContextChanged += (_, _) => Attach();
        AttachedToVisualTree += (_, _) => Attach();
        DetachedFromVisualTree += (_, _) =>
        {
            _workbench?.DetachLiveEditor(Editor); _workbench = null;
            if (_layout is not null) _layout.PropertyChanged -= LayoutChanged;
            _layout = null;
        };
    }

    private void CloseElementMenu()
    {
        if (Editor.ContextMenu is { IsOpen: true } menu) menu.Close();
    }

    [EventHandler]
    public void NavigateTo(NavigateToLineCommand command)
    {
        if (_workbench?.IsInstantEditing == true) Editor.NavigateToSourceLine(command.Line);
    }

    [EventHandler]
    public void OnDocumentSwitched(MarkdownDocumentSwitchedCommand command)
    {
        CloseElementMenu();
        Dispatcher.UIThread.Post(() =>
        {
            var scroll = Editor?.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (scroll is not null) scroll.Offset = new Avalonia.Vector(scroll.Offset.X, 0);
        }, DispatcherPriority.Loaded);
    }
    private void Attach()
    {
        var layout = (DataContext as MainWindowViewModel)?.Layout;
        if (!ReferenceEquals(layout, _layout))
        {
            if (_layout is not null) _layout.PropertyChanged -= LayoutChanged;
            _layout = layout;
            if (layout is not null) layout.PropertyChanged += LayoutChanged;
            UpdatePadding();
        }
        var workbench = (DataContext as MainWindowViewModel)?.Workbench;
        if (ReferenceEquals(workbench, _workbench)) return;
        _workbench?.DetachLiveEditor(Editor);
        _workbench = workbench;
        workbench?.AttachLiveEditor(Editor);
    }

    private void LayoutChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ShellWindowLayoutViewModel.IsTypewriterMode)) return;
        UpdatePadding(); CenterCaret();
    }

    private void UpdatePadding()
    {
        var width = TopLevel.GetTopLevel(this)?.ClientSize.Width ?? 1280;
        var combined = _workbench?.IsCombined == true;
        
        var padding = combined ? Math.Clamp(Editor.Bounds.Width * .07, 14, 30) : width <= 850 ? 28 : Math.Clamp((width + 48) * .06, 28, 88);
        Editor.DocumentPadding = new Thickness(padding, combined ? 22 : width <= 850 ? 28 : 36,
            padding, _layout?.IsTypewriterMode == true ? Math.Max(80, Editor.Bounds.Height / 2) : combined ? 56 : width <= 850 ? 28 : 80);
    }

    private void CenterCaret()
    {
        if (_layout?.IsTypewriterMode != true || !IsEffectivelyVisible) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_layout?.IsTypewriterMode != true || !IsEffectivelyVisible) return;
            var box = Editor.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.IsEffectivelyVisible);
            var presenter = box?.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
            var scroll = Editor.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (presenter is null || scroll is null) return;
            var caret = presenter.TextLayout.HitTestTextPosition(box!.CaretIndex);
            if (presenter.TranslatePoint(caret.Center, scroll) is not { } point) return;
            scroll.Offset = new Vector(
                scroll.Offset.X,
                TypewriterScroll.GetTargetOffset(scroll.Offset.Y + point.Y, scroll.Viewport.Height));
        }, DispatcherPriority.Background);
    }
}
