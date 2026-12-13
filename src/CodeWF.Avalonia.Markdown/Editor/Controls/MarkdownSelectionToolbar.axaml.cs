using global::Avalonia.Controls;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

internal partial class MarkdownSelectionToolbar : UserControl
{
    public MarkdownSelectionToolbar() => InitializeComponent();

        internal void AppendExtras(IEnumerable<Control> extras)
    {
        foreach (var extra in extras)
        {
            Items.Children.Add(new Border { Classes = { "rule" } });
            Items.Children.Add(extra);
        }
    }
}
