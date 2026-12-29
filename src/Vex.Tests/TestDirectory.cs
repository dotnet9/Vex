namespace Vex.Tests;

internal static class TestDirectory
{
    internal static void Delete(string path) => Delete(new DirectoryInfo(path));

    internal static void Delete(DirectoryInfo directory)
    {
        if (!Directory.Exists(directory.FullName)) return;
        var sceneRoot = Environment.GetEnvironmentVariable("VEX_SCENE_ROOT");
        if (string.IsNullOrWhiteSpace(sceneRoot) || !directory.FullName.StartsWith(Path.GetFullPath(sceneRoot), StringComparison.Ordinal))
        {
            var relative = Path.GetRelativePath(Path.GetTempPath(), directory.FullName);
            if (relative is "." or ".." || Path.IsPathRooted(relative) || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException(directory.FullName);
        }
        var files = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                foreach (var file in directory.EnumerateFiles("*", files))
                    if (file.IsReadOnly) file.IsReadOnly = false;
                directory.Delete(true);
                return;
            }
            catch (Exception error) when (attempt < 8 && error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[TestDirectory] {directory.Name} {error.Message}");
                if (!Directory.Exists(directory.FullName)) return;
                Thread.Sleep(50 * attempt);
            }
        }
    }
}
