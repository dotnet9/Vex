using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Win32;

namespace Vex.Core.Services;

public sealed record DetectedEditor(string Name, string ExecutablePath);

internal sealed record EditorDescriptor(
    string Name,
    string[] UninstallPatterns,
    string? UninstallExcludePattern,
    string? ProtocolScheme,
    string PathProbeName,
    string[] InstallExeNames);

public sealed class ExternalEditorDetector
{
    private const int ScanTimeoutMilliseconds = 3000;

    private static readonly EditorDescriptor[] Catalog =
    [
        new("VS Code", ["Microsoft Visual Studio Code"], null, "vscode", "code", ["Code.exe"]),
        new("VS Code Insiders", ["Visual Studio Code Insiders"], null, "vscode-insiders", "code-insiders", ["Code - Insiders.exe"]),
        new("Trae CN", ["Trae CN"], null, "trae-cn", "trae-cn", ["Trae CN.exe"]),
        new("Trae", ["Trae"], "Trae CN", "trae", "trae", ["Trae.exe"]),
        new("Visual Studio", ["Microsoft Visual Studio", "Visual Studio"], null, null, "", ["Common7\\IDE\\devenv.exe"]),
        new("IntelliJ IDEA", ["IntelliJ IDEA"], null, null, "idea64", ["bin\\idea64.exe"]),
        new("PyCharm", ["PyCharm"], null, null, "pycharm64", ["bin\\pycharm64.exe"]),
        new("WebStorm", ["WebStorm"], null, null, "webstorm64", ["bin\\webstorm64.exe"]),
        new("Rider", ["Rider"], null, null, "rider64", ["bin\\rider64.exe"]),
        new("GoLand", ["GoLand"], null, null, "goland64", ["bin\\goland64.exe"]),
    ];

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
        foreach (var descriptor in Catalog)
        {
            var executable = ScanDescriptor(descriptor);
            if (executable is null) continue;
            if (editors.Any(editor => PathsEqual(editor.ExecutablePath, executable))) continue;
            editors.Add(new DetectedEditor(descriptor.Name, executable));
        }

        return editors;
    }

    private static string? ScanDescriptor(EditorDescriptor descriptor)
    {
        if (OperatingSystem.IsWindows())
        {
            if (descriptor.ProtocolScheme is { } scheme
                && TryParseCommandExe(FindProtocolHandlerCommand(scheme), out var protocolExe)
                && File.Exists(protocolExe))
            {
                return protocolExe;
            }

            if (FindUninstallExecutable(descriptor) is { } uninstallExe) return uninstallExe;

            if (descriptor.PathProbeName.Length > 0
                && TryParseDisplayIcon(FindAppPathsTarget(descriptor.PathProbeName + ".exe"), out var appPathsExe)
                && File.Exists(appPathsExe))
            {
                return appPathsExe;
            }
        }

        if (descriptor.PathProbeName.Length == 0) return null;
        return FirstExisting(FindOnPath(descriptor.PathProbeName + ".exe"),
            ResolveWrapperSibling(FindOnPath(descriptor.PathProbeName + ".cmd")),
            FindOnPath(descriptor.PathProbeName));
    }

    private static string? FindProtocolHandlerCommand(string scheme)
    {
        foreach (var classesRoot in new[] { Registry.ClassesRoot, Registry.CurrentUser.OpenSubKey("Software\\Classes"), Registry.LocalMachine.OpenSubKey("SOFTWARE\\Classes") })
        {
            if (classesRoot is null) continue;
            try
            {
                using var command = classesRoot.OpenSubKey(scheme + "\\shell\\open\\command");
                if (command?.GetValue(null) is string value && value.Trim().Length > 0) return value;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or IOException or ObjectDisposedException)
            {
            }
        }

        return null;
    }

    private static string? FindUninstallExecutable(EditorDescriptor descriptor)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            foreach (var relative in new[]
                     {
                         "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall",
                         "Software\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall",
                     })
            {
                using var uninstall = root.OpenSubKey(relative);
                if (uninstall is null) continue;
                foreach (var keyName in uninstall.GetSubKeyNames())
                {
                    using var entry = uninstall.OpenSubKey(keyName);
                    if (entry is null) continue;
                    if (entry.GetValue("DisplayName") is not string displayName) continue;
                    if (!MatchesDescriptor(descriptor, displayName)) continue;
                    if (ProbeEntryExecutable(entry, descriptor) is { } executable) return executable;
                }
            }
        }

        return null;
    }

    private static bool MatchesDescriptor(EditorDescriptor descriptor, string displayName)
    {
        if (descriptor.UninstallExcludePattern is { } exclude
            && displayName.Contains(exclude, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return descriptor.UninstallPatterns.Any(pattern =>
            displayName.StartsWith(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private static string? ProbeEntryExecutable(RegistryKey entry, EditorDescriptor descriptor)
    {
        var displayIcon = entry.GetValue("DisplayIcon") as string;
        if (TryParseDisplayIcon(displayIcon, out var iconExe)
            && BelongsToDescriptor(iconExe, descriptor)
            && File.Exists(iconExe))
        {
            return iconExe;
        }

        if (entry.GetValue("InstallLocation") is not string installLocation
            || string.IsNullOrWhiteSpace(installLocation))
        {
            return null;
        }

        foreach (var relative in descriptor.InstallExeNames)
        {
            try
            {
                var candidate = Path.Combine(installLocation.Trim(), relative);
                if (File.Exists(candidate)) return candidate;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
            }
        }

        return null;
    }

    private static bool BelongsToDescriptor(string executable, EditorDescriptor descriptor)
    {
        try
        {
            var fileName = Path.GetFileName(executable);
            return descriptor.InstallExeNames.Any(name =>
                string.Equals(Path.GetFileName(name), fileName,
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static string? FindAppPathsTarget(string executableName)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var key = root.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\App Paths\\" + executableName);
                if (key?.GetValue(null) is string value && value.Trim().Length > 0) return value;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or IOException or ObjectDisposedException)
            {
            }
        }

        return null;
    }

    public static bool TryParseCommandExe(string? command, [NotNullWhen(true)] out string? executable)
    {
        executable = null;
        var trimmed = command?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return false;
        var token = trimmed.StartsWith('"')
            ? trimmed.IndexOf('"', 1) is > 1 and var closing ? trimmed[1..closing] : null
            : ExtractUnquotedExecutable(trimmed);
        return token is not null && TryNormalizeExecutable(token, out executable);
    }

    public static bool TryParseDisplayIcon(string? displayIcon, [NotNullWhen(true)] out string? executable)
    {
        executable = null;
        var trimmed = displayIcon?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return false;
        var token = trimmed.StartsWith('"')
            ? trimmed.IndexOf('"', 1) is > 1 and var closing ? trimmed[1..closing] : null
            : trimmed.LastIndexOf(',') is > 0 and var comma ? trimmed[..comma] : trimmed;
        return token is not null && TryNormalizeExecutable(token, out executable);
    }

    private static string? ExtractUnquotedExecutable(string command)
    {
        for (var index = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
             index >= 0;
             index = command.IndexOf(".exe", index + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = index + 4;
            if (end >= command.Length) return command;
            if (command[end] is ' ' or '\t' or '"') return command[..end];
        }

        return null;
    }

    private static bool TryNormalizeExecutable(string token, [NotNullWhen(true)] out string? executable)
    {
        executable = null;
        var trimmed = token.Trim().Trim('"');
        if (trimmed.Length == 0 || trimmed.Contains('%')) return false;
        if (!trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
        executable = trimmed;
        return true;
    }

    private static string? FirstExisting(params string?[] paths)
    {
        foreach (var path in paths)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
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
