using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Shell.Services;

public sealed class RecentDocumentStore : IRecentDocumentStore
{
    public IReadOnlyList<RecentDocument> Load(int maxCount)
    {
        if (maxCount <= 0 || !File.Exists(RecentDocumentsPath))
        {
            return [];
        }

        try
        {
            return File.ReadLines(RecentDocumentsPath)
                .Select(TryCreateRecentDocument)
                .OfType<RecentDocument>()
                .Where(document => File.Exists(document.Path))
                .DistinctBy(document => document.Path, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
                .Take(maxCount)
                .ToArray();
        }
        catch (IOException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentDocumentStore] {ex}", ex);
            return [];
        }
        catch (UnauthorizedAccessException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentDocumentStore] {ex}", ex);
            return [];
        }
    }

    public void Save(IEnumerable<RecentDocument> documents)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RecentDocumentsPath)!);
            File.WriteAllLines(RecentDocumentsPath, documents.Select(document => document.Path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            
        }
    }

    private static RecentDocument? TryCreateRecentDocument(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            
            return new RecentDocument(Path.GetFullPath(path));
        }
        catch (ArgumentException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentDocumentStore] {ex}", ex);
            return null;
        }
        catch (NotSupportedException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentDocumentStore] {ex}", ex);
            return null;
        }
    }

    private static string RecentDocumentsPath
    {
        get
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CodeWF",
                "Vex",
                "recent-files.txt");

            
            try
            {
                var legacy = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "CodeWF",
                    "Vex",
                    "recent-files.txt");
                if (File.Exists(legacy) && !File.Exists(path))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.Copy(legacy, path, overwrite: false);
                }
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[RecentDocumentStore] {ex}", ex);
                
            }

            return path;
        }
    }
}
