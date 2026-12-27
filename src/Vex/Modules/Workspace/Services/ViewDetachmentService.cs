using System;
using System.Collections.Generic;

namespace Vex.Modules.Workspace.Services;

public sealed record ViewDetachmentRequest(string Slot, string Title);

public interface IViewDetachmentWindow
{
    string Slot { get; }

    void Activate();

    void Close();

    event Action? Closed;
}

public sealed class ViewDetachmentService
{
    public const string ReadSlot = "read";

    public const string MapSlot = "map";

    private readonly Dictionary<string, IViewDetachmentWindow> _windows = new();

    public Func<ViewDetachmentRequest, IViewDetachmentWindow?>? HostFactory { get; set; }

    public event Action? Changed;

    public static string SlotFor(string layout) => layout switch
    {
        ReadSlot => ReadSlot,
        MapSlot => MapSlot,
        _ => string.Empty,
    };

    public static bool IsDetachable(string layout) => SlotFor(layout).Length > 0;

    public static string WindowKey(string slot) => "detached-view:" + slot;

    public bool IsDetached(string slot) => _windows.ContainsKey(slot);

    public bool Detach(string slot, string title)
    {
        if (slot is not (ReadSlot or MapSlot)) return false;
        if (_windows.TryGetValue(slot, out var existing))
        {
            existing.Activate();
            return true;
        }
        if (HostFactory is null) return false;
        var host = HostFactory(new ViewDetachmentRequest(slot, title));
        if (host is null) return false;
        _windows[slot] = host;
        host.Closed += () =>
        {
            if (_windows.TryGetValue(slot, out var current) && ReferenceEquals(current, host)) Return(slot);
        };
        RaiseChanged();
        return true;
    }

    public bool Return(string slot)
    {
        if (!_windows.Remove(slot, out var host)) return false;
        try
        {
            host.Close();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Detachment] {error}", error);
        }
        RaiseChanged();
        return true;
    }

    public void AutoReturnExcept(string layout)
    {
        var keep = SlotFor(layout);
        if (keep.Length == 0)
        {
            ReturnAll();
            return;
        }
        foreach (var slot in new List<string>(_windows.Keys))
        {
            if (slot != keep) Return(slot);
        }
    }

    public void ReturnAll()
    {
        foreach (var slot in new List<string>(_windows.Keys))
        {
            Return(slot);
        }
    }

    private void RaiseChanged() => Changed?.Invoke();
}
