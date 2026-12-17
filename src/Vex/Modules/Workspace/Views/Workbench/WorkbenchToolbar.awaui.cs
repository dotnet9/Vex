using System;
using System.Threading.Tasks;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class WorkbenchToolbar
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    public Action? PreviewToggleRequested { get; set; }

    public Action? ThemeToggleRequested { get; set; }

    public Action? FindToggleRequested { get; set; }

    public Action? LanguageCycleRequested { get; set; }

    public Action? ExportHtmlRequested { get; set; }

    public Action? ExportMdRequested { get; set; }

    public Action? LayoutCycleRequested { get; set; }

    public Action? CopyMdRequested { get; set; }

    public Action? PresentationStartRequested { get; set; }

    public Action? SettingsRequested { get; set; }
    public Action? GitToggleRequested { get; set; }
    public Action? FocusToggleRequested { get; set; }
    public Action? TypewriterToggleRequested { get; set; }


    public Action? PaletteCycleRequested { get; set; }

    private ObservableStateAdapter<bool>? _isDirtyAdapter;
    private ObservableStateAdapter<bool>? _isDarkAdapter;
    private ObservableStateAdapter<string>? _layoutAdapter;
    private ObservableStateAdapter<string>? _languageNameAdapter;
    private ObservableStateAdapter<int>? _languageVersionAdapter;
    private State<bool>? _isDirty;
    private State<bool>? _isDark;
    private State<string>? _layout;
    private State<string>? _languageName;
    private State<int>? _languageVersion;

    protected override void OnMount()
    {
        if (Vm is { } vm)
        {
            _isDirtyAdapter = ObservableStateAdapter.For(vm, nameof(WorkbenchViewModel.IsDirty), x => x.IsDirty);
            _isDirty = _isDirtyAdapter.State;
            _isDarkAdapter = ObservableStateAdapter.For(vm.ThemeService, nameof(ThemeService.IsDark), x => x.IsDark);
            _isDark = _isDarkAdapter.State;
            _languageNameAdapter = ObservableStateAdapter.For(vm, nameof(WorkbenchViewModel.LanguageName), x => x.LanguageName);
            _languageName = _languageNameAdapter.State;
            _layoutAdapter = ObservableStateAdapter.For(vm, nameof(WorkbenchViewModel.Layout), x => x.Layout);
            _layout = _layoutAdapter.State;
            _languageVersionAdapter = ObservableStateAdapter.For(vm, nameof(WorkbenchViewModel.LanguageVersion), x => x.LanguageVersion);
            _languageVersion = _languageVersionAdapter.State;
            Invalidate();
        }
    }

    protected override void OnUnmount()
    {
        _isDirtyAdapter?.Dispose();
        _isDarkAdapter?.Dispose();
        _languageNameAdapter?.Dispose();
        _layoutAdapter?.Dispose();
        _languageVersionAdapter?.Dispose();
        _isDirtyAdapter = null;
        _isDarkAdapter = null;
        _languageNameAdapter = null;
        _layoutAdapter = null;
        _languageVersionAdapter = null;
        _isDirty = null;
        _isDark = null;
        _languageName = null;
        _languageVersion = null;
        _layout = null;
    }

    private string T(string key)
    {
        _ = _languageVersion?.Value;
        _ = _layout?.Value;
        return Vm.T(key);
    }

    private string LayoutLabel()
    {
        var key = "Vex.VexL.Layout" + (_layout?.Value ?? "instant") switch
        {
            "Vex.VexL.Layoutinstant" => "Instant",
            "Vex.VexL.Layoutsource" => "Source",
            "Vex.VexL.Layoutread" => "Read",
            "Vex.VexL.Layoutmap" => "Map",
            "Vex.VexL.Layoutsource-render" => "SourceRender",
            "Vex.VexL.Layoutsource-map" => "SourceMap",
            "Vex.VexL.Layoutinstant-map" => "InstantMap",
            "Vex.VexL.Layoutthree" => "Three",
            _ => "Instant",
        };
        return T(key);
    }

    private async Task OpenFolderAsync()
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null || Vm is null)
        {
            return;
        }
        var folder = await storage.OpenFolderAsync(new FilePickerOptions { Title = T(VexL.OpenFolder) });
        if (folder is not null)
        {
            Vm.OpenFolder(folder.Path);
        }
    }

    private async Task SaveAsync()
    {
        if (Vm is null)
        {
            return;
        }
        if (Vm.HasPath)
        {
            await Vm.SaveAsync();
            return;
        }
        await SaveAsAsync();
    }

    private async Task SaveAsAsync()
    {
        var storage = Root?.Host?.Window.StorageProvider;
        if (storage is null || Vm is null)
        {
            return;
        }
        var file = await storage.SaveFileAsync(new FilePickerOptions
        {
            Title = T(VexL.WorkbenchSaveAs),
            SuggestedFileName = Vm.FileName ?? "untitled.md",
            DefaultExtension = "md",
        });
        if (file is not null)
        {
            await Vm.SaveAsAsync(file.Path);
        }
    }
}
