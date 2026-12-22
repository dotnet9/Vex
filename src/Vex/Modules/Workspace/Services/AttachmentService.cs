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
            throw new ArgumentException(Vex.Core.Lang.T(Vex.Core.Lang.Attachment.EmptyImage), nameof(imageBytes));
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

    public async Task<string> CopyImageFileAsync(string documentPath, string sourceImagePath)
    {
        var assetsDirectory = ResolveRelativeDirectory(documentPath);
        Directory.CreateDirectory(assetsDirectory);
        var fileName = Path.GetFileName(sourceImagePath);
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var target = Path.Combine(assetsDirectory, fileName);
        if (File.Exists(target))
        {
            if (await SameFileAsync(target, sourceImagePath))
            {
                return BuildRelativePath(documentPath, fileName);
            }
            var suffix = 1;
            while (true)
            {
                var candidate = Path.Combine(assetsDirectory, baseName + "-" + suffix + extension);
                if (!File.Exists(candidate))
                {
                    target = candidate;
                    break;
                }
                if (await SameFileAsync(candidate, sourceImagePath))
                {
                    return BuildRelativePath(documentPath, Path.GetFileName(candidate));
                }
                suffix++;
            }
        }
        File.Copy(sourceImagePath, target, overwrite: false);
        return BuildRelativePath(documentPath, Path.GetFileName(target));
    }

    private static async Task<bool> SameFileAsync(string left, string right)
    {
        if (string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        var leftInfo = new FileInfo(left);
        var rightInfo = new FileInfo(right);
        if (leftInfo.Length != rightInfo.Length)
        {
            return false;
        }
        return HasSameContent(await File.ReadAllBytesAsync(left), await File.ReadAllBytesAsync(right));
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
