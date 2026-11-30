using Avalonia.Controls;
using Avalonia.Input;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

/// <summary>
/// slash 菜单弹层内容：ListBox 展示过滤后的块类型项，选中态由 VM 权威驱动
/// （宿主 Refresh 回写 SelectedIndex），ListBox 自身不抢焦点（Focusable=False）。
/// </summary>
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
