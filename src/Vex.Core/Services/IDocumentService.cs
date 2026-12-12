using System.Text;
using Vex.Core.Models;

namespace Vex.Core.Services;

public interface IDocumentService
{
    string? LastOpenedFolderPath { get; }

    DocumentSnapshot CreateNew();

    Task<DocumentSnapshot?> OpenAsync();

    /// <summary>导入 HTML/PDF/Word：拾取源文件并转换为 Markdown 落盘（format 取 Export 菜单的 HTML/PDF/Word）。</summary>
    Task<DocumentSnapshot?> ImportAsync(string format);

    Task<DocumentSnapshot> OpenPathAsync(string path, string? encodingName = null);

    Task<DocumentSnapshot> ReloadAsync(DocumentSnapshot document);

    Task<IReadOnlyList<DocumentFile>> OpenFolderAsync();

    Task<IReadOnlyList<DocumentFile>> OpenFolderPathAsync(string folder);

    bool IsSupportedDocumentPath(string path);

    Task<DocumentSnapshot> CreatePathAsync(string path, string markdown, Encoding encoding, bool overwrite);

    Task<DocumentSnapshot?> SaveAsync(DocumentSnapshot document);

    /// <summary>仅磁盘内容仍等于上次保存文本时自动保存；外部改动返回 false。</summary>
    Task<bool> TryAutoSaveAsync(DocumentSnapshot document, string lastSavedMarkdown);

    Task<DocumentSnapshot?> SaveAsAsync(DocumentSnapshot document);

    Task DeleteAsync(string path);

    Task<string> RenameAsync(string path, string newName);

    Task OpenFileLocationAsync(string path);
}
