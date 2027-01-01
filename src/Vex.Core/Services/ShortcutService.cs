using System;
using System.Collections.Generic;
using System.Linq;

namespace Vex.Core.Services;

public sealed class ShortcutService
{
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
    {
        ["edit.cut"] = "Ctrl+X",
        ["edit.copy"] = "Ctrl+C",
        ["edit.paste"] = "Ctrl+V",
        ["edit.selectall"] = "Ctrl+A",
        ["edit.undo"] = "Ctrl+Z",
        ["edit.redo"] = "Ctrl+Y",
        ["edit.bold"] = "Ctrl+B",
        ["edit.italic"] = "Ctrl+I",
        ["edit.strikethrough"] = "Ctrl+Shift+5",
        ["edit.highlight"] = "Ctrl+Shift+H",
        ["edit.superscript"] = "Ctrl+Shift+=",
        ["edit.subscript"] = "Ctrl+Shift+-",
        ["edit.heading1"] = "Ctrl+1",
        ["edit.heading2"] = "Ctrl+2",
        ["edit.heading3"] = "Ctrl+3",
        ["edit.heading4"] = "Ctrl+4",
        ["edit.heading5"] = "Ctrl+5",
        ["edit.heading6"] = "Ctrl+6",
        ["file.new"] = "Ctrl+N",
        ["file.open"] = "Ctrl+O",
        ["file.quick-open"] = "Ctrl+P",
        ["file.save"] = "Ctrl+S",
        ["file.save-as"] = "Ctrl+Shift+S",
        ["file.print"] = "Ctrl+Shift+P",
        ["file.close"] = "Ctrl+W",
        ["view.commands"] = "F1",
        ["view.find"] = "Ctrl+F",
        ["view.replace"] = "Ctrl+H",
        ["view.goto-line"] = "Ctrl+G",
        ["view.present"] = "F6",
        ["view.focus"] = "F8",
        ["file.new-window"] = "Ctrl+Shift+N",
        ["file.copy-plain"] = "Ctrl+Shift+C",
        ["view.fullscreen"] = "F11",
        ["view.quick-note"] = "F9",
        ["view.escape"] = "Escape",
    };

    private readonly object _gate = new();
    private readonly Dictionary<string, string> _overrides = new(StringComparer.Ordinal);

    public int Version { get; private set; }

    public event Action? Changed;

    public string GestureOf(string commandKey)
    {
        lock (_gate)
        {
            if (_overrides.TryGetValue(commandKey, out var overridden))
            {
                return overridden;
            }
            return Defaults.TryGetValue(commandKey, out var gesture) ? gesture : string.Empty;
        }
    }

    public IReadOnlyDictionary<string, string> SnapshotOverrides()
    {
        lock (_gate)
        {
            return new Dictionary<string, string>(_overrides);
        }
    }

    public void Load(IEnumerable<KeyValuePair<string, string>> overrides)
    {
        lock (_gate)
        {
            _overrides.Clear();
            foreach (var pair in overrides)
            {
                if (Defaults.ContainsKey(pair.Key) && pair.Value.Length > 0)
                {
                    _overrides[pair.Key] = pair.Value;
                }
            }
            Touch();
        }
    }

    public bool TryRebind(string commandKey, string gesture)
    {
        gesture = gesture.Trim();
        lock (_gate)
        {
            if (!Defaults.ContainsKey(commandKey)) return false;
            if (gesture.Length == 0)
            {
                if (_overrides.Remove(commandKey)) Touch();
                return true;
            }
            if (string.Equals(GestureOf(commandKey), gesture, StringComparison.Ordinal)) return true;
            if (IsTaken(commandKey, gesture)) return false;
            _overrides[commandKey] = gesture;
            Touch();
            return true;
        }
    }

    public string? ConflictingCommand(string commandKey, string gesture)
    {
        gesture = gesture.Trim();
        if (gesture.Length == 0) return null;
        lock (_gate)
        {
            foreach (var pair in Defaults)
            {
                if (pair.Key != commandKey && string.Equals(Effective(pair.Key), gesture, StringComparison.Ordinal))
                {
                    return pair.Key;
                }
            }
            return null;
        }
    }

    public void Reset(string commandKey)
    {
        lock (_gate)
        {
            if (_overrides.Remove(commandKey)) Touch();
        }
    }

    public void ResetAll()
    {
        lock (_gate)
        {
            if (_overrides.Count == 0) return;
            _overrides.Clear();
            Touch();
        }
    }

    private string Effective(string commandKey)
    {
        return _overrides.TryGetValue(commandKey, out var overridden) ? overridden
            : Defaults.TryGetValue(commandKey, out var gesture) ? gesture : string.Empty;
    }

    private bool IsTaken(string commandKey, string gesture)
    {
        foreach (var pair in Defaults)
        {
            if (pair.Key != commandKey && string.Equals(Effective(pair.Key), gesture, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private void Touch()
    {
        Version++;
        Changed?.Invoke();
    }
}
