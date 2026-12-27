using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using AwAUI;
using CodeWF.Toolkit.Logging;

namespace Vex.Modules.Workspace.Services;

public readonly record struct DiffTokenPiece(string CssClass, string Text);

internal readonly record struct MonarchSpan(int Start, int Length, int Kind);

public sealed class GitDiffHighlighter
{
    private const string PlainClass = "tk";
    private readonly Dictionary<string, object> _sessions = [];
    private readonly Dictionary<int, string> _classes = [];
    private string? _language;
    private object? _session;

    public void SetSource(string? path)
    {
        var language = MonarchBridge.ResolveLanguage(path);
        if (string.Equals(_language, language, StringComparison.Ordinal)) return;
        _language = language;
        _session = null;
        _classes.Clear();
        if (language is null || !MonarchBridge.Shared.IsBound) return;
        if (_sessions.TryGetValue(language, out var cached))
        {
            _session = cached;
            return;
        }
        if (MonarchBridge.Shared.TryCreateSession(language, out var session))
        {
            _sessions[language] = session;
            _session = session;
        }
    }

    public DiffTokenPiece[][] TokenizeLines(IReadOnlyList<string> lines)
    {
        var result = new DiffTokenPiece[lines.Count][];
        if (lines.Count == 0) return result;
        if (_session is null)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                result[i] = PlainPieces(lines[i]);
            }
            return result;
        }
        var spans = MonarchBridge.Shared.Tokenize(_session, string.Join('\n', lines), lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            result[i] = i < spans.Length ? PiecesFor(lines[i], spans[i]) : PlainPieces(lines[i]);
        }
        return result;
    }

    public string BuildTokenCss(bool isDark) => MonarchBridge.Shared.BuildColorsCss(isDark);

    private DiffTokenPiece[] PiecesFor(string line, MonarchSpan[] spans)
    {
        var pieces = new List<DiffTokenPiece>(spans.Length + 1);
        var cursor = 0;
        foreach (var span in spans)
        {
            var start = Math.Min(span.Start, line.Length);
            var end = Math.Min(start + span.Length, line.Length);
            if (start > cursor) Push(pieces, line[cursor..start], PlainClass);
            if (end > start) Push(pieces, line[start..end], ClassOf(span.Kind));
            if (end > cursor) cursor = end;
        }
        if (cursor < line.Length) Push(pieces, line[cursor..], PlainClass);
        if (pieces.Count == 0) pieces.Add(new DiffTokenPiece(PlainClass, line));
        return pieces.ToArray();
    }

    private static void Push(List<DiffTokenPiece> pieces, string text, string css)
    {
        if (text.Length == 0) return;
        if (pieces.Count > 0 && pieces[^1].CssClass == css)
        {
            pieces[^1] = new DiffTokenPiece(css, pieces[^1].Text + text);
        }
        else
        {
            pieces.Add(new DiffTokenPiece(css, text));
        }
    }

    private string ClassOf(int kind)
    {
        if (_classes.TryGetValue(kind, out var css)) return css;
        var name = MonarchBridge.Shared.KindName(kind);
        css = name.Length > 0 ? "tk-" + name : PlainClass;
        _classes[kind] = css;
        return css;
    }

    private static DiffTokenPiece[] PlainPieces(string line) =>
        line.Length == 0 ? [] : [new DiffTokenPiece(PlainClass, line)];
}

internal sealed class MonarchBridge
{
    private static readonly Dictionary<string, string> LanguageByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "csharp",
        [".csx"] = "csharp",
        [".js"] = "javascript",
        [".mjs"] = "javascript",
        [".cjs"] = "javascript",
        [".jsx"] = "javascript",
        [".ts"] = "typescript",
        [".tsx"] = "typescript",
        [".mts"] = "typescript",
        [".cts"] = "typescript",
        [".json"] = "json",
        [".md"] = "markdown",
        [".markdown"] = "markdown",
        [".xml"] = "xml",
        [".xaml"] = "xml",
        [".axaml"] = "xml",
        [".csproj"] = "xml",
        [".props"] = "xml",
        [".targets"] = "xml",
        [".config"] = "xml",
        [".resx"] = "xml",
        [".nuspec"] = "xml",
        [".svg"] = "xml",
        [".html"] = "html",
        [".htm"] = "html",
        [".razor"] = "html",
        [".cshtml"] = "html",
        [".css"] = "css",
        [".scss"] = "scss",
        [".less"] = "less",
        [".py"] = "python",
        [".pyw"] = "python",
        [".ps1"] = "powershell",
        [".psm1"] = "powershell",
        [".psd1"] = "powershell",
        [".sh"] = "shell",
        [".bash"] = "shell",
        [".zsh"] = "shell",
        [".bat"] = "bat",
        [".cmd"] = "bat",
        [".yaml"] = "yaml",
        [".yml"] = "yaml",
        [".toml"] = "toml",
        [".sql"] = "sql",
        [".go"] = "go",
        [".rs"] = "rust",
        [".java"] = "java",
        [".rb"] = "ruby",
        [".php"] = "php",
        [".cpp"] = "cpp",
        [".cc"] = "cpp",
        [".cxx"] = "cpp",
        [".hpp"] = "cpp",
        [".hh"] = "cpp",
        [".c"] = "c",
        [".h"] = "c",
        [".swift"] = "swift",
        [".kt"] = "kotlin",
        [".kts"] = "kotlin",
        [".lua"] = "lua",
        [".dart"] = "dart",
    };

    public static MonarchBridge Shared { get; } = new();

    public bool IsBound { get; }

    private readonly object? _shared;
    private readonly MethodInfo? _supports;
    private readonly MethodInfo? _create;
    private readonly MethodInfo? _update;
    private readonly PropertyInfo? _start;
    private readonly PropertyInfo? _length;
    private readonly PropertyInfo? _kind;
    private readonly MethodInfo? _colorGet;
    private readonly Dictionary<bool, string> _colorCss = [];
    private readonly Dictionary<int, string> _kindNames = [];

    [UnconditionalSuppressMessage("Trimming", "IL2025")]
    [UnconditionalSuppressMessage("Trimming", "IL2075")]
    [UnconditionalSuppressMessage("Trimming", "IL2026")]
    [UnconditionalSuppressMessage("Trimming", "IL2065")]
    private MonarchBridge()
    {
        try
        {
            var assembly = typeof(AwA.Arc.ArcHighlighting).Assembly;
            var highlighterType = assembly.GetType("AwA.Arc.MonarchCodeHighlighter", false);
            _shared = highlighterType?.GetProperty("Shared", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            _supports = highlighterType?.GetMethod("SupportsLanguage", [typeof(string)]);
            _create = highlighterType?.GetMethod("CreateSession", [typeof(string)]);
            if (_shared is null || _supports is null || _create is null) return;
            _update = _create.ReturnType.GetMethod("Update", [typeof(string)]);
            if (_update is null) return;
            var spanType = _update.ReturnType.GetGenericArguments()[0].GetGenericArguments()[0];
            _start = spanType.GetProperty("Start");
            _length = spanType.GetProperty("Length");
            _kind = spanType.GetProperty("Kind");
            if (_start is null || _length is null || _kind is null) return;
            var colorsType = spanType.Assembly.GetType("AwA.Arc.CodeBlockSyntaxColors", false);
            _colorGet = colorsType?.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, [_kind.PropertyType, typeof(bool)]);
            if (_colorGet is null) return;
            IsBound = true;
        }
        catch (Exception error)
        {
            Logger.Warn("[GitDiffHighlighter] monarch bridge bind failed", error);
        }
    }

    public static string? ResolveLanguage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var extension = Path.GetExtension(path);
        return extension.Length > 0 && LanguageByExtension.TryGetValue(extension, out var language) ? language : null;
    }

    public bool TryCreateSession(string language, [NotNullWhen(true)] out object? session)
    {
        session = null;
        if (!IsBound) return false;
        try
        {
            if (_supports!.Invoke(_shared, [language]) is not true) return false;
            session = _create!.Invoke(_shared, [language]);
            return session is not null;
        }
        catch (Exception error)
        {
            Logger.Warn("[GitDiffHighlighter] create session failed: " + language, error);
            return false;
        }
    }

    public MonarchSpan[][] Tokenize(object session, string code, int expectedLines)
    {
        var lines = new MonarchSpan[expectedLines][];
        try
        {
            if (_update!.Invoke(session, [code]) is not IEnumerable rows) return lines;
            var index = 0;
            foreach (var row in rows)
            {
                if (index >= expectedLines) break;
                lines[index++] = ReadSpans(row as IEnumerable);
            }
        }
        catch (Exception error)
        {
            Logger.Warn("[GitDiffHighlighter] tokenize failed", error);
        }
        return lines;
    }

    public string KindName(int kind)
    {
        if (_kindNames.TryGetValue(kind, out var name)) return name;
        name = string.Empty;
        if (_kind is { } kindProperty)
        {
            try
            {
                name = Enum.GetName(kindProperty.PropertyType, kind)?.ToLowerInvariant() ?? string.Empty;
            }
            catch (Exception error)
            {
                Logger.Warn("[GitDiffHighlighter] kind name resolve failed: " + kind, error);
            }
        }
        _kindNames[kind] = name;
        return name;
    }

    [UnconditionalSuppressMessage("AOT", "IL3050")]
    public string BuildColorsCss(bool isDark)
    {
        if (_colorCss.TryGetValue(isDark, out var cached)) return cached;
        if (_kind is not { } kindProperty) return string.Empty;
        var kindType = kindProperty.PropertyType;
        var css = new StringBuilder();
        try
        {
            var underlying = Enum.GetValuesAsUnderlyingType(kindType);
            foreach (var value in underlying)
            {
                var boxed = Enum.ToObject(kindType, value);
                var name = Enum.GetName(kindType, boxed);
                if (name is null) continue;
                if (_colorGet!.Invoke(null, [boxed, isDark]) is not Color color) continue;
                css.Append(".git-diff .tk-").Append(name.ToLowerInvariant())
                    .Append(" { color: ").Append(ToHex(color)).Append("; }");
            }
        }
        catch (Exception error)
        {
            Logger.Warn("[GitDiffHighlighter] color css build failed", error);
            return string.Empty;
        }
        var result = css.ToString();
        _colorCss[isDark] = result;
        return result;
    }

    private MonarchSpan[] ReadSpans(IEnumerable? spans)
    {
        if (spans is null) return [];
        var list = new List<MonarchSpan>();
        foreach (var boxed in spans)
        {
            if (boxed is null) continue;
            var start = (int)_start!.GetValue(boxed)!;
            var length = (int)_length!.GetValue(boxed)!;
            var kind = Convert.ToInt32(_kind!.GetValue(boxed));
            list.Add(new MonarchSpan(start, length, kind));
        }
        return list.ToArray();
    }

    private static string ToHex(Color color) => string.Create(CultureInfo.InvariantCulture, $"#{ToByte(color.R):x2}{ToByte(color.G):x2}{ToByte(color.B):x2}");

    private static byte ToByte(float channel) => (byte)Math.Clamp((int)MathF.Round(channel * 255f), 0, 255);
}
