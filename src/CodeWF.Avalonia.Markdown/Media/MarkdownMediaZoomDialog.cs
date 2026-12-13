using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using global::Avalonia.Styling;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.VisualTree;

using CodeWF.Avalonia.Markdown.Rendering;

namespace CodeWF.Avalonia.Markdown.Controls;

internal sealed class MarkdownMediaZoomDialog : Panel
{
        private const double CardAreaRatio = 0.8;

        private static readonly IBrush BackdropBrush = new SolidColorBrush(Color.FromArgb(0x66, 0x00, 0x00, 0x00));

    private readonly Border _backdrop;
    private readonly Border _card;
    private readonly IDisposable? _contentCleanup;
    private readonly List<IDisposable> _themeBindings = [];
    private TopLevel? _topLevel;
    private IDisposable? _overlayBoundsSubscription;
    private bool _closed;

        internal event System.Action? Dismissed;

    private MarkdownMediaZoomDialog(Control content, IDisposable? contentCleanup)
    {
        _contentCleanup = contentCleanup;
        Focusable = true;
        Classes.Add(MarkdownStyleKeys.MediaZoomDialog);

        
        _backdrop = new Border { Background = BackdropBrush };
        _backdrop.Classes.Add(MarkdownStyleKeys.MediaZoomDialogBackdrop);
        _backdrop.PointerReleased += OnBackdropPointerReleased;

        
        _card = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            ClipToBounds = true,
            Child = content
        };
        _card.Classes.Add(MarkdownStyleKeys.MediaZoomDialogContent);

        Children.Add(_backdrop);
        Children.Add(_card);
        KeyDown += OnDialogKeyDown;
        DetachedFromVisualTree += (_, _) => Close();
    }

        public static MarkdownMediaZoomDialog? Show(TopLevel? topLevel, Control content,
        MarkdownViewer? themeSource = null, IDisposable? contentCleanup = null,
        Control? detachWatch = null)
    {
        var overlay = topLevel is null ? null : OverlayLayer.GetOverlayLayer(topLevel);
        if (overlay is null)
        {
            contentCleanup?.Dispose();
            return null;
        }

        var dialog = new MarkdownMediaZoomDialog(content, contentCleanup);
        dialog.BindThemeBrushes(themeSource);
        overlay.Children.Add(dialog);
        dialog.WatchTopLevel(topLevel, overlay);
        if (detachWatch is not null)
        {
            void OnSourceDetached(object? sender, VisualTreeAttachmentEventArgs args) => dialog.Close();
            detachWatch.DetachedFromVisualTree += OnSourceDetached;
            dialog.Dismissed += () => detachWatch.DetachedFromVisualTree -= OnSourceDetached;
        }

        
        dialog.Focus();
        return dialog;
    }

        private void BindThemeBrushes(MarkdownViewer? themeSource)
    {
        if (themeSource is not { } viewer || viewer is not IMarkdownRenderContext context)
        {
            
            _card.Background = ResolveThemeBrush(themeSource, MarkdownStyleKeys.QuoteBackgroundBrushResource, lightFallback: 0xFFFFFFFF, darkFallback: 0xFF1E1E26);
            _card.BorderBrush = ResolveThemeBrush(themeSource, MarkdownStyleKeys.BorderBrushResource, lightFallback: 0xFFDDDDDD, darkFallback: 0xFF3A3A42);
            return;
        }

        
        
        if (viewer.Background is not null)
        {
            _themeBindings.Add(context.BindTheme(_card, Border.BackgroundProperty, MarkdownViewer.BackgroundProperty));
        }
        else
        {
            _card.Background = ResolveThemeBrush(themeSource, MarkdownStyleKeys.QuoteBackgroundBrushResource, lightFallback: 0xFFFFFFFF, darkFallback: 0xFF1E1E26);
        }

        if (viewer.BorderLineBrush is not null)
        {
            _themeBindings.Add(context.BindTheme(_card, Border.BorderBrushProperty, MarkdownViewer.BorderLineBrushProperty));
        }
        else
        {
            _card.BorderBrush = ResolveThemeBrush(themeSource, MarkdownStyleKeys.BorderBrushResource, lightFallback: 0xFFDDDDDD, darkFallback: 0xFF3A3A42);
        }
    }

        private IBrush ResolveThemeBrush(MarkdownViewer? themeSource, string resourceKey, uint lightFallback, uint darkFallback)
    {
        if (themeSource is not null && themeSource.TryFindResource(resourceKey, out var scoped) && scoped is IBrush scopedBrush)
        {
            return scopedBrush;
        }

        if (Application.Current?.TryGetResource(resourceKey, ActualThemeVariant, out var appLevel) == true && appLevel is IBrush appBrush)
        {
            return appBrush;
        }

        var argb = ActualThemeVariant == ThemeVariant.Light ? lightFallback : darkFallback;
        return new SolidColorBrush(argb);
    }

    private void WatchTopLevel(TopLevel? topLevel, OverlayLayer overlay)
    {
        _topLevel = topLevel;
        
        
        _overlayBoundsSubscription = overlay.GetObservable(BoundsProperty).Subscribe(new OverlayBoundsObserver(this));
        
        topLevel?.AddHandler(KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnBackdropPointerReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (args.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        args.Handled = true;
        Close();
    }

    private void OnDialogKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Escape)
        {
            args.Handled = true;
            Close();
        }
    }

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Escape)
        {
            args.Handled = true;
            Close();
        }
    }

        private void UpdateCardSize(Size clientSize)
    {
        _card.MaxWidth = Math.Max(240, clientSize.Width * CardAreaRatio);
        _card.MaxHeight = Math.Max(180, clientSize.Height * CardAreaRatio);
    }

        public void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _topLevel?.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
        _topLevel = null;
        _overlayBoundsSubscription?.Dispose();
        _overlayBoundsSubscription = null;
        foreach (var binding in _themeBindings)
        {
            binding.Dispose();
        }

        _themeBindings.Clear();
        _contentCleanup?.Dispose();
        ((Panel?)Parent)?.Children.Remove(this);
        Dismissed?.Invoke();
    }

        private sealed class OverlayBoundsObserver(MarkdownMediaZoomDialog owner) : IObserver<Rect>
    {
        public void OnCompleted() { }

        public void OnError(Exception error) { }

        public void OnNext(Rect value)
        {
            owner.Width = value.Width;
            owner.Height = value.Height;
            owner.UpdateCardSize(value.Size);
            owner.InvalidateMeasure();
        }
    }
}
