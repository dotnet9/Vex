using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Vex.Modules.Workspace.Services;

public sealed class AttachmentService
{
    private string _assetsDirectoryName;

    internal void SetDirectory(string name) => _assetsDirectoryName = name;

    public AttachmentService(string assetsDirectoryName = "assets")
    {
        _assetsDirectoryName = assetsDirectoryName;
    }

    public string ResolveRelativeDirectory(string documentPath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(documentPath));
        return Path.Combine(directory ?? ".", _assetsDirectoryName);
    }

    public string BuildRelativePath(string documentPath, string assetFileName)
    {
        return _assetsDirectoryName + "/" + assetFileName;
    }

    public async Task<string> SaveImageAsync(
        string documentPath, byte[] imageBytes, string suggestedExtension,
        Func<string, byte[]?, bool>? confirmOverwrite = null)
    {
        if (imageBytes.Length == 0)
        {
            throw new ArgumentException("图片内容为空。", nameof(imageBytes));
        }
        var assetsDirectory = ResolveRelativeDirectory(documentPath);
        Directory.CreateDirectory(assetsDirectory);
        var baseName = Path.GetFileNameWithoutExtension(suggestedExtension);
        var extension = Path.GetExtension(suggestedExtension);
        if (string.IsNullOrEmpty(extension))
        {
            extension = ".png";
        }
        var target = Path.Combine(assetsDirectory, baseName + extension);
        if (File.Exists(target))
        {
            var existing = await File.ReadAllBytesAsync(target);
            if (HasSameContent(existing, imageBytes))
            {
                return BuildRelativePath(documentPath, Path.GetFileName(target));
            }
            if (confirmOverwrite is not null && confirmOverwrite(Path.GetFileName(target), imageBytes))
            {
                await WriteAtomicallyAsync(target, imageBytes);
                return BuildRelativePath(documentPath, Path.GetFileName(target));
            }
            target = Path.Combine(assetsDirectory, baseName + "-" + ShortHash(imageBytes) + extension);
        }
        await WriteAtomicallyAsync(target, imageBytes);
        return BuildRelativePath(documentPath, Path.GetFileName(target));
    }

    private static bool HasSameContent(byte[] left, byte[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (var i = 0; i < left.Length; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }
        return true;
    }

    private static string ShortHash(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes))[..8].ToLowerInvariant();
    }

    private static async Task WriteAtomicallyAsync(string path, byte[] bytes)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
