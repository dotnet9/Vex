using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;

namespace Vex.Modules.Shell.Services;

public interface IShellToastPublisher
{
    void Publish(string message, NotificationType type = NotificationType.Success);

        void Install(VisualLayerManager? layerManager);
    void Uninstall();
}
