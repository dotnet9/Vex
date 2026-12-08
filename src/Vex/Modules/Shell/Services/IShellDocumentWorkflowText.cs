using Vex.Core.Models;

namespace Vex.Modules.Shell.Services;

public interface IShellDocumentWorkflowText
{
    void PublishDroppedItemUnavailable();

    void PublishDropMarkdownOrTextFile();

    void PublishNewDocumentCreated();

    void PublishDocumentClosed();

    void PublishChooseDocumentFromLoadedFolder();

    void PublishLoadedMarkdownFiles(int count);

    void PublishSaved(string fileName);

    void PublishSavedAs(string fileName);

    void PublishSaveAllResult(bool isStillModified);

    void PublishFileDeleted();

    void PublishRenamedFile(string fileName);

    void PublishOpenFileBeforeEncoding();

    void PublishReopenedWithEncoding(string encodingName);

    void PublishOpened(string fileName);

    void PublishExternalFileReloaded(string fileName);

    void PublishExternalFileChangedWithUnsavedEdits();

void PublishHtmlExportCanceled();

    void PublishExportedHtmlTo(string fileName);

    void PublishExportedMarkdownTo(string fileName);

    void PublishPdfExportCanceled();

    void PublishExportedPdfTo(string fileName);

    void PublishPngExportCanceled();

    void PublishExportedPngTo(string fileName);

    void PublishExportedWordTo(string fileName);

    void PublishExportNotImplemented(string? format);

    string CopyTargetName(string? target);

    void PublishCopiedHtmlToPlatform(string? target);

    void PublishCopyHtmlUnavailable();

    void PublishPrintPreviewResult(bool isCanceled);


    void PublishRecentFileUnavailable();

    void PublishRecentFileRemovedMissing();

    void PublishRecentFolderUnavailable();

    void PublishRecentFolderRemovedMissing();

    void PublishSaveCanceledActionIncomplete();

    /// <summary>公众号复制文末清单标题（随界面语言），复制服务透传给渲染器。</summary>
    string WechatFootnoteSectionTitle { get; }
}
