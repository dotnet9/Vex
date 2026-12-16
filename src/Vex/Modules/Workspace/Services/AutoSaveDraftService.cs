using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record DraftEntry(string FilePath, string Markdown, DateTime SavedAt);

public sealed class AutoSaveDraftService
{
    private readonly string _draftsDirectory;

    public AutoSaveDraftService(string draftsDirectory)
    {
        _draftsDirectory = draftsDirectory;
    }

    public string SessionId { get; } = Guid.NewGuid().ToString("N");

    public async Task SaveDraftAsync(string? filePath, string markdown)
    {
        Directory.CreateDirectory(_draftsDirectory);
        var entry = new DraftEntry(filePath ?? string.Empty, markdown, DateTime.Now);
        var payload = JsonSerializer.Serialize(new DraftPayload
        {
            SessionId = SessionId,
            FilePath = entry.FilePath,
            Markdown = entry.Markdown,
            SavedAtTicks = entry.SavedAt.Ticks,
        });
        var target = Path.Combine(_draftsDirectory, BuildDraftFileName(filePath));
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, payload, new UTF8Encoding(false));
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public DraftEntry? TryReadDraft(string? filePath)
    {
        var target = Path.Combine(_draftsDirectory, BuildDraftFileName(filePath));
        if (!File.Exists(target))
        {
            return null;
        }
        try
        {
            var payload = JsonSerializer.Deserialize<DraftPayload>(File.ReadAllText(target));
            if (payload is null)
            {
                return null;
            }
            return new DraftEntry(
                string.IsNullOrEmpty(payload.FilePath) ? null : payload.FilePath,
                payload.Markdown ?? string.Empty,
                new DateTime(payload.SavedAtTicks));
        }
        catch (IOException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void ClearDraft(string? filePath)
    {
        var target = Path.Combine(_draftsDirectory, BuildDraftFileName(filePath));
        try
        {
            if (File.Exists(target))
            {
                File.Delete(target);
            }
        }
        catch (IOException)
        {
        }
    }

    public IReadOnlyList<DraftEntry> ListDrafts()
    {
        if (!Directory.Exists(_draftsDirectory))
        {
            return [];
        }
        var entries = new List<DraftEntry>();
        foreach (var file in Directory.EnumerateFiles(_draftsDirectory, "*.draft.json"))
        {
            try
            {
                var payload = JsonSerializer.Deserialize<DraftPayload>(File.ReadAllText(file));
                if (payload is null)
                {
                    continue;
                }
                entries.Add(new DraftEntry(
                    string.IsNullOrEmpty(payload.FilePath) ? null : payload.FilePath,
                    payload.Markdown ?? string.Empty,
                    new DateTime(payload.SavedAtTicks)));
            }
            catch (IOException)
            {
            }
            catch (JsonException)
            {
            }
        }
        return entries;
    }

    private string BuildDraftFileName(string? filePath)
    {
        var identity = string.IsNullOrEmpty(filePath) ? "untitled" : filePath;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        return hash + ".draft.json";
    }

    private sealed class DraftPayload
    {
        public string SessionId { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string Markdown { get; set; } = string.Empty;
        public long SavedAtTicks { get; set; }
    }
}
