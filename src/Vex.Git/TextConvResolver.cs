using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace Vex.Git;

public static class TextConvResolver
{
    private static readonly ConcurrentDictionary<string, string?> CommandCache = new(StringComparer.Ordinal);

        public readonly record struct Resolution(string? Command, bool Disabled)
    {
        public bool HasCommand => Command is not null;
    }

        public static Resolution Resolve(string repoRoot, string path)
    {
        var driver = ResolveDriver(repoRoot, path);
        if (driver is null) return new(null, false);
        if (driver.Length == 0) return new(null, Disabled: true); 
        return new(ResolveCommand(repoRoot, driver), false);
    }

        public static string? TryConvert(string? command, Stream content)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        using var memory = new MemoryStream();
        content.CopyTo(memory);
        var bytes = memory.ToArray();
        if (bytes.Length == 0) return string.Empty;

        var tempFile = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "vex-textconv-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(tempFile, bytes);
            return RunCommand(command, tempFile);
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[TextConvResolver] {ex}", ex);
            return null;
        }
        finally
        {
            try { File.Delete(tempFile); }
            catch (Exception error) { CodeWF.Toolkit.Logging.Logger.Warn($"[TextConv.Cleanup] {error.Message}", error); }
        }
    }

    

        private static string? ResolveDriver(string repoRoot, string path)
    {
        string? matched = null;
        try
        {
            var attrsPath = System.IO.Path.Combine(repoRoot, ".gitattributes");
            if (!File.Exists(attrsPath)) return null;
            foreach (var raw in File.ReadAllLines(attrsPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                var separator = line.IndexOfAny([' ', '\t']);
                if (separator <= 0) continue;
                var pattern = line[..separator].Trim('"');
                var attributes = line[(separator + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (!MatchesPattern(pattern, path)) continue;
                
                var diff = attributes.FirstOrDefault(a => a.StartsWith("diff=", StringComparison.Ordinal));
                matched = diff is not null ? diff["diff=".Length..] : (attributes.Contains("-diff") ? string.Empty : matched);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[TextConvResolver] {ex}", ex);
            
        }
        return matched;
    }

    private static bool MatchesPattern(string pattern, string path)
    {
        if (pattern.Contains('*'))
        {
            if (!pattern.StartsWith("*.", StringComparison.Ordinal) || pattern.Contains('?') || pattern.Contains('[')) return false;
            return path.Replace('\\', '/').EndsWith(pattern[1..], PathComparison);
        }
        return string.Equals(pattern.Replace('\\', '/'), path.Replace('\\', '/'), PathComparison);
    }

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    

    private static string? ResolveCommand(string repoRoot, string driver)
    {
        return CommandCache.GetOrAdd(Key(repoRoot, driver), _ =>
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = $"config --get diff.{driver}.textconv",
                    WorkingDirectory = repoRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                if (process is null) return null;
                var output = process.StandardOutput.ReadToEnd().Trim();
                if (!process.WaitForExit(2000))
                {
                    process.Kill(entireProcessTree: true);
                    return null;
                }
                return process.ExitCode == 0 && output.Length > 0 ? output : null;
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[TextConvResolver] {ex}", ex);
                return null; 
            }
        });
    }

    private static string Key(string repoRoot, string driver) => repoRoot + "\n" + driver;

    

        private static string? RunCommand(string command, string file)
    {
        var tokens = Tokenize(command);
        if (tokens.Count == 0) return null;
        var arguments = string.Join(' ', tokens.Skip(1).Select(QuoteArgument)) + ' ' + QuoteArgument(file);
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = tokens[0],
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = System.IO.Path.GetTempPath(),
            });
            if (process is null) return null;
            
            var errorTask = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(30_000))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }
            return process.ExitCode == 0 && output.Length > 0 ? output : null;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[TextConvResolver] {ex}", ex);
            
            return null;
        }
    }

    private static List<string> Tokenize(string command)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        foreach (var ch in command)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }
            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (current.Length > 0) tokens.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(ch);
        }
        if (current.Length > 0) tokens.Add(current.ToString());
        return tokens;
    }

    private static string QuoteArgument(string argument) =>
        argument.Contains(' ') ? "\"" + argument + "\"" : argument;
}
