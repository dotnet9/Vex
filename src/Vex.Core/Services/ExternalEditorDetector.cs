using System.Diagnostics;

namespace Vex.Core.Services;

public sealed record DetectedEditor(string Name, string ExecutablePath);

public sealed class ExternalEditorDetector
{
    private const int ScanTimeoutMilliseconds = 3000;

    private IReadOnlyList<DetectedEditor>? _cache;
    private readonly object _syncRoot = new();

    public Task<IReadOnlyList<DetectedEditor>> DetectAsync(CancellationToken cancellationToken = default)
    {
        lock (_syncRoot)
        {
            if (_cache is not null) return Task.FromResult(_cache);
        }

        return Task.Run(() =>
        {
            var editors = Scan();
            lock (_syncRoot)
            {
                _cache ??= editors;
            }
            return _cache;
        }, cancellationToken);
    }

    public void Invalidate()
    {
        lock (_syncRoot)
        {
            _cache = null;
        }
    }

    private static IReadOnlyList<DetectedEditor> Scan()
    {
        var editors = new List<DetectedEditor>();
        void Add(string name, string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            if (editors.Any(e => PathsEqual(e.ExecutablePath, path))) return;
            editors.Add(new DetectedEditor(name, path));
        }

        var code = FirstExisting(Expand("%LOCALAPPDATA%\\Programs\\Microsoft VS Code\\Code.exe"),
            Expand("%ProgramFiles%\\Microsoft VS Code\\Code.exe"),
            Expand("%ProgramFiles(x86)%\\Microsoft VS Code\\Code.exe")) ?? FindOnPath("Code.exe")
            ?? ResolveWrapperSibling(FindOnPath("code.cmd")) ?? FindOnPath("code");
        Add("VS Code", code);
        var insiders = FirstExisting(Expand("%LOCALAPPDATA%\\Programs\\Microsoft VS Code Insiders\\Code - Insiders.exe")) ?? FindOnPath("Code - Insiders.exe");
        Add("VS Code Insiders", insiders);

        var trae = FirstExisting(Expand("%LOCALAPPDATA%\\Programs\\Trae\\Trae.exe"),
            Expand("%LOCALAPPDATA%\\Programs\\Trae CN\\Trae.exe"),
            Expand("%LOCALAPPDATA%\\Programs\\Trae\\bin\\Trae.exe"),
            Expand("%ProgramFiles%\\Trae\\Trae.exe")) ?? FindOnPath("Trae.exe")
            ?? ResolveWrapperSibling(FindOnPath("trae.cmd")) ?? FindOnPath("trae");
        Add("Trae", trae);

        Add("Visual Studio", LocateVisualStudio());

        var idea = FindOnPath("idea64.exe") ?? FindOnPath("idea.cmd") ?? FindOnPath("idea")
            ?? FirstExisting(Glob(Expand("%ProgramFiles%\\JetBrains"), "IntelliJ*", "idea64.exe"))
            ?? FirstExisting(Glob(Expand("%LOCALAPPDATA%\\Programs"), "IntelliJ*", "idea64.exe"))
            ?? FirstExisting(Glob(Expand("%APPDATA%\\JetBrains\\Toolbox\\apps"), "*", "idea64.exe", searchDepth: 4));
        Add("IntelliJ IDEA", idea);

        foreach (var (pattern, name) in new[]
                 {
                     ("pycharm64.exe", "PyCharm"),
                     ("webstorm64.exe", "WebStorm"),
                     ("rider64.exe", "Rider"),
                     ("goland64.exe", "GoLand"),
                 })
        {
            var tool = FirstExisting(Glob(Expand("%LOCALAPPDATA%\\JetBrains\\Toolbox\\apps"), "*", pattern, searchDepth: 4))
                ?? FirstExisting(Glob(Expand("%ProgramFiles%\\JetBrains"), "*", pattern));
            Add(name, tool);
        }

        return editors;
    }

    private static string? LocateVisualStudio()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var vswhere = Expand("%ProgramFiles(x86)%\\Microsoft Visual Studio\\Installer\\vswhere.exe");
        if (!File.Exists(vswhere)) return null;
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = vswhere,
                Arguments = "-latest -products * -requires Microsoft.VisualStudio.Shell -property installationPath",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            });
            if (process is null) return null;
            var read = process.StandardOutput.ReadToEndAsync();
            if (!read.Wait(ScanTimeoutMilliseconds)) { try { process.Kill(); } catch { } return null; }
            process.WaitForExit(ScanTimeoutMilliseconds);
            var output = read.Result;
            if (string.IsNullOrWhiteSpace(output)) return null;
            var root = output.Trim().Split('\n').FirstOrDefault(line => !string.IsNullOrWhiteSpace(line));
            if (string.IsNullOrWhiteSpace(root)) return null;
            var devenv = Path.Combine(root.Trim(), "Common7", "IDE", "devenv.exe");
            return File.Exists(devenv) ? devenv : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? FirstExisting(params string?[] paths)
    {
        foreach (var path in paths)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
        }

        return null;
    }

    private static string Expand(string path) => Environment.ExpandEnvironmentVariables(path);

    private static string? Glob(string? root, string patternDirs, string fileName, int searchDepth = 2)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
        try
        {
            foreach (var dir in Directory.GetDirectories(root, patternDirs))
            {
                var candidate = Path.Combine(dir, fileName);
                if (File.Exists(candidate)) return candidate;
                if (searchDepth <= 1) continue;
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    candidate = Path.Combine(sub, fileName);
                    if (File.Exists(candidate)) return candidate;
                    if (searchDepth <= 2) continue;
                    foreach (var sub2 in Directory.GetDirectories(sub))
                    {
                        candidate = Path.Combine(sub2, fileName);
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    private static string? FindOnPath(string fileName)
    {
        var pathVariable = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathVariable)) return null;
        foreach (var directory in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate)) return candidate;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
            }
        }

        return null;
    }

    private static string? ResolveWrapperSibling(string? wrapper)
    {
        if (string.IsNullOrWhiteSpace(wrapper)) return null;
        var directory = Path.GetDirectoryName(wrapper);
        if (directory is null) return null;
        var stem = Path.GetFileNameWithoutExtension(wrapper);
        var parent = Path.GetDirectoryName(directory);
        foreach (var candidate in new[]
                 {
                     Path.Combine(directory, stem + ".exe"),
                     parent is null ? null : Path.Combine(parent, stem + ".exe"),
                 })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate)) return candidate;
        }

        return null;
    }

    private static bool PathsEqual(string left, string right) => string.Equals(
        Path.GetFullPath(left), Path.GetFullPath(right),
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
