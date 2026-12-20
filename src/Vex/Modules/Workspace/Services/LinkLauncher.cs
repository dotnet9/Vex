using System;
using System.Diagnostics;
using System.IO;

namespace Vex.Modules.Workspace.Services;

internal static class LinkLauncher
{
    internal static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    internal static void OpenEditor(string? editor, string path)
    {
        if (editor is null || !Path.IsPathFullyQualified(editor) || !File.Exists(editor))
        {
            Reveal(path);
            return;
        }
        Process.Start(new ProcessStartInfo(editor) { UseShellExecute = false, ArgumentList = { path } });
    }

    internal static void Reveal(string path)
    {
        if (Directory.Exists(path)) Open(path);
        else if (OperatingSystem.IsWindows())
            Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"/select,\"{path}\"" });
        else if (OperatingSystem.IsMacOS())
            Process.Start(new ProcessStartInfo("/usr/bin/open") { ArgumentList = { "-R", path } });
        else Open(Path.GetDirectoryName(path)!);
    }
}
