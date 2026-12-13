using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vex.Core.Models;

using CodeWF.Avalonia.Markdown.Mermaid;
using CodeWF.Avalonia.Markdown.Core.Blocks;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Shell.Views;

public partial class ShellEditorOptionsView : UserControl
{
    private Popup? _formatOverflowPopup;

    public ShellEditorOptionsView()
    {
        InitializeComponent();
        
        
        
        
        
        
        
        FormattingToolbar.LayoutUpdated += (_, _) => QueueOverflowHeal();
        SizeChanged += (_, _) => QueueOverflowHeal();
        var overflowHealTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        overflowHealTimer.Tick += (_, _) => QueueOverflowHeal();
        overflowHealTimer.Start();
        FormattingToolbar.KeyDown += OnOverflowKeyDown;
        FormattingToolbar.AddHandler(KeyDownEvent, OnToolbarNavigationKeyDown, RoutingStrategies.Bubble);
        FormattingToolbar.AddHandler(Button.ClickEvent, OnOverflowActionClick);
        foreach (var button in new[] { SpanFontSize, SpanForeground, SpanBackground })
            button.Flyout!.Closed += (_, _) => { if (_formatOverflowPopup is { } popup) popup.IsOpen = false; };
        FormattingToolbar.TemplateApplied += (_, e) =>
        {
            if (e.NameScope.Find<Popup>("FormatOverflowPopup") is not { } popup) return;
            _formatOverflowPopup = popup;
            if (e.NameScope.Find<ToggleButton>("button") is { } toggle)
                toggle.PropertyChanged += (_, change) =>
                {
                    if (change.Property == IsVisibleProperty && !toggle.IsVisible)
                        popup.SetCurrentValue(Popup.IsOpenProperty, false);
                };
            popup.Opened += (_, _) =>
            {
                if (TopLevel.GetTopLevel(this) is not { } window
                    || popup.Child?.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault() is not { } scroll) return;
                var bottom = this.TranslatePoint(new Avalonia.Point(0, Bounds.Height), window)?.Y ?? 0;
                scroll.MaxHeight = Math.Max(32, window.ClientSize.Height - bottom - 30);
                if (scroll.Content is FormattingOverflowPanel panel)
                    panel.Children.FirstOrDefault(c => c is Button or ComboBox && c.IsVisible && c.IsEnabled)?.Focus();
            };
            popup.KeyDown += OnOverflowKeyDown;
            popup.Child?.AddHandler(KeyDownEvent, OnToolbarNavigationKeyDown, RoutingStrategies.Bubble);
        };
        
        Loaded += (_, _) =>
        {
            _galleryThemeHost?.PropertyChanged -= OnGalleryThemeChanged;
            _galleryThemeHost = Application.Current;
            if (_galleryThemeHost is not null) _galleryThemeHost.PropertyChanged += OnGalleryThemeChanged;
            _ = PreloadGallerySourcesAsync();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_galleryThemeHost is not null) _galleryThemeHost.PropertyChanged -= OnGalleryThemeChanged;
            _galleryThemeHost = null;
        };
        FormatMermaidGallery.Flyout!.Opened += (_, _) => ApplyGallerySources();
        FormatMermaidGallery.Flyout!.Closed += (_, _) => {  };
        
        
        if (FormatMermaidGallery.Flyout is Flyout { Content: Control galleryRoot })
            galleryRoot.AddHandler(Button.ClickEvent, OnGalleryCardClick);
        
        
        Loaded += (_, _) =>
        {
            if (FormatHeading is not ComboBox combo || DataContext is not MainWindowViewModel vm) return;
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedItem is Avalonia.Controls.ComboBoxItem { Tag: Vex.Core.Messaging.EditorActionKind kind })
                {
                    vm.EditorActions.InsertAction(kind);
                    combo.SelectedIndex = 0;
                }
            };
        };
    }


        private static readonly Dictionary<string, (string CacheKey, Avalonia.Svg.Skia.SvgSource Source)> GallerySources = new(StringComparer.Ordinal);
    private Application? _galleryThemeHost;

    private static readonly string[] GalleryKeys =
    [
        "flowchart", "sequence", "state", "journey", "gantt", "timeline", "git", "kanban",
        "class", "er", "requirement", WorkbenchLayoutKeys.ViewMindMap, "block", "c4", "architecture", "packet",
        "pie", "quadrant", "xy", "sankey", "radar", "treemap", "venn", "treeview",
        "swimlane", "usecase", "zenuml", "agentflow", "ishikawa", "wardley", "cynefin", "eventmodeling", "grid",
    ];

        private async System.Threading.Tasks.Task PreloadGallerySourcesAsync()
    {
        
        
        foreach (var key in GalleryKeys)
        {
            var current = GetGallerySource(key);
            if (current is { } ready && GallerySources.TryGetValue(key, out var cached) && cached.CacheKey == ready.CacheKey) continue;
            try
            {
                var source = MarkdownTemplates.GetDiagramSource(key);
                if (source is null) continue;
                var options = MermaidBlockRenderer.GetRenderOptions(source);
                var cacheKey = MermaidBlockRenderer.CreateCacheKey(source, options);
                var svgSource = await MermaidBlockRenderer.ResolveSvgSourceAsync(cacheKey, source, options);
                if (svgSource is not null && GetGallerySource(key) is { } latest && latest.CacheKey == cacheKey)
                    GallerySources[key] = (cacheKey, svgSource);
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[ShellEditorOptionsView.axaml] {ex}", ex);
                
            }
        }
        
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (FormatMermaidGallery.Flyout?.IsOpen == true) ApplyGallerySources();
        });
    }

    private void OnGalleryThemeChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property.Name != "ActualThemeVariant") return;
        _ = PreloadGallerySourcesAsync();
        if (FormatMermaidGallery.Flyout?.IsOpen == true)
            Avalonia.Threading.Dispatcher.UIThread.Post(ApplyGallerySources);
    }

    private static (string Source, string CacheKey)? GetGallerySource(string key)
    {
        var source = MarkdownTemplates.GetDiagramSource(key);
        if (source is null) return null;
        var options = MermaidBlockRenderer.GetRenderOptions(source);
        return (source, MermaidBlockRenderer.CreateCacheKey(source, options));
    }

        private void ApplyGallerySources()
    {
        if (FormatMermaidGallery.Flyout is not Flyout { Content: Visual root }) return;
        foreach (var card in root.GetVisualDescendants().OfType<Button>())
        {
            if (card.CommandParameter is not string key) continue;
            var image = card.GetVisualDescendants().OfType<Image>().FirstOrDefault();
            if (image is null) continue;
            var current = GetGallerySource(key);
            image.Source = current is { } latest
                && GallerySources.TryGetValue(key, out var cached)
                && cached.CacheKey == latest.CacheKey
                ? new Avalonia.Svg.Skia.SvgImage { Source = cached.Source }
                : null;
        }
    }

        private void OnGalleryTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (FormatMermaidGallery?.Flyout?.IsOpen != true) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(ApplyGallerySources);
    }

        private void OnGalleryCardClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button card && card.Classes.Contains("dg-card"))
            Avalonia.Threading.Dispatcher.UIThread.Post(() => FormatMermaidGallery.Flyout?.Hide());
    }

        private bool _overflowHealQueued;

    private void QueueOverflowHeal()
    {
        if (_overflowHealQueued || !FormattingToolbar.Classes.Contains(":overflow")) return;
        _overflowHealQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _overflowHealQueued = false;
            HealIfParked();
        }, DispatcherPriority.Background);
    }

    private void HealIfParked()
    {
        if (!FormattingToolbar.Classes.Contains(":overflow")) return;
        if (Bounds.Width < 848) return;
        var parked = FormattingToolbar.GetVisualDescendants()
            .OfType<Button>()
            .Any(button => button.Classes.Contains("wb-format") && button.IsVisible && !button.IsAttachedToVisualTree());
        if (!parked) return;

        
        
        foreach (var panel in FormattingToolbar.GetVisualDescendants()
                     .Where(control => control.GetType().Name == "ToolBarPanel")
                     .OfType<Layoutable>())
        {
            panel.InvalidateMeasure();
            panel.Measure(new Size(Bounds.Width, double.PositiveInfinity));
        }
        FormattingToolbar.InvalidateMeasure();
    }

    private void OnToolbarNavigationKeyDown(object? sender, RoutedEventArgs e)
    {
        if (e is not KeyEventArgs args || args.Key is not (Key.Left or Key.Right or Key.Home or Key.End)) return;
        if (args.Source is ComboBox { IsDropDownOpen: true }) return;
        var overflow = _formatOverflowPopup?.IsOpen == true && sender is not Ursa.Controls.ToolBar;
        Control[] commands = overflow
            ? _formatOverflowPopup?.Child?.GetVisualDescendants().OfType<Control>()
                .Where(control => control is Button or ComboBox && control.Focusable && control.IsEffectivelyVisible)
                .OrderBy(control => control.Bounds.Top).ThenBy(control => control.Bounds.Left).ToArray() ?? []
            : FormattingToolbar.GetVisualDescendants().OfType<Control>()
                .Where(control => control is Button or ComboBox && control.Focusable && control.IsEffectivelyVisible)
                .OrderBy(control => control.Bounds.Top).ThenBy(control => control.Bounds.Left).ToArray();
        if (commands.Length == 0) return;
        var current = Array.IndexOf(commands, TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control);
        if (current < 0) return;
        var next = args.Key == Key.Home ? 0 : args.Key == Key.End ? commands.Length - 1
            : (current + (args.Key == Key.Left ? -1 : 1) + commands.Length) % commands.Length;
        commands[next].Focus();
        args.Handled = true;
    }

    private void OnOverflowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _formatOverflowPopup?.IsOpen != true) return;
        _formatOverflowPopup.IsOpen = false;
        FormattingToolbar.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault(b => b.Name == "button")?.Focus();
        e.Handled = true;
    }

    private void OnOverflowActionClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button { Flyout: null } button && button.Classes.Contains("wb-format")
            && _formatOverflowPopup is { IsOpen: true } popup)
            popup.IsOpen = false;
    }

}
