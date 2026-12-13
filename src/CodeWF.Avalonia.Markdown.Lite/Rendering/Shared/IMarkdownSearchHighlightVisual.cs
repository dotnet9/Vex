using Avalonia.Media;

namespace CodeWF.Avalonia.Markdown.Shared.Rendering;

public interface IMarkdownSearchHighlightVisual
{
		void ApplySearchHighlights(IReadOnlyList<(int Start, int Length, IBrush Brush)> highlights);
}
