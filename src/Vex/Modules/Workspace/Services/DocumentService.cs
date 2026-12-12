using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Workspace.Services;

public sealed class DocumentService : IDocumentService
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
    private readonly IWorkspaceFileService _workspaceFiles;
    private readonly IAppLocalizer _localizer;
    private readonly EditorPreferences _preferences;

    public DocumentService(IDocumentFileFactory documentFileFactory, IAppLocalizer localizer, EditorPreferences preferences,
        IWorkspaceFileService? workspaceFiles = null)
    {
        _workspaceFiles = workspaceFiles ?? new WorkspaceFileService(documentFileFactory);
        _localizer = localizer;
        _preferences = preferences;
    }

    public string? LastOpenedFolderPath { get; private set; }

    public DocumentSnapshot CreateNew()
    {
        // 空文档：不生成默认标题/正文模板，启动与新建窗口都是纯空白。
        return new DocumentSnapshot(null, _localizer.Get(VexL.DocumentDefaultFileName), string.Empty, ResolveEncoding(_preferences.DefaultEncoding), true);
    }

    public async Task<DocumentSnapshot?> OpenAsync()
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = _localizer.Get(VexL.DialogOpenMarkdownTitle),
            AllowMultiple = false,
            FileTypeFilter = CreateMarkdownFileTypes()
        });

        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        return !string.IsNullOrWhiteSpace(path) ? await OpenPathAsync(path) : null;
    }

    /// <summary>导入 HTML/PDF/Word：拾取源文件、转换为 Markdown、选择保存位置后落盘并返回快照。</summary>
    public async Task<DocumentSnapshot?> ImportAsync(string format)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var picker = new FilePickerOpenOptions
        {
            Title = _localizer.Get(VexL.MenuImport),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(format.ToUpperInvariant())
            {
                Patterns = [format switch { "PDF" => "*.pdf", "Word" => "*.docx", _ => "*.html;*.htm" }],
            }],
        };
        var sources = await owner.StorageProvider.OpenFilePickerAsync(picker);
        var sourcePath = sources.Count > 0 ? sources[0].TryGetLocalPath() : null;
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return null;
        }

        var markdown = format switch
        {
            "PDF" => DocumentImportService.FromPdf(sourcePath),
            "Word" => DocumentImportService.FromWord(sourcePath),
            _ => DocumentImportService.FromHtml(await File.ReadAllTextAsync(sourcePath)),
        };
        if (string.IsNullOrWhiteSpace(markdown))
        {
            throw new InvalidDataException(_localizer.Get(VexL.ImportEmptyResult));
        }

        var saved = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localizer.Get(VexL.ImportMarkdownTitle),
            SuggestedFileName = Path.GetFileNameWithoutExtension(sourcePath),
            DefaultExtension = "md",
            FileTypeChoices = CreateMarkdownFileTypes(),
        });
        var target = saved?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        var importLock = WriteLock(target);
        await importLock.WaitAsync();
        try
        {
            await WriteAtomicallyAsync(target, markdown, Utf8NoBom);
        }
        finally
        {
            importLock.Release();
        }
        return await OpenPathAsync(target);
    }

    public async Task<DocumentSnapshot> OpenPathAsync(string path, string? encodingName = null)
    {
        var encoding = ResolveEncoding(encodingName);
        using var reader = new StreamReader(path, encoding, detectEncodingFromByteOrderMarks: true);
        var markdown = await reader.ReadToEndAsync();
        return new DocumentSnapshot(path, Path.GetFileName(path), markdown, reader.CurrentEncoding, false);
    }

    public async Task<DocumentSnapshot> ReloadAsync(DocumentSnapshot document)
    {
        if (document.FilePath is not { Length: > 0 } path)
        {
            throw new InvalidOperationException(_localizer.Get(VexL.DocumentDetailFilePathMissing));
        }

        using var reader = new StreamReader(path, document.Encoding, detectEncodingFromByteOrderMarks: true);
        var markdown = await reader.ReadToEndAsync();
        return document with
        {
            FilePath = path,
            FileName = Path.GetFileName(path),
            Markdown = markdown,
            IsNew = false
        };
    }

    public async Task<IReadOnlyList<DocumentFile>> OpenFolderAsync()
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return [];
        }

        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = _localizer.Get(VexL.DialogOpenFolderTitle),
            AllowMultiple = false
        });

        var folder = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        LastOpenedFolderPath = string.IsNullOrWhiteSpace(folder) ? null : Path.GetFullPath(folder);
        return string.IsNullOrWhiteSpace(folder)
            ? []
            : await OpenFolderPathAsync(folder);
    }

    public async Task<IReadOnlyList<DocumentFile>> OpenFolderPathAsync(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            LastOpenedFolderPath = null;
            return [];
        }

        var root = Path.GetFullPath(folder);
        _workspaceFiles.Open(root);
        LastOpenedFolderPath = root;
        var snapshot = await _workspaceFiles.GetDirectoryAsync(root);
        if (!_workspaceFiles.IsCurrent(snapshot)) throw new OperationCanceledException("工作区已切换。");
        return snapshot.Entries.Where(entry => !entry.IsDirectory).Select(entry => entry.DocumentFile!).ToArray();
    }

    public bool IsSupportedDocumentPath(string path)
    {
        return WorkspaceFileEnumeration.IsSupportedDocumentPath(path);
    }

    // 逐路径写入锁：同一文档的保存/另存串行，避免并发保存交叉写坏内容。
    private static readonly StringComparer WritePathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly Dictionary<string, SemaphoreSlim> WriteLocks = new(WritePathComparer);
    private static readonly object WriteLocksGate = new();

    private static SemaphoreSlim WriteLock(string path)
    {
        var normalizedPath = Path.GetFullPath(path);
        lock (WriteLocksGate)
        {
            if (!WriteLocks.TryGetValue(normalizedPath, out var semaphore))
            {
                semaphore = new SemaphoreSlim(1, 1);
                WriteLocks[normalizedPath] = semaphore;
            }
            return semaphore;
        }
    }

    public async Task<DocumentSnapshot> CreatePathAsync(string path, string markdown, Encoding encoding, bool overwrite)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Document path is required.", nameof(path));
        var fullPath = Path.GetFullPath(path);
        var semaphore = WriteLock(fullPath);
        await semaphore.WaitAsync();
        try { await WriteAtomicallyAsync(fullPath, markdown, encoding, overwrite); }
        finally { semaphore.Release(); }
        return new DocumentSnapshot(fullPath, Path.GetFileName(fullPath), markdown, encoding, false);
    }

    public async Task<DocumentSnapshot?> SaveAsync(DocumentSnapshot document)
    {
        if (string.IsNullOrWhiteSpace(document.FilePath))
        {
            return await SaveAsAsync(document);
        }

        var semaphore = WriteLock(document.FilePath);
        await semaphore.WaitAsync();
        try
        {
            await WriteAtomicallyAsync(document.FilePath, document.Markdown, document.Encoding);
        }
        finally
        {
            semaphore.Release();
        }
        return document with { IsNew = false };
    }

    public async Task<bool> TryAutoSaveAsync(DocumentSnapshot document, string lastSavedMarkdown)
    {
        if (document.FilePath is not { } path || !File.Exists(path)) return false;

        // 自动保存与手动保存、另存为及导入共用逐路径锁，避免并发写入交叉覆盖。
        var semaphore = WriteLock(path);
        await semaphore.WaitAsync();
        try
        {
            // 校验持独占读句柄；替换前仍有极小外部写入竞窗，由文件监视流程负责发现。
            string onDisk;
            await using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 4096, useAsync: true))
            using (var reader = new StreamReader(stream, document.Encoding, detectEncodingFromByteOrderMarks: true))
                onDisk = await reader.ReadToEndAsync();
            if (onDisk != lastSavedMarkdown) return false;
            await WriteAtomicallyAsync(path, document.Markdown, document.Encoding);
            return true;
        }
        finally
        {
            semaphore.Release();
        }
    }

    /// <summary>
    /// 原子写：先写同目录隐藏临时文件（同卷保证 Move 为元数据操作），再替换目标。
    /// 断电/崩溃最坏情况留下 .vex-tmp 残片，原文件不会变成半截内容。
    /// </summary>
    private static async Task WriteAtomicallyAsync(string path, string markdown, Encoding encoding, bool overwrite = true)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        // 唯一临时文件名避免不同写入者互相截断或清理对方的临时文件。
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.vex-tmp");
        try
        {
            await File.WriteAllTextAsync(tempPath, markdown, encoding);
            File.Move(tempPath, path, overwrite);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    public async Task<DocumentSnapshot?> SaveAsAsync(DocumentSnapshot document)
    {
        var owner = GetMainWindow();
        if (owner is null)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _localizer.Get(VexL.DialogSaveMarkdownTitle),
            SuggestedFileName = document.FileName,
            DefaultExtension = "md",
            FileTypeChoices = CreateMarkdownFileTypes()
        });

        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var saveLock = WriteLock(path);
        await saveLock.WaitAsync();
        try
        {
            await WriteAtomicallyAsync(path, document.Markdown, document.Encoding);
        }
        finally
        {
            saveLock.Release();
        }
        return document with
        {
            FilePath = path,
            FileName = Path.GetFileName(path),
            IsNew = false
        };
    }

    public Task DeleteAsync(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task<string> RenameAsync(string path, string newName)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new FileNotFoundException(_localizer.Get(VexL.RenameDetailFileNotFound), path);
        }

        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException(_localizer.Get(VexL.RenameDetailDirectoryUnavailable));
        }

        var targetName = NormalizeRenameTargetName(path, newName);
        var targetPath = Path.Combine(directory, targetName);
        if (path.Equals(targetPath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            return Task.FromResult(path);
        }

        if (File.Exists(targetPath))
        {
            throw new IOException(_localizer.Format(VexL.RenameDetailDuplicateFileFormat, targetName));
        }

        File.Move(path, targetPath);
        return Task.FromResult(targetPath);
    }

    public Task OpenFileLocationAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.CompletedTask;
        }

        var target = File.Exists(path) ? Path.GetDirectoryName(path) : path;
        if (string.IsNullOrWhiteSpace(target) || !Directory.Exists(target))
        {
            return Task.CompletedTask;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Process.Start("open", $"-R \"{path}\"");
        }
        else
        {
            Process.Start("xdg-open", $"\"{target}\"");
        }

        return Task.CompletedTask;
    }

    private static Encoding ResolveEncoding(string? encodingName)
    {
        if (string.IsNullOrWhiteSpace(encodingName) || encodingName.Equals("utf-8", StringComparison.OrdinalIgnoreCase))
        {
            return Utf8NoBom;
        }

        if (encodingName.Equals("utf-8-bom", StringComparison.OrdinalIgnoreCase))
        {
            return new UTF8Encoding(true);
        }

        return Encoding.GetEncoding(encodingName);
    }

    private string NormalizeRenameTargetName(string path, string newName)
    {
        var trimmed = newName.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new ArgumentException(_localizer.Get(VexL.RenameDetailEmptyFileName), nameof(newName));
        }

        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException(_localizer.Get(VexL.RenameDetailInvalidFileName), nameof(newName));
        }

        if (string.IsNullOrWhiteSpace(Path.GetExtension(trimmed)))
        {
            trimmed += Path.GetExtension(path);
        }

        if (!IsSupportedExtension(Path.GetExtension(trimmed)))
        {
            throw new ArgumentException(_localizer.Get(VexL.RenameDetailUnsupportedExtension), nameof(newName));
        }

        return trimmed;
    }

    private static bool IsSupportedExtension(string extension)
    {
        return extension.Equals(".md", StringComparison.OrdinalIgnoreCase)
               || extension.Equals(".markdown", StringComparison.OrdinalIgnoreCase)
               || extension.Equals(".mdown", StringComparison.OrdinalIgnoreCase)
               || extension.Equals(".txt", StringComparison.OrdinalIgnoreCase);
    }

    private IReadOnlyList<FilePickerFileType> CreateMarkdownFileTypes()
    {
        return
        [
            new(_localizer.Get(VexL.FileTypeMarkdown))
            {
                Patterns = ["*.md", "*.markdown", "*.mdown"]
            },
            new(_localizer.Get(VexL.FileTypeText))
            {
                Patterns = ["*.txt"]
            },
            FilePickerFileTypes.All
        ];
    }

    private static Window? GetMainWindow()
    {
        return Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
