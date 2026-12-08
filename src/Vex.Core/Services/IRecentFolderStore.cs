using Vex.Core.Models;

namespace Vex.Core.Services;

/// <summary>
/// 最近文件夹（工作区）存储契约：与 <see cref="IRecentDocumentStore"/> 同一套轻量语义，
/// 但条目指向目录而非文件，读取时过滤已消失的文件夹。
/// </summary>
public interface IRecentFolderStore : IRecentDocumentStore
{
}
