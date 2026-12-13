using System.IO;
using System.Security.Cryptography;

namespace CodeWF.Avalonia.Markdown;

public static class MarkdownImageDiskCache
{
	private static readonly object Gate = new();

		public static string? CacheDirectory { get; set; }

	public static byte[]? TryRead(string key)
	{
		var path = GetCacheFilePath(key);
		if (path is null)
		{
			return null;
		}

		try
		{
			return File.ReadAllBytes(path);
		}
		catch (DirectoryNotFoundException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
			return null;
		}
		catch (FileNotFoundException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
			return null;
		}
		catch (IOException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
			return null;
		}
		catch (UnauthorizedAccessException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
			return null;
		}
	}

	public static void Store(string key, byte[] bytes)
	{
		if (bytes.Length == 0)
		{
			return;
		}

		var path = GetCacheFilePath(key);
		if (path is null)
		{
			return;
		}

		try
		{
			lock (Gate)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				
				var temporaryPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
				File.WriteAllBytes(temporaryPath, bytes);
				File.Move(temporaryPath, path, overwrite: true);
			}
		}
		catch (IOException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
			
		}
		catch (UnauthorizedAccessException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
		}
	}

	public static void Clear()
	{
		var directory = CacheDirectory;
		if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
		{
			return;
		}

		try
		{
			lock (Gate)
			{
				foreach (var path in Directory.EnumerateFiles(directory))
				{
					try
					{
						File.Delete(path);
					}
					catch (IOException ex)
					{
					    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
					}
					catch (UnauthorizedAccessException ex)
					{
					    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
					}
				}
			}
		}
		catch (IOException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
		}
		catch (UnauthorizedAccessException ex)
		{
		    CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownImageDiskCache] {ex}", ex);
		}
	}

	private static string? GetCacheFilePath(string key)
	{
		var directory = CacheDirectory;
		if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrEmpty(key))
		{
			return null;
		}

		var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key));
		return Path.Combine(directory, Convert.ToHexString(hash).ToLowerInvariant());
	}
}
