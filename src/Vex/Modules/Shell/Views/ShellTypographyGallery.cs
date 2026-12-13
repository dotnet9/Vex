using CodeWF.Avalonia.Controls.Helpers;
using System.ComponentModel;
using System.Reactive.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Themes;
using CodeWF.Avalonia.Controls.Controls;
using CodeWF.Toolkit.Lang;
using Vex.Controls;
using Vex.Core.Models;
using Vex.Modules.Shell.ViewModels;
using static Vex.Modules.Shell.Views.DesignSelectionControls;

namespace Vex.Modules.Shell.Views;

public sealed class ShellTypographyGallery : UserControl
{
    private MainWindowViewModel? _vm;
    private readonly Grid _cards = new() { Classes = { "typography-cards" }, ColumnDefinitions = new("*,*,*,*"), RowSpacing = 8, ColumnSpacing = 8 };
    private readonly Dictionary<TypographyOption, (Button Button, Border Ring, Border Badge, TextBlock BadgeText)> _items = [];
    private readonly Dictionary<string, Button> _densityPills = [];
    private TopLevel? _window;
    private ScrollViewer? _scroll;
    private bool _typographyDialogBusy;

    public ShellTypographyGallery()
    {
        ClipToBounds = false;
        UseLayoutRounding = false;
        DataContextChanged += (_, _) => Attach();
        AttachedToVisualTree += (_, _) => { Attach(); _window = TopLevel.GetTopLevel(this); if (_window is not null) _window.SizeChanged += WindowSizeChanged; Resize(); };
        DetachedFromVisualTree += (_, _) => { if (_vm is not null) { _vm.Appearance.PropertyChanged -= Changed; _vm.Workbench.PropertyChanged -= WorkbenchChanged; } I18nManager.Instance.CultureChanged -= CultureChanged; if (_window is not null) _window.SizeChanged -= WindowSizeChanged; _vm = null; _window = null; };
        _cards.Bind(Grid.RowSpacingProperty, this.GetResourceObservable("VexUiGap8"));
        _cards.Bind(Grid.ColumnSpacingProperty, this.GetResourceObservable("VexUiGap8"));
        Navigation(_cards, () => 4);
    }

    
    
    private void WindowSizeChanged(object? sender, SizeChangedEventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(Resize);

    private void Attach()
    {
        var vm = DataContext as MainWindowViewModel;
        if (ReferenceEquals(vm, _vm)) return;
        if (_vm is not null) { _vm.Appearance.PropertyChanged -= Changed; _vm.Workbench.PropertyChanged -= WorkbenchChanged; }
        I18nManager.Instance.CultureChanged -= CultureChanged;
        _vm = vm;
        if (vm is null) return;
        vm.Appearance.PropertyChanged += Changed; vm.Workbench.PropertyChanged += WorkbenchChanged; I18nManager.Instance.CultureChanged += CultureChanged; Build();
    }

    private void WorkbenchChanged(object? sender, PropertyChangedEventArgs e)
    { if (e.PropertyName == nameof(ShellWorkbenchViewModel.ShowTypography) && _vm?.Workbench.ShowTypography == true) Resize(); }

    private void CultureChanged(object? sender, EventArgs e)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_vm is not null) Build(); });
            return;
        }
        Build();
    }

    private void Resize()
    {
        
        
        var host = this.GetVisualParent();
        
        var hostWidth = host is { Bounds.Width: > 0 } ? host.Bounds.Width : _window?.ClientSize.Width ?? 1280;
        var hostHeight = host is { Bounds.Height: > 0 } ? host.Bounds.Height : _window?.ClientSize.Height ?? 820;
        Width = Math.Min(720, hostWidth - 16);
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        var anchor = (_window as MainWindow)?.WorkspaceViews.ActiveTypographyTrigger;
        
        var corner = anchor is not null && host is not null
            ? anchor.TranslatePoint(new Point(anchor.Bounds.Width, anchor.Bounds.Height + 8), host)
            : null;
        var left = corner is null ? 12 : Math.Max(8, Math.Min(hostWidth - Width - 8, corner.Value.X - Width));
        var top = corner is null ? 126 : Math.Max(8, corner.Value.Y);
        Margin = new Thickness(left, top, 0, 0);
        Height = Math.Max(140, Math.Min(680, hostHeight - top - 12));
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm is null) return;
        
        
        if (e.PropertyName == nameof(ShellAppearanceViewModel.TypographyOptions)) { Build(); return; }
        if (e.PropertyName is nameof(ShellAppearanceViewModel.MarkdownDensity) or null or "")
            foreach (var (key, pill) in _densityPills) PaintDensity(pill, key == _vm.Appearance.MarkdownDensity);
        foreach (var (option, item) in _items)
        {
            var selected = option == _vm.Appearance.SelectedTypography;
            item.Ring.IsVisible = selected;
            item.Button.Classes.Set("typography-card-on", selected);
            var badgeText = selected ? "✓ " + Text("ChoiceCurrent") : option.IsRecommended ? Text("ChoiceRecommended") : "";
            item.BadgeText.Text = badgeText; item.Badge.IsVisible = badgeText.Length > 0;
        }
    }

    private static void PaintDensity(Button pill, bool on) => SegmentedPanel.SetIsActive(pill, on);

        private void ScheduleCollapse() => Avalonia.Threading.DispatcherTimer.RunOnce(() =>
    {
        if (_vm is { Workbench.ShowTypography: true } && !_typographyDialogBusy) _vm.Workbench.ShowTypography = false;
    }, TimeSpan.FromMilliseconds(650));

    private void Build()
    {
        if (_vm is null) return;
        
        if (_scroll is not null) _scroll.Content = null;
        
        if (_cards.Parent is Panel oldBody) oldBody.Children.Remove(_cards);
        _items.Clear(); _densityPills.Clear(); _cards.Children.Clear(); _cards.RowDefinitions.Clear();

        
        
        
        var segments = new SegmentedPanel { FillItems = true };
        segments.Bind(SegmentedPanel.SpacingProperty, this.GetResourceObservable("VexUiGap6"));
        foreach (var (key, labelKey) in new[] { ("compact", "DensityCompact"), ("normal", "DensityNormal"), ("relaxed", "DensityRelaxed") })
        {
            var pill = new Button { Classes = { "density-pill", "render-density-pill" }, Content = Text(labelKey), HorizontalContentAlignment = HorizontalAlignment.Center };
            Avalonia.Automation.AutomationProperties.SetName(pill, Text(labelKey));
            var captured = key;
            pill.Click += (_, _) => _vm.Appearance.MarkdownDensity = captured;
            _densityPills[key] = pill; segments.Children.Add(pill);
        }
        var track = new Border { Classes = { "segmented-track", "density-options" }, Child = segments, Margin = new Thickness(0, 9, 0, 0), Width = 320, MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        Avalonia.Automation.AutomationProperties.SetName(track, Text("RenderDensityTitle"));
        var densityFrame = new Border { Classes = { "typography-density" }, Child = track, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2, 2, 2, 10) };
        Resource(densityFrame, Border.BorderBrushProperty, this, "VexPanelBorderBrush");

        foreach (var option in _vm.Appearance.TypographyOptions)
        {
            var index = _cards.Children.Count;
            if (index % 4 == 0) _cards.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var card = BuildCard(option);
            Grid.SetRow(card, index / 4); Grid.SetColumn(card, index % 4);
            _cards.Children.Add(card);
        }

        
        var body = new StackPanel();
        body.Bind(StackPanel.SpacingProperty, this.GetResourceObservable("VexUiGap8"));
        body.Children.Add(_cards);
        body.Children.Add(BuildAddCard());

        
        _scroll = new ScrollViewer { Classes = { "typography-grid" }, Content = body, Padding = new Thickness(2, 2, 14, 2), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalAlignment = VerticalAlignment.Stretch };
        var layout = new Grid { RowDefinitions = new("Auto,*") };
        layout.Children.Add(densityFrame); Grid.SetRow(_scroll, 1); layout.Children.Add(_scroll);
        
        
        var border = new Border { Classes = { "wb-popover" }, Child = layout, Padding = new Thickness(14) };
        border.Bind(Border.PaddingProperty, this.GetResourceObservable("VexUiPanelPadding"));
        Content = border;
        Resize(); Changed(null, new(""));
    }

        private Control BuildCard(TypographyOption option)
    {
        var name = Text(option.NameKey);
        var purpose = Text(option.PurposeKey);
        var quote = Text("AboutShortSlogan");
        var preview = new TypographyCardPreview(option.Key, name, purpose, quote);
        
        var paper = new Border { Child = preview, ClipToBounds = true, BorderThickness = new Thickness(0, 1, 0, 0) };
        paper.Bind(Border.CornerRadiusProperty, CardRadius());
        Resource(paper, Border.BackgroundProperty, this, "VexDocumentPaperBrush");
        Resource(paper, Border.BorderBrushProperty, this, "VexPanelBorderBrush");
        
        var badgeText = new TextBlock
        {
            FontSize = 10, LineHeight = 10, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White,
            FontFamily = new FontFamily("Segoe UI Symbol, Microsoft YaHei UI")
        };
        var badge = new Border
        {
            Child = badgeText,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 6, 0), Padding = new Thickness(4, 2),
            IsHitTestVisible = false
        };
        badge.Bind(Border.CornerRadiusProperty, this.GetResourceObservable("VexDensityCornerRadiusXs"));
        Resource(badge, Border.BackgroundProperty, this, "VexAccentBrush");
        
        var ring = new Border { BorderThickness = new Thickness(1), IsHitTestVisible = false };
        ring.Bind(Border.CornerRadiusProperty, CardRadius(-1));
        Resource(ring, Border.BorderBrushProperty, this, "VexAccentBrush");
        var content = new Panel { Children = { paper, ring, badge } };
        
        var button = Button("", () => { _vm!.Appearance.SelectedTypography = option; ScheduleCollapse(); });
        button.Name = "Typography_" + option.Key;
        button.Content = content; button.Padding = default; button.FontSize = 10; button.FontWeight = FontWeight.Normal;
        button.MinHeight = 0;
        button.ClipToBounds = true;
        button.VerticalAlignment = VerticalAlignment.Stretch; button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch; button.VerticalContentAlignment = VerticalAlignment.Stretch;
        
        button.BorderThickness = new Thickness(1);
        button.Classes.Add("typography-card");
        Resource(button, TemplatedControl.CornerRadiusProperty, this, "VexDensityCornerRadiusMd");
        Resource(button, TemplatedControl.BackgroundProperty, this, "VexDocumentPaperBrush");
        _items[option] = (button, ring, badge, badgeText);
        ring.IsVisible = option == _vm!.Appearance.SelectedTypography;
        button.Classes.Set("typography-card-on", ring.IsVisible);
        if (option.Key?.StartsWith("user:", StringComparison.Ordinal) == true)
        {
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 8, 0), IsVisible = false };
            var captured = option.Key!;
            
            var edit = new Button { Classes = { "wb-quiet" }, Width = 22, Height = 22, Padding = default, FontSize = 12, Content = "✎" };
            ToolTipHelper.SetText(edit, Text("EditCustomTypography"));
            edit.Click += (_, _) => OpenTypographyDialog(captured);
            var remove = new Button { Classes = { "wb-quiet" }, Width = 22, Height = 22, Padding = default, FontSize = 12, Content = "×" };
            ToolTipHelper.SetText(remove, Text("DeleteCustomTypography"));
            remove.Click += (_, _) => _vm!.Appearance.RemoveCustomTypography(captured);
            tools.Children.Add(edit);
            tools.Children.Add(remove);
            ((Panel)button.Content!).Children.Add(tools);
            button.PointerEntered += (_, _) => { if (button.Content is Panel p) foreach (var c in p.Children.OfType<StackPanel>()) c.IsVisible = true; };
            button.PointerExited += (_, _) => { if (button.Content is Panel p) foreach (var c in p.Children.OfType<StackPanel>()) c.IsVisible = false; };
        }
        return button;
    }

        private IObservable<object?> CardRadius(double outset = 0) =>
        this.GetResourceObservable("VexDensityCornerRadiusMd").Select(value =>
            value is CornerRadius radius ? new CornerRadius(radius.TopLeft + outset) : (object?)value);

        private Control BuildAddCard()
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        
        
        var plus = new TextBlock { Text = "＋", FontSize = 18, LineHeight = 18, VerticalAlignment = VerticalAlignment.Center };
        var addLabel = new TextBlock { Text = Text("AddCustomTypography"), FontSize = 12, FontWeight = FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(plus);
        stack.Children.Add(addLabel);
        
        var dashRadius = CardRadius().Select(value => (object?)(value is CornerRadius radius ? radius.TopLeft : 8.0));
        var dash = new Avalonia.Controls.Shapes.Rectangle { StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 }, StrokeThickness = 1, IsHitTestVisible = false };
        
        dash.Classes.Add("palette-add-dash");
        dash.Bind(Avalonia.Controls.Shapes.Rectangle.RadiusXProperty, dashRadius);
        dash.Bind(Avalonia.Controls.Shapes.Rectangle.RadiusYProperty, dashRadius);
        Resource(dash, Avalonia.Controls.Shapes.Shape.StrokeProperty, this, "VexPanelBorderBrush");
        var card = Button("", () => OpenTypographyDialog());
        card.Name = "AddCustomTypography";
        card.Content = new Panel { Children = { dash, stack } };
        card.Padding = default; card.MinHeight = 44; card.Height = 44;
        card.MaxHeight = 44;
        card.HorizontalAlignment = HorizontalAlignment.Stretch; card.VerticalAlignment = VerticalAlignment.Top;
        card.HorizontalContentAlignment = HorizontalAlignment.Stretch; card.VerticalContentAlignment = VerticalAlignment.Stretch;
        card.BorderThickness = new Thickness(0);
        Resource(card, TemplatedControl.CornerRadiusProperty, this, "VexDensityCornerRadiusMd");
        card.Classes.Add("palette-add-card");
        return card;
    }

        async void OpenTypographyDialog(string? editingKey = null)
    {
        if (_vm is null) return;
        _typographyDialogBusy = true;
        try
        {
            var existing = editingKey is null ? null : CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(editingKey);
            var model = new ShellTypographyEditModel(editingKey, existing?.Name ?? "");
            if (existing is not null)
            {
                model.AccentLight = existing.LightText;
                model.AccentDark = existing.DarkText;
                model.DecoLight = existing.LightDecoration;
                model.DecoDark = existing.DarkDecoration;
                model.Font = existing.Font;
                model.Leading = existing.Leading;
                model.HeadingDecoration = _vm.Appearance.HeadingDecoration(editingKey!);
            }
            var applied = await Ursa.Controls.OverlayDialog.ShowCustomAsync<bool>(new ShellTypographyEditView(model), model,
                options: new Ursa.Controls.OverlayDialogOptions { CanLightDismiss = true, CanDragMove = false, CanResize = false, IsCloseButtonVisible = false });
            if (!applied || model.Result is not { } result) return;
            _vm.Appearance.RegisterCustomTypography(editingKey ?? "", result.Name, result.AccentLight, result.AccentDark,
                result.DecoLight, result.DecoDark, result.Font, result.Leading, result.HeadingDecoration);
            
        }
        finally { _typographyDialogBusy = false; }
    }
}
