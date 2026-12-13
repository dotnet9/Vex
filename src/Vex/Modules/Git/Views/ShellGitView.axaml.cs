using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vex.Modules.Git.ViewModels;

namespace Vex.Modules.Git.Views;

public partial class ShellGitView : UserControl
{
    private ListBox? _historyList;

        private Flyout? RepoFlyout => RepoButton?.Flyout as Flyout;
    private Flyout? BranchFlyout => BranchButton?.Flyout as Flyout;

    public ShellGitView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is ShellGitViewModel vm) vm.TagFlyoutRequested -= OnTagFlyoutRequested;
            if (DataContext is ShellGitViewModel vm2) vm2.TagFlyoutRequested += OnTagFlyoutRequested;
        };
        AttachedToVisualTree += (_, _) => WireHistoryScrollLoad();
    }

        private void OnTagFlyoutRequested(object? sender, EventArgs args)
    {
        ShowTagFlyoutAtBranchButton();
    }

        private void WireHistoryScrollLoad()
    {
        if (_historyList is not null) return;
        _historyList = this.FindControl<ListBox>("HistoryList");
        if (_historyList is null) return;
        _historyList.AddHandler(ScrollViewer.ScrollChangedEvent, async (_, args) =>
        {
            if (DataContext is not ShellGitViewModel vm || !vm.HasMoreHistory) return;
            if (_historyList.ItemsSource is not ObservableCollection<GitCommitItem> items || items.Count == 0) return;
            var scroller = _historyList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (scroller is null || scroller.Extent.Height <= 0) return;
            var nearBottom = scroller.Offset.Y + scroller.Viewport.Height >= scroller.Extent.Height - 8 * 44;
            if (!nearBottom) return;
            await vm.LoadMoreHistoryAsync();
        }, RoutingStrategies.Bubble);
    }

        private void ShowTagFlyoutAtBranchButton()
    {
        FlyoutBase.GetAttachedFlyout(BranchButton)?.ShowAt(BranchButton);
    }

        private void TagOnCommit_OnClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not ShellGitViewModel vm || vm.SelectedCommit is not { } commit) return;
        vm.PrepareTagFlyout(alsoPush: false, targetSha: commit.Sha);
        ShowTagFlyoutAtBranchButton();
    }

        private void PushTagOnCommit_OnClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not ShellGitViewModel vm || vm.SelectedCommit is not { } commit) return;
        vm.PrepareTagFlyout(alsoPush: true, targetSha: commit.Sha);
        ShowTagFlyoutAtBranchButton();
    }

        private void RepoListBox_OnSelectionChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (DataContext is not ShellGitViewModel vm) return;
        if (args.AddedItems.OfType<GitRepoRow>().FirstOrDefault() is { } repo && !repo.IsCurrent)
        {
            _ = vm.SwitchRepoAsync(repo.Path);
            (RepoButton.Flyout as Flyout)?.Hide();
        }
    }

        private void BranchFilterBox_OnTextChanged(object? sender, TextChangedEventArgs args)
    {
        if (DataContext is ShellGitViewModel vm && sender is TextBox box) vm.BranchFilter = box.Text ?? string.Empty;
    }

        private void BranchListBox_OnSelectionChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (DataContext is not ShellGitViewModel vm) return;
        if (args.AddedItems.OfType<GitBranchRow>().FirstOrDefault(row => !row.IsGroupHeader) is { } row)
        {
            vm.SelectedBranchRow = row;
            _ = vm.SwitchBranchAsync(row.Name);
            (BranchButton.Flyout as Flyout)?.Hide();
        }
    }

        private void RenameBranchRow_OnClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is ShellGitViewModel vm && vm.SelectedBranchRow is { } row)
        {
            _ = vm.RenameBranchFromDialogAsync(row.Name);
        }
    }

        private async void CopyBranchName_OnClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not ShellGitViewModel vm || vm.SelectedBranchRow is not { } row) return;
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } && window.Clipboard is { } clip)
        {
            await clip.SetTextAsync(row.Name);
        }
        vm.CopyBranchNameToast(row.Name);
    }

        private void DeleteBranchRow_OnClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is ShellGitViewModel vm && vm.SelectedBranchRow is { } row)
        {
            _ = vm.DeleteBranchFromDialogAsync(row.Name);
        }
    }
}
