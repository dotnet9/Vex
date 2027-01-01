using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Vex.Core.Services;

public sealed record QuickNoteCard(string TimestampText, string Content);

public interface IGlobalHotkey : IDisposable
{
    bool TryRegister(string gesture);
    void Unregister();
    event Action? Pressed;
}

public sealed class NullGlobalHotkey : IGlobalHotkey
{
    public event Action? Pressed { add { } remove { } }

    public bool TryRegister(string gesture) => false;

    public void Unregister()
    {
    }

    public void Dispose()
    {
    }
}

public sealed class QuickNoteService
{
    private const string CardHeaderStart = "## ";

    private readonly string _filePath;
    private readonly object _gate = new();

    public QuickNoteService(string filePath)
    {
        _filePath = filePath;
    }

    public string FilePath => _filePath;

    public bool Append(string content, DateTime? timestamp = null)
    {
        var text = content.Trim();
        if (text.Length == 0) return false;
        var moment = timestamp ?? DateTime.Now;
        var card = CardHeaderStart
            + moment.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            + "\n"
            + text.Replace("\r\n", "\n").TrimEnd()
            + "\n\n";
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_filePath) ?? ".");
                File.AppendAllText(_filePath, card, new UTF8Encoding(false));
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[QuickNote] {error.Message}", error);
                return false;
            }
        }
    }

    public IReadOnlyList<QuickNoteCard> ReadAll()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_filePath)) return [];
                return ParseCards(File.ReadAllText(_filePath));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[QuickNote] {error.Message}", error);
                return [];
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[QuickNote] {error.Message}", error);
            }
        }
    }

    public static IReadOnlyList<QuickNoteCard> ParseCards(string content)
    {
        var cards = new List<QuickNoteCard>();
        var lines = content.Replace("\r\n", "\n").Split('\n');
        string? stamp = null;
        var body = new StringBuilder();
        foreach (var line in lines)
        {
            if (line.StartsWith(CardHeaderStart, StringComparison.Ordinal))
            {
                if (stamp is not null) cards.Add(new QuickNoteCard(stamp, body.ToString().TrimEnd()));
                stamp = line[CardHeaderStart.Length..].Trim();
                body.Clear();
            }
            else if (stamp is not null)
            {
                body.AppendLine(line);
            }
        }
        if (stamp is not null) cards.Add(new QuickNoteCard(stamp, body.ToString().TrimEnd()));
        return cards;
    }
}
