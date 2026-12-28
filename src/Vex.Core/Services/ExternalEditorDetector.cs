using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vex.Core.Shell;

namespace Vex.Core.Services;

public sealed record ExternalEditorInfo(string Name, string Path);

public interface IExternalEditorDetector
{
    string Platform { get; }

    IReadOnlyList<ExternalEditorInfo> Detect();
}

public sealed class WindowsExternalEditorDetector : IExternalEditorDetector
{
    public string Platform => "windows";

    public IReadOnlyList<ExternalEditorInfo> Detect()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        return ScanIn(home, programFiles, programFilesX86);
    }

    public static IReadOnlyList<ExternalEditorInfo> ScanIn(string home, string programFiles, string programFilesX86)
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
            ("Trae CN", Path.Combine(home, "Programs", "Trae CN", "Trae CN.exe")),
            ("Trae CN", Path.Combine(home, "Programs", "Trae CN", "Trae.exe")),
            ("Qoder", Path.Combine(home, "Programs", "Qoder CN", "Qoder CN.exe")),
            ("Qoder", Path.Combine(home, "Programs", "Qoder", "Qoder.exe")),
            ("Visual Studio", Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe")),
        };
        candidates.AddRange(JetBrainsCandidates(Path.Combine(home, "JetBrains", "Toolbox", "apps")));
        candidates.AddRange(JetBrainsCandidates(Path.Combine(programFiles, "JetBrains")));
        var results = new List<ExternalEditorInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in candidates)
        {
            if (!Path.IsPathFullyQualified(candidate.Path) || !File.Exists(candidate.Path) || seen.Contains(candidate.Path)) continue;
            var resolved = candidate.Name == "Visual Studio" ? ResolveVisualStudio(candidate.Path) : candidate.Path;
            if (resolved is not null && File.Exists(resolved) && seen.Add(resolved))
            {
                results.Add(new ExternalEditorInfo(candidate.Name, resolved));
            }
        }
        return results;
    }

    private static IEnumerable<(string Name, string Path)> JetBrainsCandidates(string baseDirectory)
    {
        if (!Path.IsPathFullyQualified(baseDirectory) || !Directory.Exists(baseDirectory)) yield break;
        foreach (var directory in Directory.EnumerateDirectories(baseDirectory, "bin", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 5, AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            if (!directory.EndsWith("bin", StringComparison.OrdinalIgnoreCase)) continue;
            var idea = Path.Combine(directory, "idea64.exe");
            if (File.Exists(idea)) yield return ("IntelliJ IDEA", idea);
            var rider = Path.Combine(directory, "rider64.exe");
            if (File.Exists(rider)) yield return ("Rider", rider);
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

public sealed class MacOSExternalEditorDetector : IExternalEditorDetector
{
    private static readonly (string Name, string File)[] Candidates =
    [
        ("VS Code", "Visual Studio Code.app/Contents/MacOS/Electron"),
        ("Cursor", "Cursor.app/Contents/MacOS/Cursor"),
        ("Sublime Text", "Sublime Text.app/Contents/MacOS/sublime_text"),
    ];

    public string Platform => "macos";

    public IReadOnlyList<ExternalEditorInfo> Detect()
    {
        var folders = new[] { "/Applications", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications") };
        return folders.SelectMany(folder => Candidates.Select(item => (item.Name, Path: Path.Combine(folder, item.File))))
            .Where(pair => File.Exists(pair.Path))
            .Select(pair => new ExternalEditorInfo(pair.Name, pair.Path))
            .ToArray();
    }
}

public sealed class LinuxExternalEditorDetector : IExternalEditorDetector
{
    private static readonly (string Name, string File)[] Candidates =
    [
        ("VS Code", "code"),
        ("Cursor", "cursor"),
        ("Sublime Text", "subl"),
        ("Kate", "kate"),
        ("Gedit", "gedit"),
    ];

    public string Platform => "linux";

    public IReadOnlyList<ExternalEditorInfo> Detect()
    {
        var folders = new[] { "/usr/bin", "/usr/local/bin", "/snap/bin" };
        return folders.SelectMany(folder => Candidates.Select(item => (item.Name, Path: Path.Combine(folder, item.File))))
            .Where(pair => File.Exists(pair.Path))
            .Select(pair => new ExternalEditorInfo(pair.Name, pair.Path))
            .ToArray();
    }
}

public sealed class UnknownExternalEditorDetector : IExternalEditorDetector
{
    public string Platform => "unknown";

    public IReadOnlyList<ExternalEditorInfo> Detect() => [];
}

public static class ExternalEditorDetectorFactory
{
    public static IExternalEditorDetector Shared { get; } = CreateForCurrentPlatform();

    public static IExternalEditorDetector Create(string platform) => platform switch
    {
        "windows" => new WindowsExternalEditorDetector(),
        "macos" => new MacOSExternalEditorDetector(),
        "linux" => new LinuxExternalEditorDetector(),
        _ => new UnknownExternalEditorDetector(),
    };

    public static IExternalEditorDetector CreateForCurrentPlatform() =>
        Create(ShellRevealService.DetectPlatform());
}
