using CodeWF.Avalonia.Markdown.Editor.Services;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

/// <summary>slash 菜单项：Action=块转换/格式动作（ApplyAction），Template=文本模板（InsertText）。</summary>
public sealed record MarkdownSlashMenuItem(string Label, MarkdownEditorAction? Action, string? InsertTemplate);

/// <summary>
/// slash 菜单 VM（纯逻辑可单测）：过滤为包含匹配（忽略大小写）、选中循环导航。
/// 参照 TKCode.Arc RichTextEditor 的 slash 菜单交互（MIT）。
/// </summary>
public sealed class MarkdownSlashMenuViewModel
{
    private readonly IReadOnlyList<MarkdownSlashMenuItem> _items;

    /// <summary>全部菜单项（未过滤）。</summary>
    public IReadOnlyList<MarkdownSlashMenuItem> Items => _items;

    public MarkdownSlashMenuViewModel(IReadOnlyList<MarkdownSlashMenuItem> items)
    {
        _items = items;
        ApplyFilter(string.Empty);
    }

    public IReadOnlyList<MarkdownSlashMenuItem> FilteredItems { get; private set; } = [];

    public string Filter { get; private set; } = string.Empty;

    public int SelectedIndex { get; private set; }

    public MarkdownSlashMenuItem? SelectedItem => FilteredItems.Count == 0
        ? null
        : FilteredItems[Math.Clamp(SelectedIndex, 0, FilteredItems.Count - 1)];

    public void ApplyFilter(string filter)
    {
        Filter = filter ?? string.Empty;
        FilteredItems = Filter.Length == 0
            ? _items
            : _items.Where(item => item.Label.Contains(Filter, StringComparison.OrdinalIgnoreCase)).ToList();
        SelectedIndex = 0;
    }

    /// <summary>循环导航：越界回绕（末项↓回首项、首项↑回末项）。</summary>
    public void Move(int delta)
    {
        if (FilteredItems.Count == 0)
        {
            return;
        }

        SelectedIndex = ((SelectedIndex + delta) % FilteredItems.Count + FilteredItems.Count) % FilteredItems.Count;
    }

    public MarkdownSlashMenuItem? Confirm() => SelectedItem;

    /// <summary>默认项集（全块类型，标签经库内本地化）。</summary>
    public static IReadOnlyList<MarkdownSlashMenuItem> CreateDefaultItems() =>
    [
        new(MarkdownLocalization.GetResource(MarkdownL.SelectionHeading1), MarkdownEditorAction.Heading1, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SelectionHeading2), MarkdownEditorAction.Heading2, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashHeading3), MarkdownEditorAction.Heading3, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SelectionList), MarkdownEditorAction.UnorderedList, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashNumberedList), MarkdownEditorAction.OrderedList, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashTaskList), MarkdownEditorAction.TaskList, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashCodeBlock), MarkdownEditorAction.CodeFence, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashQuote), MarkdownEditorAction.Quote, null),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashTable), null,
            "|  |  |  |\n| --- | --- | --- |\n|  |  |  |"),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashDivider), null, "---"),
        new(MarkdownLocalization.GetResource(MarkdownL.SlashImage), MarkdownEditorAction.Image, null),
    ];
}
