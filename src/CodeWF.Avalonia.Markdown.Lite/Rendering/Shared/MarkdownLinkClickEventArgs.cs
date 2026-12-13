namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public sealed class MarkdownLinkClickEventArgs : EventArgs
{
		public required string Url { get; init; }

		public string? LinkText { get; init; }

		public bool RequiresConfirmation { get; init; }

		public bool Cancel { get; set; }
}
