using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
    private static readonly KeyGesture ReaderCopyGesture = KeyGesture.Parse("Ctrl+C");
    private static readonly KeyGesture ReaderSelectAllGesture = KeyGesture.Parse("Ctrl+A");

    public static Func<string?>? ReaderSelectionCopyQuery;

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
        if (TablePreview.Peek() is not null)
        {
            if (e.Key == "Escape")
            {
                e.StopPropagation();
                e.PreventDefault();
                CloseTablePreview();
            }
            return;
        }
        if (_linkMenu.Peek() is not null && e.Key == "Escape")
        {
            e.StopPropagation();
            e.PreventDefault();
            CloseReaderMenu();
            return;
        }
        if (!Vm.IsGuiding && _readers.Any(reader => reader.Root == Root))
        {
            if (e.Matches(ReaderCopyGesture))
            {
                if (_view?.SelectionController.GetSelectedText() is not { Length: > 0 } text) return;
                e.StopPropagation();
                e.PreventDefault();
                _ = CopyReaderSelectionAsync(text);
                return;
            }
            if (e.Matches(ReaderSelectAllGesture))
            {
                e.StopPropagation();
                e.PreventDefault();
                RenderedSelectionHighlights.Apply(_view!, true);
                return;
            }
            if (e.Key == "Escape" && _view is { } view && !view.Selection.IsEmpty)
            {
                e.StopPropagation();
                e.PreventDefault();
                RenderedSelectionHighlights.Apply(view, false);
            }
        }
    }

    private async Task CopyReaderSelectionAsync(string text)
    {
        try
        {
            if (Root?.Host?.Window.Clipboard is { } clipboard && await clipboard.SetTextAsync(text))
                Vm.SetStatus(T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Reader.Copy] {error.Message}", error);
        }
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
                Vm.SetStatus(T(Lang.WorkbenchView.WorkbenchCopied));
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[Reader.CopyLink] {error.Message}", error);
        }
    }
}
