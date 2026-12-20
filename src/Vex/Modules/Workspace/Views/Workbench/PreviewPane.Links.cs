using System;
using System.Collections.Generic;
using AwAUI.Mvvm;
using AwAUI.Platform;
using AwAUI.UI;
using StreamMark.AwAUI;
using StreamMark.AwAUI.Selection;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class PreviewPane
{
    private sealed record ReaderLink(string Url, string Text, string Position);
    private readonly State<ReaderLink?> _linkMenu = new((ReaderLink?)null);
    private readonly List<ISelectionHost> _readers = [];

    private void RegisterReader(MarkdownView view)
    {
        _readers.RemoveAll(host => host.Root is null);
        if (!_readers.Contains(view)) _readers.Add(view);
    }

    private void ReaderPointerDown(PointerEvent e)
    {
        if (Vm.IsGuiding || e.Button != PointerButtons.Right || Root is null) return;
        foreach (var reader in _readers)
        {
            if (reader.Root != Root || reader.HostElement?.GetBoundingClientRect().Contains(e.Position) != true) continue;
            if (MarkdownLinkHitTest.At(reader, e.Position) is not { } link) continue;
            e.PreventDefault();
            e.StopPropagation();
            var x = Math.Clamp(e.Position.X, 8, Math.Max(8, Root.ViewportSize.Width - 262));
            var y = Math.Clamp(e.Position.Y, 8, Math.Max(8, Root.ViewportSize.Height - 86));
            _linkMenu.Value = new(link.Url, link.Text, FormattableString.Invariant($"position:fixed;left:{x}px;top:{y}px;"));
            return;
        }
    }

    private void ReaderKeyDown(KeyEvent e)
    {
        if (e.Key != "Escape" || _linkMenu.Peek() is null) return;
        e.StopPropagation();
        e.PreventDefault();
        CloseReaderMenu();
    }

    private void CloseReaderMenu() => _linkMenu.Value = null;

    private void OpenReaderLink()
    {
        if (_linkMenu.Peek() is not { } link) return;
        CloseReaderMenu();
        Vm.OpenMarkdownLink(link.Url, link.Text);
    }

    private async void CopyReaderLink()
    {
        if (_linkMenu.Peek() is not { } link) return;
        CloseReaderMenu();
        try
        {
            if (Root?.Host?.Window.Clipboard is { } clipboard && await clipboard.SetTextAsync(link.Url))
                Vm.SetStatus(T(VexL.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Reader.CopyLink] {error.Message}", error);
        }
    }
}
