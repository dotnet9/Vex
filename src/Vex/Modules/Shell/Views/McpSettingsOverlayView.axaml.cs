using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public partial class McpSettingsOverlayView : UserControl
{
    private readonly bool _embedded;

    public McpSettingsOverlayView(bool embedded) : this()
    {
        _embedded = embedded;
        if (!embedded || Content is not Border border || border.Child is not Grid grid) return;
        
        border.Classes.Remove("dialog-card"); border.Width = double.NaN; border.MaxHeight = double.PositiveInfinity;
        grid.RowDefinitions[0].Height = new Avalonia.Controls.GridLength(0);
        grid.RowDefinitions[2].Height = new Avalonia.Controls.GridLength(0);
        
        grid.RowSpacing = 0;
        HeaderRow.IsVisible = false; FooterRow.IsVisible = false;
    }

    public McpSettingsViewModel? Model => DataContext as McpSettingsViewModel;

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        
        if (_embedded) Model?.EnableAutoApply();
        else Model?.CancelAutoApply();
    }

        protected override async void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        if (_embedded) await (Model?.FlushAutoApplyAsync() ?? Task.CompletedTask);
    }

    public McpSettingsOverlayView()
    {
        InitializeComponent();
    }

        public async void OnBrowseAllowedFolderClick(object? sender, RoutedEventArgs args)
    {
        if (TopLevel.GetTopLevel(this) is not { } owner) return;
        if (Model is not { } model) return;
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        if (folders.FirstOrDefault() is { } selected && StorageProviderExtensions.TryGetLocalPath(selected) is { } folder)
            model.AllowedWorkspacePath = folder;
    }
}
