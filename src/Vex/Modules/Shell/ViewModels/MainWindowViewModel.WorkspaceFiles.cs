using Avalonia.Threading;
using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Shell.ViewModels;

public sealed partial class MainWindowViewModel
{
        private async Task EnsureDocumentWorkspaceAsync(string path)
    {
        if (_workspaceFiles.RootPaths.Any(root => IsPathUnderDirectory(path, root))) return;
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is not { } directory) return;
        _workspaceFiles.Open(directory);
        ClearPersistedWorkspaceExtras();
        var generation = _workspaceFiles.Generation;
        UpdateCurrentWorkspaceFolder(directory, true);
        var snapshot = await _workspaceFiles.GetDirectoryAsync(directory);
        if (generation != _workspaceFiles.Generation || !_workspaceFiles.IsCurrent(snapshot)) return;
        _documentFiles = snapshot.Entries.Select(entry => entry.DocumentFile).OfType<DocumentFile>().ToArray();
        PublishDocumentFilesChanged(focusWorkspaceRoot: true);
        _watchedFolderPath = directory;
    }

    private async Task InitializeDocumentWorkspaceAsync(string path)
    {
        try
        {
            var version = _documentOpenVersion;
            await EnsureDocumentWorkspaceAsync(path);
            if (version == _documentOpenVersion && IsCurrentDocumentPath(path)) SyncDocumentFileList(path);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _statusPublisher.PublishResource(VexL.StatusCurrentFileUnavailable);
        }
    }

    private void StartCurrentFolderWatcher(string? folderPath)
    {
        
        if (folderPath is not { Length: > 0 }) return;
        if (_workspaceFiles.RootPaths.Any(root => PathsEqual(root, folderPath))) return;
        _workspaceFiles.Open(folderPath);
        ClearPersistedWorkspaceExtras();
        _watchedFolderPath = folderPath;
    }

        private void ClearPersistedWorkspaceExtras()
    {
        if (_settingsStore.Current.WorkspaceExtraFolders is { Count: > 0 })
        {
            _settingsStore.Update(settings => settings with { WorkspaceExtraFolders = null });
        }
    }

    private void StopCurrentFolderWatcher()
    {
        _workspaceFiles.Close();
        _watchedFolderPath = null;
    }

    private void WorkspaceFilesChanged(object? sender, WorkspaceFilesChangedEventArgs args)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (args.Generation != _workspaceFiles.Generation || _guideDocument is not null) return;
            if (args.IsRecovery || args.ChangedPaths.Any(path => _watchedFilePath is { } current && PathsEqual(path, current)))
                ScheduleCurrentFileCheck();
            
            
            var changedImagePaths = args.ChangedPaths.Where(IsReferencedImageFilePath).ToArray();
            if (changedImagePaths.Length > 0)
            {
                CodeWF.Avalonia.Markdown.Controls.MarkdownImage.ReloadReferencing(changedImagePaths);
            }
            if (args.Error is not null) _statusPublisher.PublishResource(VexL.ErrorMessageActionFailed);
        });
    }

        private static bool IsReferencedImageFilePath(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".gif", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".svg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".avif", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".tiff", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".ico", StringComparison.OrdinalIgnoreCase);
    }
}
