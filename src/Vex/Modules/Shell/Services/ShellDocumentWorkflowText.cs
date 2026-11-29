using Avalonia.Controls.Notifications;
using CodeWF.Avalonia.Markdown;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Workspace.Views;

namespace Vex.Modules.Shell.Services;

// 主窗口文档流程的状态栏和确认框文案集中在这里，避免 MainWindowViewModel 因多语言格式化继续膨胀。
// 保存/导出/复制等完成型事件走 Toast 反馈，进度与提示类事件留在状态栏。
public sealed class ShellDocumentWorkflowText : IShellDocumentWorkflowText
{
    private readonly IAppLocalizer _localizer;
    private readonly IShellStatusPublisher _statusPublisher;
    private readonly IShellToastPublisher _toastPublisher;

    public ShellDocumentWorkflowText(
        IAppLocalizer localizer,
        IShellStatusPublisher statusPublisher,
        IShellToastPublisher toastPublisher)
    {
        _localizer = localizer;
        _statusPublisher = statusPublisher;
        _toastPublisher = toastPublisher;
    }

    public void PublishDroppedItemUnavailable() => Publish(VexL.StatusDroppedItemUnavailable);

    public void PublishDropMarkdownOrTextFile() => Publish(VexL.StatusDropMarkdownOrTextFile);

    public void PublishNewDocumentCreated() => Publish(VexL.StatusNewDocumentCreated);

    public void PublishDocumentClosed() => Publish(VexL.StatusDocumentClosed);

    public void PublishChooseDocumentFromLoadedFolder() => Publish(VexL.StatusChooseDocumentFromLoadedFolder);

    public void PublishLoadedMarkdownFiles(int count)
    {
        if (count == 0)
        {
            Publish(VexL.StatusNoMarkdownFilesLoaded);
            return;
        }

        PublishFormat(VexL.StatusLoadedMarkdownFilesFormat, count);
    }

    public void PublishSaved(string fileName) => PublishToast(VexL.StatusSavedFileFormat, fileName);

    public void PublishSavedAs(string fileName) => PublishToast(VexL.StatusSavedAsFileFormat, fileName);

    public void PublishSaveAllResult(bool isStillModified)
    {
        Publish(isStillModified ? VexL.StatusSaveAllCanceledModified : VexL.StatusSavedCurrentDocumentNoMultiSave);
    }

    public void PublishFileDeleted() => Publish(VexL.StatusFileDeleted);

    public void PublishRenamedFile(string fileName) => PublishToast(VexL.StatusRenamedFileFormat, fileName);

    public void PublishOpenFileBeforeEncoding() => Publish(VexL.StatusOpenFileBeforeEncoding);

    public void PublishReopenedWithEncoding(string encodingName) =>
        PublishFormat(VexL.StatusReopenedWithEncodingFormat, encodingName);

    public void PublishOpened(string fileName) => PublishFormat(VexL.StatusOpenedFileFormat, fileName);

    public void PublishExternalFileReloaded(string fileName) =>
        PublishToast(VexL.StatusExternalFileReloadedFormat, NotificationType.Information, fileName);

    public void PublishExternalFileChangedWithUnsavedEdits() =>
        PublishToast(VexL.StatusExternalFileChangedWithUnsavedEdits, NotificationType.Information);

    public void PublishHtmlExportCanceled() => Publish(VexL.StatusHtmlExportCanceled);

    public void PublishExportedHtmlTo(string fileName) => PublishToast(VexL.StatusExportedHtmlToFormat, fileName);

    public void PublishExportedMarkdownTo(string fileName) => PublishToast(VexL.StatusExportedMarkdownToFormat, fileName);

    public void PublishPdfExportCanceled() => Publish(VexL.StatusPdfExportCanceled);

    public void PublishExportedPdfTo(string fileName) => PublishToast(VexL.StatusExportedPdfToFormat, fileName);

    public void PublishPngExportCanceled() => Publish(VexL.StatusPngExportCanceled);

    public void PublishExportedPngTo(string fileName) => PublishToast(VexL.StatusExportedPngToFormat, fileName);

    public void PublishExportedWordTo(string fileName) => PublishToast(VexL.StatusExportedWordToFormat, fileName);

    public void PublishExportNotImplemented(string? format)
    {
        var displayFormat = ExportFormatName(format);
        PublishFormat(VexL.StatusExportNotImplementedFormat, displayFormat);
    }

    public string CopyTargetName(string? target) => Text(CopyTargetKey(target));

    public void PublishCopiedHtmlToPlatform(string? target) =>
        PublishToast(VexL.StatusCopiedHtmlToPlatformFormat, CopyTargetName(target));

    public void PublishCopyHtmlUnavailable() => Publish(VexL.StatusCopyHtmlUnavailable);

    public void PublishPrintPreviewResult(bool isCanceled)
    {
        Publish(isCanceled ? VexL.StatusPrintPreviewCanceled : VexL.StatusOpenedHtmlPrintPreview);
    }

    public void PublishRecentFileUnavailable() => Publish(VexL.StatusRecentFileUnavailable);

    public void PublishRecentFileRemovedMissing() => Publish(VexL.StatusRecentFileRemovedMissing);

    public void PublishSaveCanceledActionIncomplete() => Publish(VexL.StatusSaveCanceledActionIncomplete);

    private string Text(string key) => _localizer.Get(key);

    private string Format(string key, params object?[] args) => _localizer.Format(key, args);

    public WechatPublishAssistantModel BuildWechatAssistantModel(MarkdownWechatAuditReport report, WechatCopyOptions copyOptions)
    {
        var rows = new List<WechatPublishAuditRow>();
        foreach (var issue in report.Issues)
        {
            rows.Add(issue.Code switch
            {
                MarkdownWechatAuditCode.ExternalLinks => copyOptions.LinkToFootnote
                    ? InfoRow(_localizer.Format(VexL.WechatAuditExternalLinksTitle, issue.Count), VexL.WechatAuditExternalLinksHintConverted)
                    : Row(issue,
                        _localizer.Format(VexL.WechatAuditExternalLinksTitle, issue.Count),
                        VexL.WechatAuditExternalLinksHint),
                MarkdownWechatAuditCode.RemoteImages => Row(issue,
                    _localizer.Format(VexL.WechatAuditRemoteImagesTitle, issue.Count),
                    VexL.WechatAuditRemoteImagesHint),
                MarkdownWechatAuditCode.MermaidBlocks => copyOptions.MermaidToImage
                    ? InfoRow(_localizer.Format(VexL.WechatAuditMermaidTitle, issue.Count), VexL.WechatAuditMermaidHintConverted)
                    : Row(issue,
                        _localizer.Format(VexL.WechatAuditMermaidTitle, issue.Count),
                        VexL.WechatAuditMermaidHint),
                MarkdownWechatAuditCode.MathBlocks => copyOptions.MathToImage
                    ? InfoRow(_localizer.Format(VexL.WechatAuditMathTitle, issue.Count), VexL.WechatAuditMathHintConverted)
                    : Row(issue,
                        _localizer.Format(VexL.WechatAuditMathTitle, issue.Count),
                        VexL.WechatAuditMathHint),
                MarkdownWechatAuditCode.HtmlBlocks => Row(issue,
                    _localizer.Format(VexL.WechatAuditHtmlTitle, issue.Count),
                    VexL.WechatAuditHtmlHint),
                MarkdownWechatAuditCode.WordCount => Row(issue,
                    _localizer.Format(VexL.WechatAuditWordCountTitle, report.WordCount, report.ReadingMinutes),
                    VexL.WechatAuditWordCountHint),
                _ => Row(issue, _localizer.Get(issue.Code.ToString()), string.Empty)
            });
        }

        return new WechatPublishAssistantModel
        {
            Title = _localizer.Get(VexL.WechatAssistantTitle),
            Intro = _localizer.Get(VexL.WechatAssistantIntro),
            Issues = rows,
            FootnoteOptionText = _localizer.Get(VexL.WechatAssistantFootnoteOption),
            MermaidOptionText = _localizer.Get(VexL.WechatAssistantMermaidOption),
            MathOptionText = _localizer.Get(VexL.WechatAssistantMathOption),
            CopyText = _localizer.Get(VexL.WechatAssistantCopy),
            CloseText = _localizer.Get(VexL.Close),
            FootnoteSectionTitle = _localizer.Get(VexL.WechatFootnoteSectionTitle)
        };
    }

    /// <summary>信息行：转换计划内的项不构成发布障碍，样式与说明随计划切换。</summary>
    private static WechatPublishAuditRow InfoRow(string title, string hint) =>
        new() { IsWarning = false, Title = title, Hint = hint };

    private WechatPublishAuditRow Row(MarkdownWechatAuditIssue issue, string title, string hintKey) =>
        new()
        {
            IsWarning = issue.Severity == MarkdownWechatAuditSeverity.Warning,
            Title = title,
            Hint = string.IsNullOrWhiteSpace(hintKey) ? string.Empty : _localizer.Get(hintKey)
        };

    private void Publish(string key) => _statusPublisher.PublishResource(key);

    private void PublishFormat(string key, params object?[] args) => _statusPublisher.PublishResourceFormat(key, args);

    private void PublishToast(string key, params object?[] args) =>
        _toastPublisher.Publish(_localizer.Format(key, args));

    private void PublishToast(string key, NotificationType type, params object?[] args) =>
        _toastPublisher.Publish(_localizer.Format(key, args), type);

    private string ExportFormatName(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return Text(VexL.ExportFormatDocument);
        }

        return format.Trim().ToLowerInvariant() switch
        {
            "word" or "doc" or "docx" => Text(VexL.ExportWord),
            _ => format.ToUpperInvariant()
        };
    }

    private static string CopyTargetKey(string? target)
    {
        return target?.Trim().ToLowerInvariant() switch
        {
            "wechat" or "weixin" => VexL.CopyPlatformWechat,
            "zhihu" => VexL.CopyPlatformZhihu,
            "juejin" => VexL.CopyPlatformJuejin,
            _ => VexL.ExportFormatDocument
        };
    }
}
