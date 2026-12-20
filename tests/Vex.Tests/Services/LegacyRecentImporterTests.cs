using Vex.Core.Services;
using Vex.Modules.Workspace.Services;
using Vex.Services;
using Xunit;

namespace Vex.Tests.Services;

public sealed class LegacyRecentImporterTests : IDisposable
{
    private readonly string _root;
    private readonly string _storeDir;

    public LegacyRecentImporterTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vex-legacy-import-" + Guid.NewGuid().ToString("N"), "CodeWF", "Vex");
        Directory.CreateDirectory(_root);
        _storeDir = Path.Combine(Path.GetTempPath(), "vex-legacy-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_storeDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(Directory.GetParent(Path.GetDirectoryName(_root)!).FullName, recursive: true); } catch (IOException) { }
        try { Directory.Delete(_storeDir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void ImportsLegacyFilesAndFoldersOnce()
    {
        var fileA = Path.Combine(_storeDir, "a.md");
        var fileB = Path.Combine(_storeDir, "b.md");
        File.WriteAllText(fileA, "# A");
        File.WriteAllText(fileB, "# B");
        File.WriteAllLines(Path.Combine(_root, "recent-files.txt"), [fileA, fileB]);
        File.WriteAllLines(Path.Combine(_root, "recent-folders.txt"), [_root]);

        var files = new RecentFilesService(Path.Combine(_storeDir, "recent-files.json"));
        var folders = new RecentFolderStore(Path.Combine(_storeDir, "recent-folders.json"));
        LegacyRecentImporter.Import(files, folders, legacyRoot: _root);

        Assert.Equal([fileA, fileB], files.GetRecent());
        Assert.Equal([_root], folders.GetRecent());

        LegacyRecentImporter.Import(files, folders, legacyRoot: _root);
        Assert.Equal([fileA, fileB], files.GetRecent());
    }

    [Fact]
    public void KeepsExistingEntriesWhenStoreNotEmpty()
    {
        var fileA = Path.Combine(_storeDir, "existing.md");
        File.WriteAllText(fileA, "# 现有");
        var files = new RecentFilesService(Path.Combine(_storeDir, "recent-files.json"));
        files.Record(fileA);
        File.WriteAllLines(Path.Combine(_root, "recent-files.txt"), [Path.Combine(_storeDir, "legacy.md")]);

        LegacyRecentImporter.Import(files, new RecentFolderStore(Path.Combine(_storeDir, "folders.json")), legacyRoot: _root);

        Assert.Equal([fileA], files.GetRecent());
    }

    [Fact]
    public void MissingLegacyFilesAreIgnored()
    {
        var files = new RecentFilesService(Path.Combine(_storeDir, "recent-files.json"));
        var folders = new RecentFolderStore(Path.Combine(_storeDir, "recent-folders.json"));

        LegacyRecentImporter.Import(files, folders, legacyRoot: Path.Combine(_root, "不存在"));

        Assert.Empty(files.GetRecent());
        Assert.Empty(folders.GetRecent());
    }
}
