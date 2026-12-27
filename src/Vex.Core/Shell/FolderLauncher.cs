using System.IO;

namespace Vex.Core.Shell;

public interface IFolderLauncher
{
    bool Open(string path);
}

public sealed class ShellFolderLauncher : IFolderLauncher
{
    public static ShellFolderLauncher Shared { get; } = new();

    public bool Open(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        return Directory.Exists(path) ? ShellOpenService.Open(path) : ShellRevealService.Reveal(path);
    }
}
