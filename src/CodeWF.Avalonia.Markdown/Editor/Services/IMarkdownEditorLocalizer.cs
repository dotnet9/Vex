namespace CodeWF.Avalonia.Markdown.Editor.Services;

public enum MarkdownEditorText
{
    BoldPlaceholder,
    ItalicPlaceholder,
    InlineCodePlaceholder,
    LinkPlaceholder,
    ImageAltPlaceholder,
    CodeFencePlaceholder,
    MathPlaceholder,
    TableColumn,
    TableValue,
    TableItem,
    TableDescription,
    EnterSearchTextFirst,
    SearchNoMatchFormat,
    SearchFoundOnLineFormat,
    SearchFoundWrappedOnLineFormat,
    SearchReplacedNextFormat,
    SearchReplacedAllFormat,
    SearchMatchCountFormat,
    SearchInvalidRegexFormat,
    SearchTimedOutFormat
}

public interface IMarkdownEditorLocalizer
{
        string Get(MarkdownEditorText text);

        string Format(MarkdownEditorText text, params object?[] args);
}
