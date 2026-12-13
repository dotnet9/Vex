using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Services;

public interface IShellDocumentUtilityActions
{

    Task<bool> ExportAsync(DocumentSnapshot document, string markdown, string? format);

        Task CopyHtmlAsync(DocumentSnapshot document, string markdown, string? target, WechatCopyOptions? options = null);

    Task PrintAsync(DocumentSnapshot document, string markdown);



        string? CopyImageToAssets(string? documentPath, string imagePath);

        string? CopyImageBytesToAssets(string? documentPath, byte[] bytes, string extension);

}
