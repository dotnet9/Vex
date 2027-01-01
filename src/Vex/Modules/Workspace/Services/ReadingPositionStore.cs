using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed record ReadingPositionEntry(int Offset, long Sequence);

[JsonSerializable(typeof(Dictionary<string, ReadingPositionEntry>))]
internal partial class ReadingPositionJson : JsonSerializerContext;

public sealed class ReadingPositionStore
{
    private const int MaxEntries = 200;
    private const int FlushDelayMilliseconds = 1500;

    private readonly string _storePath;
    private readonly object _gate = new();
    private readonly bool _loadable;
    private Dictionary<string, ReadingPositionEntry> _positions = new();
    private bool _loaded;
    private long _sequence;
    private CancellationTokenSource? _flushDelay;

    public ReadingPositionStore() : this(DefaultPath())
    {
    }

    public ReadingPositionStore(string storePath)
    {
        _storePath = storePath;
        _loadable = !string.IsNullOrWhiteSpace(storePath);
    }

    private static string DefaultPath() => Path.Combine(Vex.Core.Services.VexData.Root, "reading-positions.json");

    public void Record(string filePath, int offset)
    {
        if (!_loadable || string.IsNullOrWhiteSpace(filePath) || offset < 0) return;
        lock (_gate)
        {
            EnsureLoaded();
            _positions[Normalize(filePath)] = new ReadingPositionEntry(offset, ++_sequence);
            while (_positions.Count > MaxEntries)
            {
                var oldest = _positions.Values.OrderBy(entry => entry.Sequence).First().Sequence;
                var key = _positions.First(pair => pair.Value.Sequence == oldest).Key;
                _positions.Remove(key);
            }
            ScheduleFlush();
        }
    }

    public int? TryRead(string filePath)
    {
        if (!_loadable || string.IsNullOrWhiteSpace(filePath)) return null;
        lock (_gate)
        {
            EnsureLoaded();
            return _positions.TryGetValue(Normalize(filePath), out var entry) ? entry.Offset : null;
        }
    }

    public void Remove(string filePath)
    {
        if (!_loadable || string.IsNullOrWhiteSpace(filePath)) return;
        lock (_gate)
        {
            EnsureLoaded();
            if (_positions.Remove(Normalize(filePath))) ScheduleFlush();
        }
    }

    public void Flush()
    {
        if (!_loadable) return;
        Dictionary<string, ReadingPositionEntry> snapshot;
        lock (_gate)
        {
            _flushDelay?.Cancel();
            _flushDelay = null;
            snapshot = new Dictionary<string, ReadingPositionEntry>(_positions);
        }
        WriteEntries(snapshot);
    }

    private void ScheduleFlush()
    {
        _flushDelay?.Cancel();
        var delay = new CancellationTokenSource();
        _flushDelay = delay;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(FlushDelayMilliseconds, delay.Token).ConfigureAwait(false);
                Flush();
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(_storePath)) return;
            var payload = JsonSerializer.Deserialize(File.ReadAllText(_storePath), ReadingPositionJson.Default.DictionaryStringReadingPositionEntry);
            if (payload is null) return;
            foreach (var pair in payload)
            {
                if (!_positions.ContainsKey(pair.Key)) _positions[pair.Key] = pair.Value;
                if (pair.Value.Sequence > _sequence) _sequence = pair.Value.Sequence;
            }
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ReadingPositions] {error}", error);
        }
    }

    private void WriteEntries(Dictionary<string, ReadingPositionEntry> entries)
    {
        try
        {
            var directory = Path.GetDirectoryName(_storePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var temporary = _storePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(entries, ReadingPositionJson.Default.DictionaryStringReadingPositionEntry));
                File.Move(temporary, _storePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[ReadingPositions] {error}", error);
        }
    }

    private static string Normalize(string path) => OperatingSystem.IsWindows()
        ? Path.GetFullPath(path).ToUpperInvariant()
        : Path.GetFullPath(path);
}
