using System.Runtime.CompilerServices;
using CodeWF.Avalonia.Markdown.Themes;
using ReactiveUI;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Shell.ViewModels;


public sealed class ShellEditorDisplayViewModel : ReactiveObject
{
    private readonly IEditorDisplayState _editorDisplayState;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IEditorAppearanceState _appearanceState;
    private readonly IShellStatusPublisher _statusPublisher;
    private bool _showLineNumbers;
    private bool _enableAutoPair = true;

    public ShellEditorDisplayViewModel(
        IEditorDisplayState editorDisplayState,
        IAppSettingsStore settingsStore,
        IEditorAppearanceState appearanceState,
        IShellStatusPublisher statusPublisher)
    {
        _editorDisplayState = editorDisplayState;
        _settingsStore = settingsStore;
        _appearanceState = appearanceState;
        _statusPublisher = statusPublisher;
        appearanceState.Changed += (_, _) => { this.RaisePropertyChanged(nameof(EditorFontSize)); PublishDisplayState(); };
        var settings = _settingsStore.Current;
        _showLineNumbers = settings.ShowLineNumbers ?? true;
        _enableAutoPair = settings.EnableAutoPair ?? true;
        PublishDisplayState();
    }

    
    
    public double EditorFontSize => _appearanceState.TypographySize switch
    {
        MarkdownTypographySizes.Compact => 13,
        MarkdownTypographySizes.Relaxed => 17,
        _ => 15,
    };

    public bool ShowLineNumbers
    {
        get => _showLineNumbers;
        set
        {
            if (SetProperty(ref _showLineNumbers, value))
            {
                PublishDisplayState();
                PersistDisplaySettings();
            }
        }
    }

    public bool EnableAutoPair
    {
        get => _enableAutoPair;
        set
        {
            if (SetProperty(ref _enableAutoPair, value))
            {
                PublishDisplayState();
                PersistDisplaySettings();
            }
        }
    }

    public void ToggleAutoPair()
    {
        EnableAutoPair = !EnableAutoPair;
        _statusPublisher.PublishResource(EnableAutoPair ? VexL.StatusAutoPairEnabled : VexL.StatusAutoPairDisabled);
    }

    public void ToggleLineNumbers()
    {
        ShowLineNumbers = !ShowLineNumbers;
        _statusPublisher.PublishResource(ShowLineNumbers ? VexL.StatusLineNumbersShown : VexL.StatusLineNumbersHidden);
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

    private void OnPropertyChanged(string propertyName)
    {
        this.RaisePropertyChanged(propertyName);
    }

    private void PublishDisplayState()
    {
        _editorDisplayState.Update(EditorFontSize, ShowLineNumbers, EnableAutoPair);
    }

    private void PersistDisplaySettings()
    {
        _settingsStore.Update(settings => settings with
        {
            ShowLineNumbers = ShowLineNumbers,
            EnableAutoPair = EnableAutoPair
        });
    }
}
