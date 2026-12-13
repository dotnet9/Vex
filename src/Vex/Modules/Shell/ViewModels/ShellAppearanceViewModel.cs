using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Themes;
using CodeWF.Avalonia.Controls.Themes;
using ReactiveUI;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Shell.ViewModels;

public sealed partial class ShellAppearanceViewModel : ReactiveObject
{
    private static string[] TypographyKeys() => CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.All.Select(item => item.Key!).ToArray();

    private readonly IAppLocalizer _localizer;
    private readonly IEditorAppearanceState _editorAppearanceState;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IThemeService _themeService;
    private readonly IShellStatusPublisher _statusPublisher;
    private bool _isCompactLayout;
    private bool _isInitializing = true;
    private ThemeOption? _selectedTheme;
    private PaletteOption? _selectedPalette;
    private TypographyOption? _selectedTypography;
    private LanguageOption? _selectedLanguage;
    private string _selectedDensity;
    private string _radiusMode = "standard";
    private double _radiusScale = 1;
    private string _markdownDensity;

    public ShellAppearanceViewModel(
        IAppLocalizer localizer,
        IEditorAppearanceState editorAppearanceState,
        IAppSettingsStore settingsStore,
        IThemeService themeService,
        IShellStatusPublisher statusPublisher)
    {
        _localizer = localizer;
        _editorAppearanceState = editorAppearanceState;
        _settingsStore = settingsStore;
        _themeService = themeService;
        _statusPublisher = statusPublisher;

        ThemeOptions = new ObservableCollection<ThemeOption>(_themeService.GetThemeOptions());
        PaletteOptions = new ObservableCollection<PaletteOption>(_themeService.GetPaletteOptions());
        TypographyOptions = new ObservableCollection<TypographyOption>(
            TypographyKeys().Select(theme => new TypographyOption(theme, theme)));
        LanguageOptions = new ObservableCollection<LanguageOption>
        {
            new("zh-CN", _localizer.Get(VexL.LanguageSimplifiedChinese), _localizer.Get(VexL.LanguageSimplifiedChinese)),
            new("zh-Hant", _localizer.Get(VexL.LanguageTraditionalChinese), _localizer.Get(VexL.LanguageTraditionalChinese)),
            new("en-US", _localizer.Get(VexL.LanguageEnglish), _localizer.Get(VexL.LanguageEnglish)),
            new("ja-JP", _localizer.Get(VexL.LanguageJapanese), _localizer.Get(VexL.LanguageJapanese))
        };

        var settings = _settingsStore.Current;
        _selectedTheme = FindTheme(settings.ThemeKey)
                         ?? FindTheme("system")
                         ?? ThemeOptions.FirstOrDefault();
        
        
        _selectedPalette = PaletteOptions.FirstOrDefault(item =>
            item.Key.Equals(settings.PaletteKey ?? settings.ThemeKey, StringComparison.OrdinalIgnoreCase))
            ?? PaletteOptions.FirstOrDefault(item => item.Key.Equals("teal", StringComparison.OrdinalIgnoreCase))
            ?? PaletteOptions[0];
        _selectedTypography = FindTypography(settings.TypographyKey)
                              ?? FindTypography(MarkdownTypographyThemes.Simple)
                              ?? TypographyOptions.FirstOrDefault();
        _isCompactLayout = settings.IsCompactLayout ?? false;
        _selectedDensity = settings.UiDensity is "compact" or "relaxed" ? settings.UiDensity : "normal";
        _radiusMode = settings.RadiusMode is "compact" or "square" ? settings.RadiusMode : "standard";
        _radiusScale = RadiusScale(_radiusMode);
        ApplyUiDensity(_selectedDensity);
        
        _markdownDensity = settings.MdSize is "compact" or "normal" or "relaxed"
            ? settings.MdSize
            : (settings.IsCompactLayout == true ? "compact" : "normal");
        ApplyDiagramDensity(_markdownDensity);
        _selectedLanguage = FindLanguage(GetInitialCulture(settings.CultureName, settings.HasExplicitLanguageSelection));
        var migrateLegacyLanguage = settings.HasExplicitLanguageSelection != true
            && !string.IsNullOrWhiteSpace(settings.CultureName)
            && !string.Equals(settings.CultureName, _selectedLanguage?.CultureName, StringComparison.OrdinalIgnoreCase);
        if (_selectedTheme is not null)
        {
            _themeService.ApplyTheme(_selectedTheme, _selectedPalette);
        }

        if (_selectedLanguage is not null)
        {
            _localizer.SetCulture(_selectedLanguage.CultureName);
        }

        PublishTypographyState();
        _isInitializing = false;
        
        PersistAppearanceSettings(migrateLegacyLanguage: migrateLegacyLanguage);
        _localizer.CultureChanged += OnCultureChanged;
    }

    public ObservableCollection<ThemeOption> ThemeOptions { get; }

    public ObservableCollection<PaletteOption> PaletteOptions { get; }

    public ObservableCollection<TypographyOption> TypographyOptions { get; }

    public ObservableCollection<LanguageOption> LanguageOptions { get; }

    public bool IsCompactLayout
    {
        get => _isCompactLayout;
        set
        {
            if (SetProperty(ref _isCompactLayout, value))
            {
                OnPropertyChanged(nameof(CurrentTypographySize));
                PublishTypographyState();
                PersistAppearanceSettings();
            }
        }
    }

    public ThemeOption? SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value) && value is not null)
            {
                OnPropertyChanged(nameof(ThemeMode));
                _themeService.ApplyTheme(value, SelectedPalette!);
                PersistAppearanceSettings();
            }
        }
    }

        public StudioThemeMode ThemeMode
    {
        get => SelectedTheme?.Mode ?? StudioThemeMode.System;
        set => SelectedTheme = ThemeOptions.First(option => option.Mode == value);
    }

    public PaletteOption? SelectedPalette
    {
        get => _selectedPalette;
        set
        {
            if (SetProperty(ref _selectedPalette, value) && value is not null)
            {
                _themeService.ApplyTheme(SelectedTheme!, value);
                PersistAppearanceSettings();
            }
        }
    }

        public string SelectedDensity
    {
        get => _selectedDensity;
        set
        {
            if (value is not ("compact" or "normal" or "relaxed")) return;
            if (SetProperty(ref _selectedDensity, value))
            {
                ApplyUiDensity(value);
                PersistAppearanceSettings();
            }
        }
    }

        public string RadiusMode
    {
        get => _radiusMode;
        set
        {
            if (value is not ("standard" or "compact" or "square")) return;
            if (SetProperty(ref _radiusMode, value))
            {
                _radiusScale = RadiusScale(value);
                ApplyUiDensity(SelectedDensity);
                PersistAppearanceSettings();
            }
        }
    }

    private static double RadiusScale(string mode) => mode switch { "compact" => .5, "square" => 0, _ => 1 };

        public string MarkdownDensity
    {
        get => _markdownDensity;
        set
        {
            if (value is not ("compact" or "normal" or "relaxed")) return;
            if (SetProperty(ref _markdownDensity, value))
            {
                OnPropertyChanged(nameof(CurrentTypographySize));
                PublishTypographyState();
                PersistAppearanceSettings();
                ApplyDiagramDensity(value);
            }
        }
    }

        private static void ApplyDiagramDensity(string density)
    {
        if (global::Avalonia.Application.Current is not { } app) return;
        var (fontSize, nodeSpacing, layerSpacing) = density switch
        {
            "compact" => (12.0, 22.0, 24.0),
            "relaxed" => (15.5, 34.0, 38.0),
            _ => (13.5, 28.0, 30.0),
        };
        app.Resources["CodeWFMarkdownMermaidFontSize"] = fontSize;
        app.Resources["CodeWFMarkdownMermaidNodeSpacing"] = nodeSpacing;
        app.Resources["CodeWFMarkdownMermaidLayerSpacing"] = layerSpacing;
    }

        public string RegisterCustomTypography(string key, string name, string accentLight, string accentDark,
        string decorationLight, string decorationDark, string font, double leading, string headingDecoration = "leftBar")
    {
        key = string.IsNullOrWhiteSpace(key) ? "user:" + Guid.NewGuid().ToString("N")[..8] : key;
        var typography = CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.CreateCustom(
            key, name, accentLight, accentDark, decorationLight, decorationDark, font, leading, headingDecoration);
        CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Register(typography);
        ReloadTypographyOptions(key);
        PersistCustomTypographies();
        return key;
    }

    public bool RemoveCustomTypography(string key)
    {
        if (!CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Remove(key)) return false;
        ReloadTypographyOptions("Simple");
        PersistCustomTypographies();
        return true;
    }

    private void ReloadTypographyOptions(string preferredKey)
    {
        var current = SelectedTypography?.Key;
        TypographyOptions.Clear();
        foreach (var option in CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.All
                     .Select(item => new TypographyOption(item.Key!, item.Key!)))
        {
            TypographyOptions.Add(option);
        }
        
        
        OnPropertyChanged(nameof(TypographyOptions));
        SelectedTypography = TypographyOptions.FirstOrDefault(item => item.Key == current)
            ?? TypographyOptions.FirstOrDefault(item => item.Key == preferredKey)
            ?? TypographyOptions.FirstOrDefault();
    }

    private void PersistCustomTypographies()
    {
        
        var records = CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.All
            .Where(item => item.Key != null && item.Key.StartsWith("user:", StringComparison.Ordinal))
            .Select(item => string.Join('|', item.Key, item.Name,
                item.LightText, item.DarkText, item.LightDecoration, item.DarkDecoration, item.Font,
                item.Leading.ToString(System.Globalization.CultureInfo.InvariantCulture),
                HeadingDecorationOf(item.Headings[1])));
        _settingsStore.Update(settings => settings with { CustomTypographies = string.Join(';', records) });
    }

        public string HeadingDecoration(string key) =>
        CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Find(key) is { } typography
            ? HeadingDecorationOf(typography.Headings[1]) : "leftBar";

        private static string HeadingDecorationOf(CodeWF.Avalonia.Markdown.Themes.ArticleHeadingStyle h2) =>
        h2.Border switch
        {
            "0,0,0,2" => "underline",
            "4,0,0,0" => "leftBar",
            _ => h2.Tint > 0 ? "tint" : "none",
        };

        public void LoadCustomTypographies(string? persisted)
    {
        if (string.IsNullOrWhiteSpace(persisted)) return;
        foreach (var record in persisted.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var fields = record.Split('|');
            
            if ((fields.Length != 8 && fields.Length != 9) || !fields[0].StartsWith("user:", StringComparison.Ordinal)) continue;
            try
            {
                var typography = CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.CreateCustom(
                    fields[0], fields[1], fields[2], fields[3], fields[4], fields[5], fields[6],
                    double.Parse(fields[7], System.Globalization.CultureInfo.InvariantCulture),
                    fields.Length == 9 ? fields[8] : "none");
                CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.Register(typography);
            }
            catch {  }
        }
        ReloadTypographyOptions(SelectedTypography?.Key ?? "Simple");
    }

    public void SelectPaletteByKey(string? key)
    {
        if (PaletteOptions.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) is { } option)
            SelectedPalette = option;
    }

        public string RegisterCustomPalette(string key, string name, string note,
        string lightPaper, string lightSurface, string lightInk, string lightAccent,
        string darkPaper, string darkSurface, string darkInk, string darkAccent)
    {
        var saved = _themeService.RegisterCustomPalette(key, name, note,
            lightPaper, lightSurface, lightInk, lightAccent, darkPaper, darkSurface, darkInk, darkAccent);
        ReloadPaletteOptions();
        SelectPaletteByKey(saved);
        return saved;
    }

        public bool RemoveCustomPalette(string key)
    {
        if (!_themeService.RemoveCustomPalette(key)) return false;
        ReloadPaletteOptions();
        if (SelectedPalette?.Key == key) SelectPaletteByKey("indigo");
        return true;
    }

    private void ReloadPaletteOptions()
    {
        _themeService.InvalidatePaletteOptions();
        var current = SelectedPalette?.Key;
        PaletteOptions.Clear();
        foreach (var option in _themeService.GetPaletteOptions()) PaletteOptions.Add(option);
        SelectedPalette = PaletteOptions.FirstOrDefault(item => item.Key == current)
            ?? PaletteOptions.FirstOrDefault(item => item.Key == "indigo")
            ?? PaletteOptions.FirstOrDefault();
        OnPropertyChanged(nameof(PaletteOptions));
    }

    public TypographyOption? SelectedTypography
    {
        get => _selectedTypography;
        set
        {
            if (SetProperty(ref _selectedTypography, value))
            {
                OnPropertyChanged(nameof(CurrentTypographyTheme));
                OnPropertyChanged(nameof(TypographyLabel));
                PublishTypographyState();
                PersistAppearanceSettings();
            }
        }
    }

    public string? CurrentTypographyTheme => SelectedTypography?.Key;

        public string TypographyLabel => CurrentTypographyTheme is null
        ? string.Empty
        : CodeWF.Avalonia.Markdown.Themes.ArticleTypographyResolver.All
            .FirstOrDefault(item => item.Key == CurrentTypographyTheme)?.Name
            ?? CurrentTypographyTheme;

    public string CurrentTypographySize => MarkdownDensity switch
    {
        "compact" => MarkdownTypographySizes.Compact,
        "relaxed" => MarkdownTypographySizes.Relaxed,
        _ => MarkdownTypographySizes.Normal,
    };

    public LanguageOption? SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (SetProperty(ref _selectedLanguage, value) && value is not null)
            {
                _localizer.SetCulture(value.CultureName);
                PersistAppearanceSettings(markLanguageSelectionExplicit: true);
                _statusPublisher.PublishResourceFormat(VexL.StatusLanguageSwitched, value.DisplayName);
            }
        }
    }

        private void OnCultureChanged(object? sender, EventArgs args)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnCultureChanged(sender, args));
            return;
        }

        
        SetProperty(ref _selectedLanguage, FindLanguage(_localizer.Culture.Name), nameof(SelectedLanguage));
    }

    public void ToggleCompactLayout()
    {
        IsCompactLayout = !IsCompactLayout;
    }

    public void SelectTheme(ThemeOption? theme)
    {
        if (theme is not null)
        {
            SelectedTheme = theme;
        }
    }

    public void SelectThemeByKey(string? key)
    {
        var theme = ThemeOptions.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        SelectTheme(theme);
    }

    public void SelectTypography(TypographyOption? typography)
    {
        if (typography is not null)
        {
            SelectedTypography = typography;
        }
    }

    public void SelectTypographyByKey(string? key)
    {
        var typography = TypographyOptions.FirstOrDefault(item => item.Key?.Equals(key, StringComparison.OrdinalIgnoreCase) == true);
        SelectTypography(typography);
    }

    public void SelectLanguage(LanguageOption? language)
    {
        if (language is not null)
        {
            SelectedLanguage = language;
        }
    }

    public void SelectLanguageByCulture(string? cultureName)
    {
        var language = LanguageOptions.FirstOrDefault(item => item.CultureName.Equals(cultureName, StringComparison.OrdinalIgnoreCase));
        SelectLanguage(language);
    }

    private bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
        {
            return false;
        }

        this.RaiseAndSetIfChanged(ref storage, value, propertyName);
        return true;
    }

    private void PublishTypographyState()
    {
        _editorAppearanceState.UpdateTypography(CurrentTypographyTheme, CurrentTypographySize);
    }

    private void PersistAppearanceSettings(bool markLanguageSelectionExplicit = false, bool migrateLegacyLanguage = false)
    {
        if (_isInitializing)
        {
            return;
        }

        _settingsStore.Update(settings => settings with
        {
            ThemeKey = SelectedTheme?.Key,
            PaletteKey = SelectedPalette?.Key,
            TypographyKey = SelectedTypography?.Key,
            UiDensity = SelectedDensity,
            RadiusMode = RadiusMode,
            MdSize = MarkdownDensity,
            IsCompactLayout = IsCompactLayout,
            
            
            
            CultureName = markLanguageSelectionExplicit || migrateLegacyLanguage
                ? SelectedLanguage?.CultureName
                : settings.CultureName,
            HasExplicitLanguageSelection = markLanguageSelectionExplicit ? true : settings.HasExplicitLanguageSelection
        });
    }

    private ThemeOption? FindTheme(string? key)
    {
        return string.IsNullOrWhiteSpace(key)
            ? null
            : ThemeOptions.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private TypographyOption? FindTypography(string? key)
    {
        return string.IsNullOrWhiteSpace(key)
            ? null
            : TypographyOptions.FirstOrDefault(item => item.Key?.Equals(key, StringComparison.OrdinalIgnoreCase) == true);
    }

    private LanguageOption? FindLanguage(string? cultureName)
    {
        return string.IsNullOrWhiteSpace(cultureName)
            ? null
            : LanguageOptions.FirstOrDefault(item => item.CultureName.Equals(cultureName, StringComparison.OrdinalIgnoreCase));
    }

        private string GetInitialCulture(string? savedCultureName, bool? hasExplicitLanguageSelection)
    {
        if (string.Equals(savedCultureName, "ja-JP", StringComparison.OrdinalIgnoreCase)
            && hasExplicitLanguageSelection != true)
        {
            return "zh-CN";
        }

        if (FindLanguage(savedCultureName) is { } savedLanguage)
        {
            return savedLanguage.CultureName;
        }

        return "zh-CN";
    }

    private static bool IsTraditionalChineseCulture(string cultureName)
    {
        return cultureName.Contains("Hant", StringComparison.OrdinalIgnoreCase)
               || cultureName.EndsWith("-TW", StringComparison.OrdinalIgnoreCase)
               || cultureName.EndsWith("-HK", StringComparison.OrdinalIgnoreCase)
               || cultureName.EndsWith("-MO", StringComparison.OrdinalIgnoreCase);
    }

    private void OnPropertyChanged(string propertyName)
    {
        this.RaisePropertyChanged(propertyName);
    }
}
