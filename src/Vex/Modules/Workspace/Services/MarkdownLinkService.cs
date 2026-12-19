using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Controls.Notifications;
using CodeWF.Avalonia.Markdown.Helpers;
using CodeWF.Toolkit.EventBus;
using Vex.Core.Messaging;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Workspace.Services;

public sealed class MarkdownLinkService(
    IWorkspaceDocumentState documentState,
    EditorPreferences preferences,
    MainWindowViewModel mainWindow,
    IShellOverlayService overlays,
    IShellToastPublisher toasts,
    IAppLocalizer localizer)
{
    public async Task OpenAsync(string? url, bool requiresConfirmation = false)
    {
        var target = url?.Trim();
        if (string.IsNullOrWhiteSpace(target) || target.StartsWith("#")) return;

        if (target.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            OpenUrl("https://" + target);
            return;
        }

        if (Uri.TryCreate(target, UriKind.Absolute, out var uri) && !uri.IsFile)
        {
            if (uri.Scheme is "http" or "https" or "mailto")
            {
                if (requiresConfirmation && !await overlays.ConfirmOpenLinkAsync(target)) return;
                OpenUrl(target);
            }
            return;
        }

        if (!MarkdownLinkPathResolver.TryResolveLocalPath(target, documentState.FilePath, out var path)) return;

        if (File.Exists(path))
        {
            await OpenResolvedFileAsync(path);
        }
        else if (Directory.Exists(path))
        {
            OpenResolvedDirectoryAsync(path);
        }
        else
        {
            toasts.Publish(localizer.Format(VexL.LinkTargetMissing, path), NotificationType.Error);
        }
    }

    public void OpenFileInVex(string path)
    {
        _ = mainWindow.OpenPathAsync(path);
    }

    public void RevealInExplorer(string path)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", $"-R \"{path}\"");
            }
            else
            {
                var directory = File.Exists(path) ? Path.GetDirectoryName(path) : path;
                if (!string.IsNullOrWhiteSpace(directory)) Process.Start("xdg-open", $"\"{directory}\"");
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception)
        {
            toasts.Publish(localizer.Format(VexL.LinkOpenFailed, ex.Message), NotificationType.Error);
        }
    }

    public void OpenInExplorer(string path)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", $"\"{path}\"");
            }
            else
            {
                Process.Start("xdg-open", $"\"{path}\"");
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception)
        {
            toasts.Publish(localizer.Format(VexL.LinkOpenFailed, ex.Message), NotificationType.Error);
        }
    }

    public bool TryOpenWithExternalEditor(string path)
    {
        var editor = preferences.LinkExternalEditorPath;
        if (string.IsNullOrWhiteSpace(editor) || !File.Exists(editor))
        {
            toasts.Publish(localizer.Get(VexL.LinkEditorMissing), NotificationType.Warning);
            return false;
        }

        try
        {
            var extension = Path.GetExtension(editor);
            if (extension is ".cmd" or ".bat")
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c \"\"{editor}\" \"{path}\"\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                return true;
            }

            Process.Start(new ProcessStartInfo(editor) { ArgumentList = { path }, UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception)
        {
            toasts.Publish(localizer.Format(VexL.LinkOpenFailed, ex.Message), NotificationType.Error);
            return false;
        }
    }

    public string? ResolveLocalPath(string url) =>
        MarkdownLinkPathResolver.TryResolveLocalPath(url, documentState.FilePath, out var path) ? path : null;

    public string? ResolveConfiguredEditorName()
    {
        var editor = preferences.LinkExternalEditorPath;
        if (string.IsNullOrWhiteSpace(editor)) return null;
        var name = Path.GetFileNameWithoutExtension(editor.Trim());
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private async Task OpenResolvedFileAsync(string path)
    {
        switch (preferences.LinkFileAction)
        {
            case "explorer":
                RevealInExplorer(path);
                return;
            case "editor":
                if (!TryOpenWithExternalEditor(path)) RevealInExplorer(path);
                return;
            default:
                if (IsDocumentFile(path))
                {
                    _ = mainWindow.OpenPathAsync(path);
                }
                else
                {
                    OpenWithDefaultApplication(path);
                }
                return;
        }
    }

    private void OpenResolvedDirectoryAsync(string path)
    {
        switch (preferences.LinkDirectoryAction)
        {
            case "tree":
                EventBus.Default.Publish(new DocumentPathRevealRequestedCommand(path));
                return;
            case "editor":
                if (!TryOpenWithExternalEditor(path)) OpenInExplorer(path);
                return;
            default:
                OpenInExplorer(path);
                return;
        }
    }

    private void OpenWithDefaultApplication(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception)
        {
            toasts.Publish(localizer.Format(VexL.LinkOpenFailed, ex.Message), NotificationType.Error);
        }
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
        }
    }

    private static bool IsDocumentFile(string path) => Path.GetExtension(path) is ".md" or ".markdown" or ".mdown" or ".txt";
}
