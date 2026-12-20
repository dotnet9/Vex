using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vex.Core.Services;

public static class ExternalEditorScanner
{
    public static IReadOnlyList<(string Name, string Path)> Scan()
    {
        if (!OperatingSystem.IsWindows())
        {
            var folders = OperatingSystem.IsMacOS()
                ? new[] { "/Applications", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications") }
                : new[] { "/usr/bin", "/usr/local/bin", "/snap/bin" };
            (string Name, string File)[] names = OperatingSystem.IsMacOS()
                ? [("VS Code", "Visual Studio Code.app/Contents/MacOS/Electron"), ("Cursor", "Cursor.app/Contents/MacOS/Cursor"), ("Sublime Text", "Sublime Text.app/Contents/MacOS/sublime_text")]
                : [("VS Code", "code"), ("Cursor", "cursor"), ("Sublime Text", "subl"), ("Kate", "kate"), ("Gedit", "gedit")];
            return folders.SelectMany(folder => names.Select(item => (item.Name, Path: Path.Combine(folder, item.File))))
                .Where(pair => File.Exists(pair.Path)).ToArray();
        }
        var home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        return ScanIn(home, programFiles, programFilesX86).Where(pair => File.Exists(pair.Path)).ToList();
    }

    public static IReadOnlyList<(string Name, string Path)> ScanIn(string home, string programFiles, string programFilesX86)
    {
        var candidates = new List<(string Name, string Path)>
        {
            ("VS Code", Path.Combine(home, "Programs", "Microsoft VS Code", "Code.exe")),
            ("VS Code", Path.Combine(programFiles, "Microsoft VS Code", "Code.exe")),
            ("VS Code Insiders", Path.Combine(home, "Programs", "Microsoft VS Code Insiders", "Code - Insiders.exe")),
            ("Cursor", Path.Combine(home, "Programs", "cursor", "Cursor.exe")),
            ("Sublime Text", Path.Combine(programFiles, "Sublime Text", "sublime_text.exe")),
            ("Notepad++", Path.Combine(programFiles, "Notepad++", "notepad++.exe")),
            ("Trae", Path.Combine(home, "Programs", "Trae", "Trae.exe")),
            ("Trae CN", Path.Combine(home, "Programs", "Trae CN", "Trae.exe")),
            ("Visual Studio", Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe")),
        };
        candidates.AddRange(IdeaCandidates(Path.Combine(home, "JetBrains", "Toolbox", "apps")));
        candidates.AddRange(IdeaCandidates(Path.Combine(programFiles, "JetBrains")));
        var results = new List<(string Name, string Path)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in candidates)
        {
            if (!Path.IsPathFullyQualified(candidate.Path) || !File.Exists(candidate.Path) || seen.Contains(candidate.Path)) continue;
            var resolved = candidate.Name == "Visual Studio" ? ResolveVisualStudio(candidate.Path) : candidate.Path;
            if (resolved is not null && File.Exists(resolved) && seen.Add(resolved))
            {
                results.Add((candidate.Name, resolved));
            }
        }
        return results;
    }

    private static IEnumerable<(string Name, string Path)> IdeaCandidates(string baseDirectory)
    {
        if (!Path.IsPathFullyQualified(baseDirectory) || !Directory.Exists(baseDirectory)) yield break;
        foreach (var directory in Directory.EnumerateDirectories(baseDirectory, "bin", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 5, AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            if (!directory.EndsWith("bin", StringComparison.OrdinalIgnoreCase)) continue;
            var idea = Path.Combine(directory, "idea64.exe");
            if (File.Exists(idea)) yield return ("IntelliJ IDEA", idea);
        }
    }

    private static string? ResolveVisualStudio(string vswhere)
    {
        try
        {
            var start = new System.Diagnostics.ProcessStartInfo(vswhere, "-latest -products * -requires Microsoft.Component.MSBuild -property installationPath")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            using var process = System.Diagnostics.Process.Start(start);
            if (process is null) return null;
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(2000) || !outputTask.IsCompletedSuccessfully) return null;
            var output = outputTask.Result.Trim();
            var devenv = string.IsNullOrEmpty(output) ? null : Path.Combine(output.Split('\n')[0].Trim(), "Common7", "IDE", "devenv.exe");
            return devenv;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Editor.Scan] {error.Message}", error);
            return null;
        }
    }
}
