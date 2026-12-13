using Avalonia.Input;
using Vex.Core.Messaging;

namespace Vex.Modules.Shell.Services;

public sealed class ShellDropTargetHandler : IShellDropTargetHandler
{
    private readonly IShellDroppedPathReader _droppedPaths;

    public ShellDropTargetHandler(IShellDroppedPathReader droppedPaths)
    {
        _droppedPaths = droppedPaths;
    }

    public DragDropEffects GetDragEffects(DragEventArgs e)
    {
        return _droppedPaths.GetFirstLocalFile(e) is null
            ? DragDropEffects.None
            : DragDropEffects.Copy;
    }

    public void PublishDroppedPath(DragEventArgs e)
    {
        var path = _droppedPaths.GetFirstLocalFile(e);
        if (path is null)
        {
            return;
        }

        
        if (ShellDroppedPathReader.IsSupportedImage(path))
        {
            CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new ShellImageDroppedCommand(path));
            return;
        }

        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new ShellDroppedPathCommand(path));
    }
}
