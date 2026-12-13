using CodeWF.Avalonia.Markdown.Editor.Services;

namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public sealed record MarkdownSlashMenuItem(string Label, MarkdownEditorAction? Action, string? InsertTemplate);

public sealed class MarkdownSlashMenuViewModel
{
    private readonly IReadOnlyList<MarkdownSlashMenuItem> _items;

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

        public void Move(int delta)
    {
        if (FilteredItems.Count == 0)
        {
            return;
        }

        SelectedIndex = ((SelectedIndex + delta) % FilteredItems.Count + FilteredItems.Count) % FilteredItems.Count;
    }

    public MarkdownSlashMenuItem? Confirm() => SelectedItem;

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
