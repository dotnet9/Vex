namespace CodeWF.Avalonia.Markdown;

public sealed record MarkdownPdfExportOptions(
	string DefaultHeading = "Markdown Document",
	string DefaultFileName = "document.md",
	string PageSize = "A4",
	double? MarginMillimeters = null,
	string? WatermarkText = null,
	double WatermarkOpacity = 0.12,
	MarkdownSyntaxOptions? SyntaxOptions = null);
