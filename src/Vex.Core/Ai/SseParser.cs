using System.Text;

namespace Vex.Core.Ai;

public sealed class SseParser
{
    private readonly StringBuilder _pending = new();
    private readonly List<string> _dataLines = [];

    public IReadOnlyList<string> Feed(string chunk)
    {
        var events = new List<string>();
        _pending.Append(chunk);
        while (TryTakeLine(out var line))
        {
            ProcessLine(line, events);
        }
        return events;
    }

    public IReadOnlyList<string> Flush()
    {
        var events = new List<string>();
        if (_pending.Length > 0)
        {
            var line = _pending.ToString();
            _pending.Clear();
            ProcessLine(line, events);
        }
        Dispatch(events);
        return events;
    }

    private void ProcessLine(string line, List<string> events)
    {
        if (line.Length == 0)
        {
            Dispatch(events);
            return;
        }
        if (line[0] == ':') return;
        if (line.StartsWith("data:", StringComparison.Ordinal))
        {
            var payload = line[5..];
            _dataLines.Add(payload.StartsWith(' ') ? payload[1..] : payload);
        }
    }

    private void Dispatch(List<string> events)
    {
        if (_dataLines.Count == 0) return;
        events.Add(string.Join("\n", _dataLines));
        _dataLines.Clear();
    }

    private bool TryTakeLine(out string line)
    {
        for (var i = 0; i < _pending.Length; i++)
        {
            var c = _pending[i];
            if (c != '\r' && c != '\n') continue;
            line = _pending.ToString(0, i);
            _pending.Remove(0, i + 1);
            if (c == '\r' && _pending.Length > 0 && _pending[0] == '\n') _pending.Remove(0, 1);
            return true;
        }
        line = string.Empty;
        return false;
    }
}
