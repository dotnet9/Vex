using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;
using Vex.Modules.Workspace.Services;

namespace Vex.Modules.Workspace.Views;

internal static class MarkdownLinkContextMenu
{
    public static void Show(Control anchor, string url, string? linkText)
    {
        var service = App.Services.GetRequiredService<MarkdownLinkService>();
        var localizer = App.Services.GetRequiredService<IAppLocalizer>();
        var toasts = App.Services.GetRequiredService<IShellToastPublisher>();
        var menu = new ContextMenu();
        var items = new List<Control>();

        items.Add(MenuItem(localizer.Get(VexL.LinkOpen), () => _ = service.OpenAsync(url)));

        var resolved = service.ResolveLocalPath(url);
        if (resolved is not null)
        {
            if (File.Exists(resolved))
            {
                items.Add(MenuItem(localizer.Get(VexL.LinkOpenInVex), () => service.OpenFileInVex(resolved)));
                items.Add(MenuItem(localizer.Get(VexL.LinkRevealInExplorer), () => service.RevealInExplorer(resolved)));
            }
            else if (Directory.Exists(resolved))
            {
                items.Add(MenuItem(localizer.Get(VexL.LinkOpenInExplorer), () => service.OpenInExplorer(resolved)));
                items.Add(MenuItem(localizer.Get(VexL.PrefLinkActionRevealTree),
                    () => CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new Vex.Core.Messaging.DocumentPathRevealRequestedCommand(resolved))));
            }

            if (service.ResolveConfiguredEditorName() is { } editorName)
            {
                items.Add(MenuItem(localizer.Format(VexL.LinkOpenWithEditorFormat, editorName),
                    () => service.TryOpenWithExternalEditor(resolved)));
            }
        }

        items.Add(new Separator());
        items.Add(MenuItem(localizer.Get(VexL.LinkCopyAddress), async () =>
        {
            if (TopLevel.GetTopLevel(anchor)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(url);
                toasts.Publish(localizer.Get(VexL.LinkCopied), NotificationType.Success);
            }
        }));

        menu.ItemsSource = items;
        menu.Open(anchor);
    }

    private static MenuItem MenuItem(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }
}
