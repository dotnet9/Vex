using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeWF.Toolkit.Logging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Vex.Serialization;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record DraftEntry(string? FilePath, string Markdown, DateTime SavedAt)
{
    internal string? StorageName { get; init; }
}

public sealed class AutoSaveDraftService
{
    private static readonly object CommitLock = new();
    private readonly string _draftsDirectory;

    public AutoSaveDraftService(string draftsDirectory)
    {
        _draftsDirectory = draftsDirectory;
    }

    public string SessionId { get; } = Guid.NewGuid().ToString("N");
    internal AutoSaveDraftService CreateSession() => new(_draftsDirectory);
    private string _untitledId = Guid.NewGuid().ToString("N");

    internal void NextUntitled() => _untitledId = Guid.NewGuid().ToString("N");

    public async Task SaveDraftAsync(string? filePath, string markdown)
    {
        Directory.CreateDirectory(_draftsDirectory);
        var entry = new DraftEntry(filePath ?? string.Empty, markdown, DateTime.Now);
        var payload = JsonSerializer.Serialize(new DraftPayload
        {
            SessionId = SessionId,
            FilePath = entry.FilePath ?? string.Empty,
            Markdown = entry.Markdown,
            SavedAtTicks = entry.SavedAt.Ticks,
        }, VexJsonContext.Default.DraftPayload);
        var target = Path.Combine(_draftsDirectory, BuildDraftFileName(filePath));
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, payload, new UTF8Encoding(false));
            lock (CommitLock) File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public DraftEntry? TryReadDraft(string? filePath, string? excludingContent = null)
    {
        var own = BuildDraftFileName(filePath);
        return ListDrafts().Where(entry => entry.Markdown != excludingContent && SameDocument(entry.FilePath, filePath))
            .OrderByDescending(entry => entry.StorageName == own).FirstOrDefault();
    }

    private static bool SameDocument(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
            return string.IsNullOrEmpty(left) && string.IsNullOrEmpty(right);
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    public void ClearDraft(string? filePath) => Delete(BuildDraftFileName(filePath), null);

    public void DeleteEntry(DraftEntry entry)
    {
        if (entry.StorageName is { } name) Delete(name, entry);
    }

    private void Delete(string name, DraftEntry? expected)
    {
        var path = Path.Combine(_draftsDirectory, name);
        try
        {
            lock (CommitLock)
            {
                if (File.Exists(path) && (expected is null || Read(path) == expected))
                    File.Delete(path);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Logger.Warn($"[Draft.Delete] {error.Message}", error);
        }
    }

    private static DraftEntry? Read(string path)
    {
        try
        {
            var payload = JsonSerializer.Deserialize(File.ReadAllText(path), VexJsonContext.Default.DraftPayload);
            if (payload is null || payload.Markdown is null) return null;
            var file = string.IsNullOrEmpty(payload.FilePath) ? null : Path.GetFullPath(payload.FilePath);
            return new DraftEntry(file, payload.Markdown, new DateTime(payload.SavedAtTicks))
            {
                StorageName = Path.GetFileName(path)
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            Logger.Warn($"[Draft.Read] {error.Message}", error);
            return null;
        }
    }

    public IReadOnlyList<DraftEntry> ListDrafts()
    {
        if (!Directory.Exists(_draftsDirectory)) return [];
        try
        {
            return Directory.EnumerateFiles(_draftsDirectory, "*.draft.json")
                .Select(Read).OfType<DraftEntry>().OrderByDescending(entry => entry.SavedAt).ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Logger.Warn($"[Draft.List] {error.Message}", error);
            return [];
        }
    }

    private string BuildDraftFileName(string? filePath)
    {
        var identity = string.IsNullOrEmpty(filePath) ? _untitledId : Path.GetFullPath(filePath);
        if (OperatingSystem.IsWindows()) identity = identity.ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        return $"{hash}.{SessionId}.draft.json";
    }
}
