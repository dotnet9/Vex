using Avalonia;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public interface IMarkdownTextSelectionVisual
{
		string PlainText { get; }

		int HitTestOffset(Point documentPoint);

		void ApplySelection(int from, int to);

		void ClearSelection();
}
