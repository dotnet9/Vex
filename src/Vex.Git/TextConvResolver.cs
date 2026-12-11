using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace Vex.Git;

/// <summary>
/// git textconv 外部转换（可选增强）：按仓库 .gitattributes 的 diff=&lt;driver&gt; 映射，
/// 经系统 git config 取 diff.&lt;driver&gt;.textconv 命令，把文件内容落临时文件执行命令、取 stdout 文本。
/// 最佳努力口径：未装 git / 无映射 / 命令超时或失败一律返回 null，由调用方回落内置提取器——绝不阻断。
/// 命令解析按 (仓库, driver) 缓存（git config 读取有进程开销；运行中改动配置需重启应用生效）。
/// </summary>
public static class TextConvResolver
{
    private static readonly ConcurrentDictionary<string, string?> CommandCache = new(StringComparer.Ordinal);

    /// <summary>解析结果：Command = 配置的 textconv 命令（null = 未配置）；Disabled = 路径被 -diff 显式标记为不对比。</summary>
    public readonly record struct Resolution(string? Command, bool Disabled)
    {
        public bool HasCommand => Command is not null;
    }

    /// <summary>解析路径的 textconv 配置（含 .gitattributes 映射与 git config 命令两级）。</summary>
    public static Resolution Resolve(string repoRoot, string path)
    {
        var driver = ResolveDriver(repoRoot, path);
        if (driver is null) return new(null, false);
        if (driver.Length == 0) return new(null, Disabled: true); // -diff：git 口径的二进制（不对比）
        return new(ResolveCommand(repoRoot, driver), false);
    }

    /// <summary>命中命令且执行成功返回文本；命令为空/执行失败返回 null（区分"空内容"返回空串）。</summary>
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
            try { File.Delete(tempFile); } catch { /* 清理失败不影响结果 */ }
        }
    }

    // ===== .gitattributes 映射解析（末次命中生效，git 同口径）=====

    /// <summary>返回 driver 名；"" = 命中 -diff（禁用）；null = 无映射。仅支持 "*.ext" 与精确路径两种模式，复杂 glob 忽略（回落内置）。</summary>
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
                // 末次命中覆盖前面的行；显式 diff= 优先于 -diff（git 语义近似）
                var diff = attributes.FirstOrDefault(a => a.StartsWith("diff=", StringComparison.Ordinal));
                matched = diff is not null ? diff["diff=".Length..] : (attributes.Contains("-diff") ? string.Empty : matched);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[TextConvResolver] {ex}", ex);
            // 读取失败按无映射处理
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

    // ===== git config 命令解析（缓存）=====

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
                return null; // 未装 git 等环境缺失：缓存 null，走内置提取
            }
        });
    }

    private static string Key(string repoRoot, string driver) => repoRoot + "\n" + driver;

    // ===== 命令执行 =====

    /// <summary>执行 textconv：命令词法拆分（双引号内空格不切分），临时文件路径追加为末参，UTF-8 stdout 为文本。
    /// 不支持 shell 管道/重定向（此类配置解析失败回落内置）。30s 超时强杀。</summary>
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
            // stderr 异步排空，避免缓冲区写满与 stdout 同步读互锁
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
            // 命令不存在/执行异常：回落内置提取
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
