using Avalonia.Controls;
using Avalonia.Input;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public partial class MarkdownSlashMenu : UserControl
{
    public MarkdownSlashMenu()
    {
        InitializeComponent();
    }

    public void Bind(MarkdownSlashMenuViewModel viewModel)
    {
        DataContext = viewModel;
        ItemsList.ItemsSource = viewModel.FilteredItems;
        ItemsList.SelectedIndex = viewModel.SelectedIndex;
    }

    public void Refresh(MarkdownSlashMenuViewModel viewModel)
    {
        ItemsList.ItemsSource = viewModel.FilteredItems;
        ItemsList.SelectedIndex = viewModel.SelectedIndex;
        ItemsList.ScrollIntoView(viewModel.SelectedIndex);
    }
}
