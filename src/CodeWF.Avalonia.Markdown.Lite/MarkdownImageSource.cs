namespace CodeWF.Avalonia.Markdown;

public sealed record MarkdownImageSource(
	byte[] Bytes,
	string FileName,
	bool IsSvg,
	bool IsGif,
	string? LocalPath);
