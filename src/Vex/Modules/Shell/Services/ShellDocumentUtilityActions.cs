using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using CodeWF.Avalonia.Markdown;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.ViewModels;
using Vex.Modules.Shell.Views;
using Vex.Modules.Workspace.Views;

namespace Vex.Modules.Shell.Services;

public sealed class ShellDocumentUtilityActions : IShellDocumentUtilityActions
{
    private readonly IMarkdownExportService _exportService;
    private readonly EditorPreferences _preferences;
    private readonly IShellDocumentWorkflowText _text;

    public ShellDocumentUtilityActions(
        IMarkdownExportService exportService,
        EditorPreferences preferences,
        IShellDocumentWorkflowText text)
    {
        _exportService = exportService;
        _preferences = preferences;
        _text = text;
    }

    public async Task<bool> ExportAsync(DocumentSnapshot document, string markdown, string? format)
    {
        if (format?.Equals("Markdown", StringComparison.OrdinalIgnoreCase) == true)
        {
            var path = await _exportService.ExportMarkdownAsync(document with { Markdown = markdown });
            if (path is not null)
            {
                _text.PublishExportedMarkdownTo(Path.GetFileName(path));
                if (_preferences.ExportOpen) OpenFileLocation(path);
            }
            return path is not null;
        }
        if (format?.Equals("HTML", StringComparison.OrdinalIgnoreCase) == true)
        {
            var path = await _exportService.ExportHtmlAsync(document with { Markdown = markdown });
            if (path is null)
            {
                _text.PublishHtmlExportCanceled();
            }
            else
            {
                _text.PublishExportedHtmlTo(Path.GetFileName(path));
                if (_preferences.ExportOpen) OpenFileLocation(path);
            }

            return path is not null;
        }

        if (format?.Equals("PDF", StringComparison.OrdinalIgnoreCase) == true)
        {
            var path = await _exportService.ExportPdfAsync(document with { Markdown = markdown });
            if (path is null)
            {
                _text.PublishPdfExportCanceled();
            }
            else
            {
                _text.PublishExportedPdfTo(Path.GetFileName(path));
                if (_preferences.ExportOpen) OpenFileLocation(path);
            }

            return path is not null;
        }

        if (format?.Equals("PNG", StringComparison.OrdinalIgnoreCase) == true)
        {
            var path = await _exportService.ExportPngAsync(document with { Markdown = markdown });
            if (path is null)
            {
                _text.PublishPngExportCanceled();
            }
            else
            {
                _text.PublishExportedPngTo(Path.GetFileName(path));
                if (_preferences.ExportOpen) OpenFileLocation(path);
            }

            return path is not null;
        }

        if (format?.Equals("Word", StringComparison.OrdinalIgnoreCase) == true
            || format?.Equals("DOCX", StringComparison.OrdinalIgnoreCase) == true)
        {
            var path = await _exportService.ExportWordAsync(document with { Markdown = markdown });
            if (path is null)
            {
                _text.PublishExportNotImplemented(format);
            }
            else
            {
                _text.PublishExportedWordTo(Path.GetFileName(path));
                if (_preferences.ExportOpen) OpenFileLocation(path);
            }

            return path is not null;
        }

        _text.PublishExportNotImplemented(format);
        return false;
    }

    public async Task CopyHtmlAsync(DocumentSnapshot document, string markdown, string? target, WechatCopyOptions? options = null)
    {
        var copied = await _exportService.CopyHtmlAsync(document with { Markdown = markdown }, target, options);
        if (copied)
        {
            _text.PublishCopiedHtmlToPlatform(target);
        }
        else
        {
            _text.PublishCopyHtmlUnavailable();
        }
    }

    public async Task<bool> OpenWechatPublishAssistantAsync(DocumentSnapshot document, string markdown)
    {
        var report = MarkdownWechatPublishAudit.Analyze(markdown, _preferences.SyntaxOptions.CreatePipeline());
        // 审计模型按默认复制计划（全转换）分级：已转换项以信息行展示。
        var model = _text.BuildWechatAssistantModel(report, new WechatCopyOptions());
        var owner = GetMainWindow();
        var window = new WechatPublishAssistantWindow(model);
        if (owner is null)
        {
            window.Show();
            return false;
        }

        await window.ShowDialog(owner);
        if (!model.CopyConfirmed)
        {
            return false;
        }

        await CopyHtmlAsync(document, markdown, "wechat", new WechatCopyOptions(
            model.LinkToFootnote,
            model.FootnoteSectionTitle,
            model.MermaidToImage,
            model.MathToImage));
        return true;
    }

    private static Window? GetMainWindow() =>
        Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;

    public async Task PrintAsync(DocumentSnapshot document, string markdown)
    {
        var path = await _exportService.OpenHtmlPrintPreviewAsync(document with { Markdown = markdown });
        _text.PublishPrintPreviewResult(path is null);
    }


    /// <summary>
    /// 按图片偏好准备资源路径；同名内容不同的图片使用新文件名，不覆盖已有素材。
    /// </summary>
    public string? CopyImageToAssets(string? documentPath, string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return null;
        }

        var documentDirectory = string.IsNullOrWhiteSpace(documentPath) ? null : Path.GetDirectoryName(Path.GetFullPath(documentPath));
        var targetPath = Path.GetFullPath(imagePath);
        if (_preferences.ImageCopy && documentDirectory is not null)
        {
            var folder = string.IsNullOrWhiteSpace(_preferences.ImageFolder) ? "assets" : _preferences.ImageFolder.Trim();
            if (Path.IsPathRooted(folder)) throw new IOException("Image folder must be relative to the document.");
            var assetsDirectory = Path.GetFullPath(Path.Combine(documentDirectory, folder));
            var relativeFolder = Path.GetRelativePath(documentDirectory, assetsDirectory);
            if (relativeFolder == ".." || relativeFolder.StartsWith(".." + Path.DirectorySeparatorChar))
                throw new IOException("Image folder must remain within the document directory.");
            Directory.CreateDirectory(assetsDirectory);
            var fileName = Path.GetFileName(imagePath);
            targetPath = Path.Combine(assetsDirectory, fileName);
            var suffix = 1;
            while (File.Exists(targetPath) && !SameImage(imagePath, targetPath))
                targetPath = Path.Combine(assetsDirectory, $"{Path.GetFileNameWithoutExtension(fileName)}-{suffix++}{Path.GetExtension(fileName)}");
            if (!File.Exists(targetPath)) File.Copy(imagePath, targetPath);
        }
        if (!_preferences.ImageRelative || documentDirectory is null) return new Uri(targetPath).AbsoluteUri;
        var relative = Path.GetRelativePath(documentDirectory, targetPath);
        if (Path.IsPathRooted(relative)) return new Uri(targetPath).AbsoluteUri;
        return string.Join('/', relative.Replace('\\', '/').Split('/').Select(Uri.EscapeDataString));
    }

    /// <summary>
    /// 剪贴板位图（截图等）落盘：无源文件可复制，始终写入图片偏好目录，
    /// 文件名 paste-时间戳 防碰撞；返回 Markdown 路径口径与 CopyImageToAssets 一致。
    /// </summary>
    public string? CopyImageBytesToAssets(string? documentPath, byte[] bytes, string extension)
    {
        if (bytes.Length == 0 || string.IsNullOrWhiteSpace(documentPath) || string.IsNullOrWhiteSpace(extension))
        {
            return null;
        }

        var documentDirectory = Path.GetDirectoryName(Path.GetFullPath(documentPath));
        if (documentDirectory is null) return null;
        var folder = string.IsNullOrWhiteSpace(_preferences.ImageFolder) ? "assets" : _preferences.ImageFolder.Trim();
        if (Path.IsPathRooted(folder)) throw new IOException("Image folder must be relative to the document.");
        var assetsDirectory = Path.GetFullPath(Path.Combine(documentDirectory, folder));
        var relativeFolder = Path.GetRelativePath(documentDirectory, assetsDirectory);
        if (relativeFolder == ".." || relativeFolder.StartsWith(".." + Path.DirectorySeparatorChar))
            throw new IOException("Image folder must remain within the document directory.");
        Directory.CreateDirectory(assetsDirectory);
        var fileName = $"paste-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}.{extension}";
        var targetPath = Path.Combine(assetsDirectory, fileName);
        File.WriteAllBytes(targetPath, bytes);

        if (!_preferences.ImageRelative) return new Uri(targetPath).AbsoluteUri;
        var relative = Path.GetRelativePath(documentDirectory, targetPath);
        if (Path.IsPathRooted(relative)) return new Uri(targetPath).AbsoluteUri;
        return string.Join('/', relative.Replace('\\', '/').Split('/').Select(Uri.EscapeDataString));
    }

    private static bool SameImage(string left, string right)
    {
        if (string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return true;
        if (new FileInfo(left).Length != new FileInfo(right).Length) return false;
        using var source = File.OpenRead(left);
        using var target = File.OpenRead(right);
        return System.Security.Cryptography.SHA256.HashData(source).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(target));
    }
    private static void OpenFileLocation(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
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
            Process.Start("xdg-open", $"\"{directory}\"");
        }
    }


}
