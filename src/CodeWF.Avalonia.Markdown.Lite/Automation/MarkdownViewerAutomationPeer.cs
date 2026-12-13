using Avalonia.Automation.Peers;
using Avalonia.Controls;

using CodeWF.Avalonia.Markdown.Controls;

namespace CodeWF.Avalonia.Markdown.Automation;

public sealed class MarkdownViewerAutomationPeer(MarkdownViewer owner) : ControlAutomationPeer(owner)
{
		private const int MaxNameLength = 2000;

	protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Document;

	protected override string GetClassNameCore() => nameof(MarkdownViewer);

	protected override string? GetNameCore()
	{
		var plainText = owner.CurrentModel.PlainText;
		if (string.IsNullOrEmpty(plainText))
		{
			plainText = owner.Markdown ?? string.Empty;
		}

		plainText = plainText.Trim();
		if (plainText.Length <= MaxNameLength)
		{
			return plainText;
		}

		return plainText[..MaxNameLength] + "…";
	}
}
