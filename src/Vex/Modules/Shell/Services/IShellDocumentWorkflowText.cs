using CodeWF.Avalonia.Markdown;

using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Workspace.Views;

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

    void PublishSaveCanceledActionIncomplete();

    /// <summary>按当前界面语言构造公众号发布助手的审计模型（行标题含计数，说明给处置建议）。
    /// 复制计划内已转换的项降为信息行——它们不再构成发布障碍。</summary>
    WechatPublishAssistantModel BuildWechatAssistantModel(MarkdownWechatAuditReport report, WechatCopyOptions copyOptions);
}
