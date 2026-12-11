using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Shell.Services;

/// <summary>最近文件夹（工作区）存储：一行一个路径的轻量列表，读时过滤已消失的目录。</summary>
public sealed class RecentFolderStore : IRecentFolderStore
{
    public IReadOnlyList<RecentDocument> Load(int maxCount)
    {
        if (maxCount <= 0 || !File.Exists(RecentFoldersPath))
        {
            return [];
        }

        try
        {
            return File.ReadLines(RecentFoldersPath)
                .Select(TryCreateRecentFolder)
                .OfType<RecentDocument>()
                .Where(document => Directory.Exists(document.Path))
                .DistinctBy(document => document.Path, OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
                .Take(maxCount)
                .ToArray();
        }
        catch (IOException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentFolderStore] {ex}", ex);
            return [];
        }
        catch (UnauthorizedAccessException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentFolderStore] {ex}", ex);
            return [];
        }
    }

    public void Save(IEnumerable<RecentDocument> documents)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RecentFoldersPath)!);
            File.WriteAllLines(RecentFoldersPath, documents.Select(document => document.Path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 最近文件夹保存失败不应打断当前文档操作，与最近文件同口径静默。
        }
    }

    private static RecentDocument? TryCreateRecentFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            // 与最近文件同口径：只接受系统能规范化的本地路径，避免坏数据影响启动。
            return new RecentDocument(Path.GetFullPath(path));
        }
        catch (ArgumentException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentFolderStore] {ex}", ex);
            return null;
        }
        catch (NotSupportedException ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[RecentFolderStore] {ex}", ex);
            return null;
        }
    }

    private static string RecentFoldersPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodeWF",
        "Vex",
        "recent-folders.txt");
}
