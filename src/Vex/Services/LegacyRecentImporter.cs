using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vex.Core.Services;
using Vex.Modules.Workspace.Services;

namespace Vex.Services;

public static class LegacyRecentImporter
{
    public static void Import(RecentFilesService files, RecentFolderStore folders, string? legacyRoot = null)
    {
        var root = legacyRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodeWF", "Vex");
        files.SeedNewestFirstIfEmpty(ReadPaths(Path.Combine(root, "recent-files.txt"), File.Exists));
        folders.SeedNewestFirstIfEmpty(ReadPaths(Path.Combine(root, "recent-folders.txt"), Directory.Exists));
    }

    private static IEnumerable<string> ReadPaths(string path, Func<string, bool> exists)
    {
        try
        {
            if (!File.Exists(path)) return [];
            return File.ReadLines(path).Where(exists).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[LegacyRecent] {error}", error);
            return [];
        }
    }
}
