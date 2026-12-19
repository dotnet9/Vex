using CodeWF.Avalonia.Controls.Helpers;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CodeWF.Avalonia.Controls.Controls;
using CodeWF.Avalonia.Markdown.Controls;
using Microsoft.Extensions.DependencyInjection;
using Vex.Controls;
using Vex.Core.Motion;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public sealed class ShellPreferencesOverlayView : UserControl
{
    private readonly ShellPreferencesViewModel _model;
    private readonly IAppLocalizer _localizer;
    private readonly ListBox _navigation = new() { Classes = { "preferences-navigation" }, Padding = new Thickness(10, 18), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
    
    private readonly Button _openDataFolder;
    private readonly TextBlock _openDataFolderLabel;
    
    
    private readonly ScrollViewer _scroll = new() { Name = "PreferencesContent", Padding = new Thickness(20), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden };
    private readonly TextBlock _title = new() { FontSize = 15, LineHeight = 22.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _card;
    private Window? _owner;
    
    private int _mcpTab;
    private readonly (string Id, string Key)[] _categories =
    [ ("general", VexL.PrefGeneral), ("editor", VexL.PrefEditor),
      ("images", VexL.PrefImages), ("links", VexL.PrefLinks), ("appearance", VexL.PrefAppearance), ("export", VexL.Export), ("git", VexL.GitPrefCategory), ("mcp", "MCP") ];

    public ShellPreferencesOverlayView(ShellPreferencesViewModel model, IAppLocalizer localizer, string category)
    {
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        _model = model; _localizer = localizer; DataContext = model;
        BindResource(_scroll, ScrollViewer.PaddingProperty, "VexUiPreferencesContentPadding");
        UseLayoutRounding = false;
        BindResource(this, ForegroundProperty, "VexValueBrush");
        var grid = new Grid { RowDefinitions = new RowDefinitions("36,*") };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Margin = new Thickness(16, 0, 0, 0);
        header.Children.Add(_title);
        var close = new Button { Classes = { "vex-dismiss", "preferences-close" }, Width = 46, Height = 32 };
        Avalonia.Automation.AutomationProperties.SetName(close, L(VexL.Close));
        close.Click += (_, _) => model.Close(); Grid.SetColumn(close, 1); header.Children.Add(close);
        var headerFrame = Frame(header, new Thickness(0, 0, 0, 1));
        BindResource(headerFrame, Border.BackgroundProperty, "VexPopBrush");
        grid.Children.Add(headerFrame);
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        
        
        var navigationPane = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        navigationPane.Children.Add(_navigation);
        _openDataFolder = BuildOpenDataFolderButton();
        _openDataFolderLabel = (TextBlock)((Grid)_openDataFolder.Content!).Children.OfType<TextBlock>().Single();
        navigationPane.Children.Add(_openDataFolder);
        Grid.SetRow(_openDataFolder, 1);
        var navigationFrame = Frame(navigationPane, new Thickness(0, 0, 1, 0));
        BindResource(navigationFrame, Border.BackgroundProperty, "VexDialogChromeBrush");
        BindResource(_scroll, BackgroundProperty, "VexPopBrush");
        body.Children.Add(navigationFrame); Grid.SetColumn(_scroll, 1); body.Children.Add(_scroll);
        Grid.SetRow(body, 1); grid.Children.Add(body);
        
        
        
        _card = new Border { Name = "PreferencesCard", Classes = { "dialog-card" }, Padding = new Thickness(0), BorderThickness = new Thickness(1), ClipToBounds = true, Child = grid };
        
        BindResource(_card, Border.CornerRadiusProperty, "VexDensityCornerRadiusMd");
        BindResource(_card, Border.WidthProperty, "VexUiPreferencesCardWidth");
        BindResource(_card, Border.HeightProperty, "VexUiPreferencesCardHeight");
        BindResource(_navigation, WidthProperty, "VexUiPreferencesNavigationWidth");
        Content = _card;
        _navigation.SelectionChanged += (_, _) => ShowCategory();
        RefreshLabels();
        _navigation.SelectedIndex = Math.Max(0, Array.FindIndex(_categories, c => c.Id == category));
        AttachedToVisualTree += (_, _) =>
        {
            _localizer.CultureChanged += CultureChanged;
            _owner = TopLevel.GetTopLevel(this) as Window;
            if (_owner is not null) _owner.SizeChanged += OwnerSizeChanged;
            ResizeCard();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _localizer.CultureChanged -= CultureChanged;
            if (_owner is not null) _owner.SizeChanged -= OwnerSizeChanged;
            _owner = null;
        };
        SizeChanged += (_, _) => ResizeCard();
    }

    public string SelectedCategory => _categories[Math.Max(0, _navigation.SelectedIndex)].Id;
    public void SelectCategory(string category) => _navigation.SelectedIndex = Math.Max(0, Array.FindIndex(_categories, c => c.Id == category));
    private void OwnerSizeChanged(object? sender, SizeChangedEventArgs args) => ResizeCard();
    private void ResizeCard()
    {
        if (TopLevel.GetTopLevel(this) is not Window window) return;
        _card.MaxWidth = Math.Max(320, window.Bounds.Width - 48);
        _card.MaxHeight = Math.Max(260, window.Bounds.Height - 48);
        Vex.Controls.OverlayDialogLayout.CenterAfterLayout(this);
    }
    private void CultureChanged(object? sender, EventArgs args)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) { Avalonia.Threading.Dispatcher.UIThread.Post(() => CultureChanged(sender, args)); return; }
        RefreshLabels(); ShowCategory();
    }
    private string L(string key) => key.Contains('.') ? _localizer.Get(key) : key;
    private void RefreshLabels()
    {
        var selected = Math.Max(0, _navigation.SelectedIndex);
        _title.Text = L(VexL.PreferencesTitle);
        _openDataFolderLabel.Text = L(VexL.PrefOpenDataFolder);
        Avalonia.Automation.AutomationProperties.SetName(_openDataFolder, L(VexL.PrefOpenDataFolder));
        
        string[] icons = ["M7 2H15L20 7V22H4V2Z M14 2V8H20", "M12 4H4V20H20V12 M18 2L22 6L12 16L8 17L9 13Z", "M3 5H21V19H3Z M8 11A1.5 1.5 0 1 0 8 11.01 M5 17L10 12L13 15L16 12L19 15", "M10 13a5 5 0 0 0 7.5.5l3-3a5 5 0 0 0-7-7l-1.7 1.7 M14 11a5 5 0 0 0-7.5-.5l-3 3a5 5 0 0 0 7 7l1.7-1.7", "M12 3a9 9 0 0 0 0 18h1.5a2 2 0 0 0 0-4H12a2 2 0 0 1 0-4h3.5a5.5 5.5 0 0 0 0-11H12Z M7.5 9h.1 M11 6.5h.1 M16 7.5h.1", "M21 15V19A2 2 0 0 1 19 21H5A2 2 0 0 1 3 19V15 M17 8L12 3L7 8 M12 3V15", "M6 3V15 M18 9A3 3 0 1 0 18 3A3 3 0 0 0 18 9 M6 21A3 3 0 1 0 6 15A3 3 0 0 0 6 21 M18 9A9 9 0 0 1 9 18", "M5 7L10 12L5 17 M13 17H20"];
        _navigation.ItemsSource = _categories.Select((c, i) =>
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("17,*"), ColumnSpacing = 10 };
            var icon = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(icons[i]), StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round };
            
            var iconCanvas = new Canvas { Width = 24, Height = 24 }; iconCanvas.Children.Add(icon);
            row.Children.Add(new Viewbox { Width = 17, Height = 17, Child = iconCanvas, VerticalAlignment = VerticalAlignment.Center });
            var label = new TextBlock { Text = L(c.Key), Classes = { "pref-navigation-label" }, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(label, 1); row.Children.Add(label);
            
            
            BindResource(label, Avalonia.Controls.TextBlock.FontSizeProperty, "VexUiMenuFontSize");
            BindResource(label, Avalonia.Controls.TextBlock.LineHeightProperty, "VexUiBodyLineHeight");
            var item = new ListBoxItem { Content = row, Classes = { "pref-navigation-item" }, Margin = new Thickness(0, 0, 0, 3), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            
            BindResource(item, ListBoxItem.CornerRadiusProperty, "VexDensityCornerRadiusXs");
            return item;
        }).ToArray();
        _navigation.SelectedIndex = selected;
    }
        private Button BuildOpenDataFolderButton()
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("17,*"), ColumnSpacing = 10 };
        var icon = new Avalonia.Controls.Shapes.Path
        {
            Data = global::Avalonia.Media.Geometry.Parse("M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"),
            StrokeThickness = 1.8,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center,
        };
        BindResource(icon, Avalonia.Controls.Shapes.Shape.StrokeProperty, "VexMutedBrush");
        var iconCanvas = new Canvas { Width = 24, Height = 24 };
        iconCanvas.Children.Add(icon);
        row.Children.Add(new Viewbox { Width = 17, Height = 17, Child = iconCanvas, VerticalAlignment = VerticalAlignment.Center });
        var label = new TextBlock { Classes = { "pref-navigation-label" }, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        BindResource(label, TextBlock.FontSizeProperty, "VexUiMenuFontSize");
        BindResource(label, TextBlock.LineHeightProperty, "VexUiBodyLineHeight");
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        var button = new Button
        {
            Content = row,
            Classes = { "preferences-data-folder" },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 10, 10, 14),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(4),
        };
        BindResource(button, ForegroundProperty, "VexMutedBrush");
        
        button.PointerEntered += (_, _) => BindResource(button, ForegroundProperty, "VexValueBrush");
        button.PointerExited += (_, _) => BindResource(button, ForegroundProperty, "VexMutedBrush");
        button.Click += (_, _) => OpenAppDataFolder();
        return button;
    }

        private void OpenAppDataFolder()
    {
        try
        {
            var folder = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vex");
            Directory.CreateDirectory(folder);
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true,
            });
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Debug("打开应用数据目录失败: " + error.Message);
        }
    }

    private void ShowCategory()
    {
        var page = new StackPanel { Spacing = 0 };
        _scroll.Content = page; _scroll.Offset = default;
        var p = _model.Preferences;
        switch (SelectedCategory)
        {
            case "general":
                
                Choice(page, "Vex.VexL.PrefStartup", p, nameof(p.RestoreWorkspace), [(L("Vex.VexL.PrefEmptyWorkspace"), false), (L("Vex.VexL.PrefRecentWorkspace"), true)]);
                Toggle(page, VexL.PrefAutoSave, p, nameof(p.AutoSave));
                
                var saveDelay = Choice(page, VexL.PrefSaveDelay, p, nameof(p.AutoSaveDelay), [("2 " + L("Vex.VexL.PrefSeconds"), 2), ("5 " + L("Vex.VexL.PrefSeconds"), 5), ("10 " + L("Vex.VexL.PrefSeconds"), 10)]);
                saveDelay.Bind(Avalonia.Input.InputElement.IsEnabledProperty, new Binding(nameof(p.AutoSave)) { Source = p });
                saveDelay.SetValue(OpacityProperty, 1.0);
                saveDelay.Classes.Add("pref-child");
                Toggle(page, VexL.PrefRecovery, p, nameof(p.RecoveryDrafts));
                Heading(page, "Vex.VexL.PrefNewDefaults");
                
                var encoding = Choice(page, VexL.PrefEncoding, p, nameof(p.DefaultEncoding), [("UTF-8", "utf-8"), ("UTF-8 BOM", "utf-8-bom"), ("GB18030", "GB18030")]);
                encoding.Classes.Add("pref-child");
                var newline = Choice(page, VexL.PrefNewline, p, nameof(p.DefaultNewline), [(L(VexL.PrefSystemFont), "system"), ("LF", "LF"), ("CRLF", "CRLF")]);
                newline.Classes.Add("pref-child");
                break;
            case "editor":
                
                
                Choice(page, VexL.PrefBodyFont, p, nameof(p.BodyFont), [(L(VexL.PrefSystemFont), "system"), (L(VexL.PrefSerifFont), "serif"), (L(VexL.PrefMonoFont), "mono")]);
                Number(page, VexL.PrefFileListFontSize, p, nameof(p.FileListFontSize), 10, 18, .5m);
                Choice(page, VexL.PrefIndent, p, nameof(p.IndentSize), [(LF("Vex.VexL.PrefSpaceUnit", 2), 2), (LF("Vex.VexL.PrefSpaceUnit", 4), 4), (LF("Vex.VexL.PrefSpaceUnit", 8), 8)]);
                Heading(page, "Vex.VexL.PrefCodeAndSource");
                Toggle(page, VexL.PrefWrap, p, nameof(p.CodeWrap));
                Toggle(page, VexL.PrefSourceLineNumbers, _model.Display, nameof(_model.Display.ShowLineNumbers));
                Toggle(page, VexL.PrefOutlineNumbers, _model.Outline, nameof(_model.Outline.ShowOutlineNumbers));
                
                
                
                break;
            case "images":
                Toggle(page, VexL.PrefImageCopy, p, nameof(p.ImageCopy)); Toggle(page, VexL.PrefImageRelative, p, nameof(p.ImageRelative));
                FolderRow(page, VexL.PrefImageFolder, p, nameof(p.ImageFolder));
                break;
            case "links":
                Choice(page, VexL.PrefLinkFileOpen, p, nameof(p.LinkFileAction),
                    [(L(VexL.PrefLinkActionInApp), "inapp"), (L(VexL.PrefLinkActionExplorer), "explorer"), (L(VexL.PrefLinkActionEditor), "editor")]);
                Choice(page, VexL.PrefLinkDirOpen, p, nameof(p.LinkDirectoryAction),
                    [(L(VexL.PrefLinkActionExplorer), "explorer"), (L(VexL.PrefLinkActionRevealTree), "tree"), (L(VexL.PrefLinkActionEditor), "editor")]);
                BuildExternalEditorRows(page, p);
                break;
            case "appearance":
                
                
                
                Segmented(page, VexL.MenuMotion, _model.Layout, nameof(_model.Layout.MotionMode),
                    () => _model.Layout.MotionMode, value => _model.Layout.MotionMode = value,
                    [(MotionModes.Full, L("Vex.VexL.MotionFull")), (MotionModes.Reduced, L("Vex.VexL.MotionReduced")), (MotionModes.Off, L("Vex.VexL.MotionOff"))],
                    "Vex.VexL.MotionModeNote");
                Segmented(page, "Vex.VexL.PrefCornerRadius", _model.Appearance, nameof(_model.Appearance.RadiusMode),
                    () => _model.Appearance.RadiusMode, value => _model.Appearance.RadiusMode = value,
                    [("square", L("Vex.VexL.RadiusSquare")), ("compact", L("Vex.VexL.RadiusCompact")), ("standard", L("Vex.VexL.RadiusStandard"))],
                    "Vex.VexL.RadiusModeNote");
                Text(page, VexL.PrefWatermarkText, p, nameof(p.WatermarkText));
                Range(page, VexL.PrefWatermarkFontSize, p, nameof(p.WatermarkFontSize), 12, 36, " px");
                ColorChoice(page, VexL.PrefWatermarkColor, p);
                Choice(page, VexL.PrefWatermarkWeight, p, nameof(p.WatermarkWeight), [(L("Vex.VexL.PrefWeightLight"), 300), (L("Vex.VexL.PrefWeightRegular"), 400), (L("Vex.VexL.PrefWeightBold"), 700)]);
                Range(page, VexL.PrefWatermarkOpacity, p, nameof(p.WatermarkOpacity), 0, 50, "%");
                page.Children.Add(BuildWatermarkSample());
                break;
            case "export":
                
                Toggle(page, VexL.PrefExportOpen, p, nameof(p.ExportOpen));
                Heading(page, "PDF");
                Choice(page, VexL.PrefPdfSize, p, nameof(p.PdfSize), [("A4", "A4"), ("Letter", "Letter"), ("A5", "A5")]);
                Range(page, VexL.PrefPdfMargin, p, nameof(p.PdfMargin), 10, 30, " mm");
                Heading(page, "HTML");
                Toggle(page, VexL.PrefHtmlStyle, p, nameof(p.HtmlStyle));
                break;
            case "git":
                
                Heading(page, VexL.GitPrefAutoCommitHeading);
                Toggle(page, VexL.GitPrefAutoCommit, p, nameof(p.GitAutoCommit), VexL.GitPrefAutoCommitNote);
                Range(page, VexL.GitPrefInterval, p, nameof(p.GitAutoCommitInterval), 5, 120, L(VexL.GitPrefMinutesSuffix));
                Text(page, VexL.GitPrefMessageTemplate, p, nameof(p.GitAutoCommitMessage), VexL.GitPrefMessageTemplateNote);
                Heading(page, VexL.GitPrefSyncHeading);
                var syncNote = new TextBlock { Text = L(VexL.GitPrefSyncNote), FontSize = 12, LineHeight = 19.2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
                Heading(page, VexL.GitIdentitySection);
                Text(page, VexL.GitIdentityName, p, nameof(p.GitUserName));
                Text(page, VexL.GitIdentityEmail, p, nameof(p.GitUserEmail));
                var idNote = new TextBlock { Text = L(VexL.GitIdentityHint), FontSize = 12, LineHeight = 19.2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
                BindResource(idNote, TextBlock.ForegroundProperty, "VexMutedBrush");
                page.Children.Add(idNote);
                BindResource(syncNote, TextBlock.ForegroundProperty, "VexMutedBrush");
                page.Children.Add(syncNote);
                break;
            case "mcp":
                
                
                var mcpRoot = new StackPanel();
                BindResource(mcpRoot, StackPanel.SpacingProperty, "VexUiGap16");
                var mcpHost = new ContentControl();
                var tabTrack = new Border { Classes = { "segmented-track", "mcp-tabs" } };
                var tabBar = new SegmentedPanel { FillItems = true };
                BindResource(tabBar, SegmentedPanel.SpacingProperty, "VexUiGap4");
                tabTrack.Child = tabBar;
                var mcpPeers = new List<Button>();
                Control BuildServer() => new McpSettingsOverlayView(embedded: true) { DataContext = _model.Mcp };
                Control BuildClients() => BuildMcpClientsPage();
                Control BuildAudit() => new StackPanel { Spacing = 0, Children = { BuildMcpStatusRow(), new McpAuditOverlayView(_model.Audit, L(VexL.McpAudit), L(VexL.McpAuditRefresh), L(VexL.McpAuditEmpty), embedded: true) } };
                (string Name, string Label, Func<Control> Build)[] tabs =
                [
                    ("McpTabServer", L(VexL.PrefMcpServer), BuildServer),
                    ("McpTabClients", L(VexL.PrefMcpClients), BuildClients),
                    ("McpTabAudit", L(VexL.McpTabAudit), BuildAudit),
                ];
                void SelectTab(int index)
                {
                    _mcpTab = index;
                    for (var i = 0; i < mcpPeers.Count; i++)
                        SegmentedPanel.SetIsActive(mcpPeers[i], i == index);
                    mcpHost.Content = tabs[index].Build();
                }
                for (var i = 0; i < tabs.Length; i++)
                {
                    var index = i;
                    var tab = new Button { Name = tabs[i].Name, Classes = { "mcp-tab" }, Content = tabs[i].Label };
                    tab.Click += (_, _) => SelectTab(index);
                    mcpPeers.Add(tab); tabBar.Children.Add(tab);
                }
                
                SelectTab(_mcpTab);
                mcpRoot.Children.Add(tabTrack); mcpRoot.Children.Add(mcpHost);
                page.Children.Add(mcpRoot);
                break;
        }
    }
    private void BindResource(AvaloniaObject target, AvaloniaProperty property, string key) => DesignSelectionControls.Resource(target, property, this, key);
    private string LF(string key, params object?[] args) => _localizer.Format(key, args);

        private Control BuildMcpStatusRow()
    {
        var mcp = _model.Mcp;
        var dot = new Border { Classes = { "mcp-dot" } };
        var text = new TextBlock();
        text.Bind(TextBlock.TextProperty, new Binding(nameof(McpSettingsViewModel.StatusText)) { Source = mcp });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Classes = { "mcp-status" } };
        row.Children.Add(dot); row.Children.Add(text);
        void Sync()
        {
            dot.Classes.Set("on", mcp.IsStatusRunning);
            dot.Classes.Set("starting", mcp.IsStatusStarting);
            row.Classes.Set("error", mcp.IsStatusError);
        }
        
        void Changed(object? sender, PropertyChangedEventArgs args) => Sync();
        row.AttachedToVisualTree += (_, _) => { mcp.PropertyChanged += Changed; Sync(); };
        row.DetachedFromVisualTree += (_, _) => mcp.PropertyChanged -= Changed;
        return row;
    }

        private Border BuildMcpCode(string? name, string property, object source, string? visibleProperty = null, string? highlight = null)
    {
        Control text;
        if (highlight is { } language)
        {
            var code = new MarkdownViewer
            {
                Name = name ?? string.Empty,
                
                CodeBlockWrap = true,
                EnableCodeBlockFolding = false,
                DocumentBottomPadding = 0,
                
                CodeFontFamily = McpCodeFontFamily,
                CodeBlockFontSize = 14,
                CodeBlockLineHeight = 21
            };
            
            BindResource(code, MarkdownViewer.CodeBackgroundBrushProperty, "VexCodeBackgroundBrush");
            code.Bind(MarkdownViewer.MarkdownProperty, new Binding(property) { Source = source, Converter = new CodeFenceConverter(language) });
            text = code;
        }
        else
        {
            var plain = new SelectableTextBlock { Name = name ?? string.Empty, Classes = { "mcp-plain-code" } };
            plain.Bind(TextBlock.TextProperty, new Binding(property) { Source = source });
            text = plain;
        }
        var block = new Border { Classes = { "mcp-code" }, Child = text };
        if (visibleProperty is not null) block.Bind(IsVisibleProperty, new Binding(visibleProperty) { Source = source });
        return block;
    }

    private static readonly FontFamily McpCodeFontFamily = new("Cascadia Code, Cascadia Mono, SFMono-Regular, Consolas, JetBrains Mono, Microsoft YaHei UI, monospace");

        private sealed class CodeFenceConverter(string language) : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        {
            if (value is not string body) return string.Empty;
            var run = 0; var longest = 0;
            foreach (var character in body) { run = character == '`' ? run + 1 : 0; longest = Math.Max(longest, run); }
            var fence = new string('`', Math.Max(3, longest + 1));
            return fence + language + "\n" + body + "\n" + fence;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => BindingOperations.DoNothing;
    }

        private Control BuildMcpClientsPage()
    {
        var page = new StackPanel { Spacing = 0 };
        var host = new ContentControl();
        var subTrack = new Border { Classes = { "segmented-track", "mcp-tabs", "mcp-subtabs" } };
        var bar = new SegmentedPanel { FillItems = true };
        BindResource(bar, SegmentedPanel.SpacingProperty, "VexUiGap4");
        subTrack.Child = bar;
        var peers = new List<Button>();
        void SelectTab(Button selected, Func<Control> build)
        {
            foreach (var peer in peers)
                SegmentedPanel.SetIsActive(peer, ReferenceEquals(peer, selected));
            host.Content = build();
        }
        foreach (var (name, label, build) in new (string, string, Func<Control>)[]
        {
            ("McpSubHttp", L(VexL.McpHttpConfig), BuildMcpHttpPane),
            ("McpSubStdio", L(VexL.McpStdioBridge), BuildMcpStdioPane),
        })
        {
            var tab = new Button { Name = name, Classes = { "mcp-tab", "mcp-subtab" }, Content = label };
            tab.Click += (_, _) => SelectTab(tab, build);
            peers.Add(tab); bar.Children.Add(tab);
        }
        SelectTab(peers[0], BuildMcpHttpPane);
        page.Children.Add(BuildMcpStatusRow());
        page.Children.Add(subTrack);
        page.Children.Add(host);
        return page;
    }
    private Control BuildMcpHttpPane()
    {
        var mcp = _model.Mcp;
        var pane = new StackPanel { Spacing = 0 };
        pane.Children.Add(BuildMcpCode("McpClientConfiguration", nameof(McpSettingsViewModel.ClientConfiguration), mcp, highlight: "json"));
        var actions = new StackPanel { Classes = { "mcp-actions" } };
        var copy = new Button { Classes = { "mcp-pill" }, Content = L(VexL.PrefMcpCopyConfig) };
        copy.Click += async (_, _) => await mcp.CopyClientConfigurationAsync();
        var test = new Button { Classes = { "mcp-pill", "primary" }, Content = L(VexL.McpTestConnection) };
        test.Click += async (_, _) => await mcp.TestConnectionAsync();
        actions.Children.Add(copy); actions.Children.Add(test);
        pane.Children.Add(actions);
        
        var result = new TextBlock { FontSize = 13, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
        result.Bind(TextBlock.TextProperty, new Binding(nameof(McpSettingsViewModel.TestResult)) { Source = mcp });
        result.Bind(IsVisibleProperty, new Binding(nameof(McpSettingsViewModel.HasTestResult)) { Source = mcp });
        pane.Children.Add(result);
        return pane;
    }
    private Control BuildMcpStdioPane()
    {
        var mcp = _model.Mcp;
        var pane = new StackPanel { Spacing = 0 };
        pane.Children.Add(BuildMcpCode("McpStdioConfiguration", nameof(McpSettingsViewModel.StdioConfiguration), mcp, highlight: "json"));
        var actions = new StackPanel { Classes = { "mcp-actions" } };
        var read = new Button { Classes = { "mcp-pill" }, Content = L(VexL.McpReadDocument) };
        read.Click += async (_, _) => await mcp.ReadDocumentAsync();
        var write = new Button { Classes = { "mcp-pill" }, Content = L(VexL.McpWriteDocument) };
        write.Click += async (_, _) => await mcp.RequestDocumentEditAsync();
        actions.Children.Add(read); actions.Children.Add(write);
        pane.Children.Add(actions);
        
        var error = new TextBlock { FontSize = 12, LineHeight = 18, Margin = new Thickness(0, 8), TextWrapping = TextWrapping.Wrap };
        BindResource(error, TextBlock.ForegroundProperty, "SemiColorDanger");
        error.Bind(TextBlock.TextProperty, new Binding(nameof(McpSettingsViewModel.RequestMessage)) { Source = mcp });
        error.Bind(IsVisibleProperty, new Binding(nameof(McpSettingsViewModel.HasRequestError)) { Source = mcp });
        pane.Children.Add(error);
        var note = new TextBlock { FontSize = 13, Margin = new Thickness(0, 14, 0, 0), TextWrapping = TextWrapping.Wrap };
        note.Bind(TextBlock.TextProperty, new Binding(nameof(McpSettingsViewModel.RequestMessage)) { Source = mcp });
        note.Bind(IsVisibleProperty, new Binding(nameof(McpSettingsViewModel.HasRequestNote)) { Source = mcp });
        pane.Children.Add(note);
        pane.Children.Add(BuildMcpCode(null, nameof(McpSettingsViewModel.RequestCode), mcp, nameof(McpSettingsViewModel.HasRequestCode)));
        return pane;
    }

        private void FolderRow(StackPanel page, string label, object source, string property)
    {
        
        var text = new TextBox { Name = property, Classes = { "pref-field-fill" } };
        text.Bind(TextBox.TextProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay });
        var browse = new Button { Content = "…", Classes = { "pref-browse" } };
        browse.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not { } owner) return;
            var folders = await owner.StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions { AllowMultiple = false, Title = L(label) });
            if (folders.FirstOrDefault() is { } selected && Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(selected) is { } folder)
                source.GetType().GetProperty(property)?.SetValue(source, folder);
        };
        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        panel.Children.Add(text); Grid.SetColumn(browse, 1); panel.Children.Add(browse);
        Row(page, label, panel, fill: true);
    }

    private sealed record ExternalEditorOption(string Label, string? Path);

    private void BuildExternalEditorRows(StackPanel page, Vex.Core.Services.EditorPreferences p)
    {
        var detector = App.Services.GetRequiredService<Vex.Core.Services.ExternalEditorDetector>();
        var options = new List<ExternalEditorOption>();
        var combo = new ComboBox { Name = "LinkExternalEditor", Classes = { "pref-field" }, MinWidth = 220 };
        var rescan = new Button { Classes = { "pref-browse" }, Content = "⟳" };
        ToolTipHelper.SetText(rescan, L(VexL.PrefLinkEditorScan));
        var picker = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        picker.Children.Add(combo); picker.Children.Add(rescan);
        Row(page, VexL.PrefLinkActionEditor, picker, VexL.PrefLinkEditorNote);

        var text = new TextBox { Name = "LinkExternalEditorPath", Classes = { "pref-field-fill" } };
        text.TextChanged += (_, _) =>
        {
            var value = text.Text ?? string.Empty;
            if (!string.Equals(p.LinkExternalEditorPath, value, StringComparison.Ordinal)) p.LinkExternalEditorPath = value;
        };
        var browse = new Button { Content = "…", Classes = { "pref-browse" } };
        browse.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not { } owner) return;
            var files = await owner.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = L(VexL.PrefLinkEditorPath),
                FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType("exe") { Patterns = ["*.exe", "*.cmd", "*.bat"] }],
            });
            if (files.FirstOrDefault() is { } selected && Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(selected) is { } file)
                p.LinkExternalEditorPath = file;
        };
        var pathPanel = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        pathPanel.Children.Add(text); Grid.SetColumn(browse, 1); pathPanel.Children.Add(browse);
        Row(page, VexL.PrefLinkEditorPath, pathPanel, fill: true);

        var status = new TextBlock { FontSize = 12, LineHeight = 18, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        BindResource(status, TextBlock.ForegroundProperty, "VexMutedBrush");
        page.Children.Add(status);

        void SyncSelection()
        {
            var current = p.LinkExternalEditorPath;
            var index = options.FindIndex(o => o.Path is not null && string.Equals(o.Path, current, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
            combo.SelectedIndex = index >= 0 ? index : options.Count - 1;
        }

        void ApplyItems(IReadOnlyList<Vex.Core.Services.DetectedEditor> editors)
        {
            options.Clear();
            options.AddRange(editors.Select(e => new ExternalEditorOption(e.Name, e.ExecutablePath)));
            options.Add(new ExternalEditorOption(L(VexL.PrefLinkEditorCustom), null));
            combo.ItemsSource = options.Select(o => o.Label).ToArray();
            SyncSelection();
            status.Text = editors.Count == 0 ? L(VexL.PrefLinkEditorEmpty) : string.Empty;
        }

        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0 || combo.SelectedIndex >= options.Count) return;
            if (options[combo.SelectedIndex].Path is { } path) p.LinkExternalEditorPath = path;
        };

        void SyncText()
        {
            if (!string.Equals(text.Text, p.LinkExternalEditorPath, StringComparison.Ordinal)) text.Text = p.LinkExternalEditorPath;
        }

        void OnPreferenceChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(Vex.Core.Services.EditorPreferences.LinkExternalEditorPath))
            {
                SyncSelection();
                SyncText();
            }
        }

        async void StartScan()
        {
            status.Text = L(VexL.PrefLinkEditorScanning);
            rescan.IsEnabled = false;
            var editors = await detector.DetectAsync();
            ApplyItems(editors);
            rescan.IsEnabled = true;
        }

        rescan.Click += (_, _) => { detector.Invalidate(); StartScan(); };
        combo.AttachedToVisualTree += (_, _) => { SyncText(); p.PropertyChanged += OnPreferenceChanged; StartScan(); };
        combo.DetachedFromVisualTree += (_, _) => p.PropertyChanged -= OnPreferenceChanged;
    }
    private Border Frame(Control child, Thickness border)
    {
        var frame = new Border { Child = child, BorderThickness = border };
        BindResource(frame, Border.BorderBrushProperty, "VexPanelBorderBrush"); return frame;
    }
    private void Heading(StackPanel page, string label)
    {
        var text = new TextBlock { Text = L(label), FontSize = 12, LineHeight = 18, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 24, 0, 8) };
        BindResource(text, TextBlock.ForegroundProperty, "VexMutedBrush"); page.Children.Add(text);
    }
    private void Row(StackPanel page, string label, Control control, string? note = null, bool fill = false)
    {
        
        
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(fill ? "Auto,*" : "*,Auto"), ColumnSpacing = 24, MinHeight = 0 };
        BindResource(row, Grid.ColumnSpacingProperty, "VexUiGap24");
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = L(label), Classes = { "pref-label" } });
        if (note is not null) labels.Children.Add(new TextBlock { Text = L(note), Classes = { "muted", "pref-note" } });
        row.Children.Add(labels); control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 1); row.Children.Add(control);
        var frame = Frame(row, new Thickness(0, 0, 0, 1)); frame.Classes.Add("pref-row"); BindResource(frame, Border.PaddingProperty, "VexUiPreferencesRowPadding"); page.Children.Add(frame);
    }
    private ToggleButton Toggle(StackPanel page, string label, object source, string property, string? note = null)
    {
        var toggle = new ToggleButton { Name = property, Classes = { "pref-switch" } };
        toggle.Bind(ToggleButton.IsCheckedProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay }); Row(page, label, toggle, note);
        return toggle;
    }

        private void Segmented(StackPanel page, string label, INotifyPropertyChanged source, string property,
        Func<string> get, Action<string> set, (string Value, string Label)[] options, string? note = null)
    {
        var bar = new SegmentedPanel { FillItems = true };
        var track = new Border { Classes = { "segmented-track", "pref-segmented" }, Width = 196, Child = bar };
        var buttons = options.Select(option =>
        {
            var button = new Button { Classes = { "pref-segment" }, Content = option.Label };
            button.Click += (_, _) => set(option.Value);
            bar.Children.Add(button);
            return (Option: option, Button: button);
        }).ToArray();
        void Sync()
        {
            var current = get();
            foreach (var (option, button) in buttons)
                SegmentedPanel.SetIsActive(button, option.Value == current);
        }
        void Changed(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == property) Sync();
        }
        Sync();
        track.AttachedToVisualTree += (_, _) => { source.PropertyChanged += Changed; Sync(); };
        track.DetachedFromVisualTree += (_, _) => source.PropertyChanged -= Changed;
        Row(page, label, track, note);
    }
    private void Range(StackPanel page, string label, object source, string property, double minimum, double maximum, string suffix)
    {
        var slider = new Slider { Classes = { "pref-range" }, Minimum = minimum, Maximum = maximum, Width = 135, VerticalAlignment = VerticalAlignment.Center };
        slider.Bind(Slider.ValueProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay });
        var value = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, MinWidth = 44, TextAlignment = TextAlignment.Right };
        value.Bind(TextBlock.TextProperty, new Binding(property) { Source = source, Converter = RangeValueConverter.Instance, ConverterParameter = suffix });
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(slider); panel.Children.Add(value);
        Row(page, label, panel);
    }

    private sealed class RangeValueConverter : IValueConverter
    {
        public static readonly RangeValueConverter Instance = new();
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        {
            if (value is null) return null;
            var number = value is IFormattable formattable ? formattable.ToString("0", culture) : value.ToString();
            return number + (parameter as string ?? "");
        }
        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => BindingOperations.DoNothing;
    }
    private void ColorChoice(StackPanel page, string label, Vex.Core.Services.EditorPreferences preferences)
    {
        var fill = new Border { Height = 12, Width = 156 };
        fill.Bind(Border.BackgroundProperty, new Binding(nameof(Vex.Core.Services.EditorPreferences.WatermarkColor)) { Source = preferences, Converter = HexToBrushConverter.Instance });
        var swatch = new Button { Name = "WatermarkColorSwatch", Classes = { "pref-color" }, Width = 180, Padding = default, BorderThickness = new Thickness(1), Content = fill };
        BindResource(swatch, Button.HeightProperty, "VexUiFieldHeight");
        BindResource(swatch, Button.CornerRadiusProperty, "VexDensityCornerRadiusXs");
        BindResource(swatch, Button.BackgroundProperty, "VexPopBrush");
        BindResource(swatch, Button.BorderBrushProperty, "VexControlBorderBrush");
        BindResource(swatch, Button.BorderBrushProperty, "VexPanelBorderBrush");
        var presets = new UniformGrid { Columns = 8, Width = 224, Margin = new Thickness(8) };
        foreach (var hex in new[] { "#24766B", "#2E5851", "#3A6EA5", "#4C6FE8", "#7457E8", "#C2417B", "#B3261E", "#D96C2C", "#8A6D3B", "#5F5347", "#6B7280", "#374151", "#111111", "#E8E4DA", "#88B04B", "#2477A8" })
        {
            var item = new Button { Width = 22, Height = 22, Margin = new Thickness(2), CornerRadius = new CornerRadius(11), Padding = default, BorderThickness = new Thickness(0), Background = new SolidColorBrush(Color.Parse(hex)), Tag = hex };
            ToolTipHelper.SetText(item, hex);
            item.Click += (_, _) => preferences.WatermarkColor = hex;
            presets.Children.Add(item);
        }
        
        var pickerPanel = new StackPanel { Margin = new Thickness(8) };
        var picker = new ColorPicker { Width = 280, HorizontalAlignment = HorizontalAlignment.Left };
        try { picker.Color = Color.Parse(preferences.WatermarkColor); } catch {  }
        picker.ColorChanged += (_, args) => preferences.WatermarkColor = args.NewColor.ToString();
        pickerPanel.Children.Add(picker);
        presets.Margin = new Thickness(8, 4, 8, 8);
        pickerPanel.Children.Add(presets);
        swatch.Flyout = new Flyout { Content = pickerPanel, Placement = PlacementMode.BottomEdgeAlignedLeft };
        Row(page, label, swatch);
    }

    private Control BuildWatermarkSample()
    {
        var p = _model.Preferences;
        
        var slogan = new TextBlock { Text = L(VexL.AboutShortSlogan), FontSize = 17, FontWeight = FontWeight.Medium, TextWrapping = TextWrapping.Wrap };
        BindResource(slogan, TextBlock.ForegroundProperty, "VexEditorForegroundBrush");
        var byline = new TextBlock { Text = "维刻 Vex", FontSize = 12 };
        BindResource(byline, TextBlock.ForegroundProperty, "VexMutedBrush");
        var content = new StackPanel { Margin = new Thickness(20, 26), Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(slogan); content.Children.Add(byline);
        var watermark = new Vex.Modules.Workspace.Views.WatermarkOverlay();
        watermark.Bind(Vex.Modules.Workspace.Views.WatermarkOverlay.TextProperty, new Binding(nameof(Vex.Core.Services.EditorPreferences.WatermarkText)) { Source = p });
        watermark.Bind(Vex.Modules.Workspace.Views.WatermarkOverlay.StrengthProperty, new Binding(nameof(Vex.Core.Services.EditorPreferences.WatermarkOpacity)) { Source = p });
        watermark.Bind(Vex.Modules.Workspace.Views.WatermarkOverlay.FontSizeProperty, new Binding(nameof(Vex.Core.Services.EditorPreferences.WatermarkFontSize)) { Source = p });
        watermark.Bind(Vex.Modules.Workspace.Views.WatermarkOverlay.HexInkProperty, new Binding(nameof(Vex.Core.Services.EditorPreferences.WatermarkColor)) { Source = p });
        watermark.Bind(Vex.Modules.Workspace.Views.WatermarkOverlay.WeightValueProperty, new Binding(nameof(Vex.Core.Services.EditorPreferences.WatermarkWeight)) { Source = p });
        var host = new Grid { MinHeight = 140, ClipToBounds = true };
        host.Children.Add(content); host.Children.Add(watermark);
        var frame = Frame(host, new Thickness(1));
        frame.CornerRadius = new CornerRadius(5); frame.Margin = new Thickness(0, 18, 0, 0);
        BindResource(frame, Border.BackgroundProperty, "VexDocumentPaperBrush");
        return frame;
    }

    private sealed class HexToBrushConverter : IValueConverter
    {
        public static readonly HexToBrushConverter Instance = new();
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        {
            try { return value is string hex ? new SolidColorBrush(Color.Parse(hex)) : null; }
            catch { return null; }
        }
        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => BindingOperations.DoNothing;
    }
    private void Number(StackPanel page, string label, object source, string property, decimal minimum, decimal maximum, decimal step = 1)
    {
        var number = new NumericUpDown { Classes = { "pref-field" }, Name = property, Minimum = minimum, Maximum = maximum, Increment = step, Width = 104, FormatString = "0.#" };
        number.Bind(NumericUpDown.ValueProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay }); Row(page, label, number);
    }
    private void Text(StackPanel page, string label, object source, string property, string? note = null)
    {
        var text = new TextBox { Name = property, Classes = { "pref-field" } };
        text.Bind(TextBox.TextProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay }); Row(page, label, text, note);
    }
    private ComboBox Choice(StackPanel page, string label, object source, string property, IEnumerable<(string Label, object Value)> choices)
    {
        var items = choices.Select(x => new ChoiceItem(x.Label, x.Value)).ToArray();
        var combo = new ComboBox { Name = property, Classes = { "pref-field" }, ItemsSource = items,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ChoiceItem>((x, _) => new TextBlock { Text = x?.Label }) };
        
        combo.Bind(ComboBox.SelectedItemProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay, Converter = new ChoiceSelectionConverter(items) }); Row(page, label, combo);
        return combo;
    }
    private sealed record ChoiceItem(string Label, object Value);
    private sealed class ChoiceSelectionConverter(ChoiceItem[] items) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
            items.FirstOrDefault(item => Equals(item.Value, value));
        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
            value is ChoiceItem item ? item.Value : BindingOperations.DoNothing;
    }
}
