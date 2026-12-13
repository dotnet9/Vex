namespace CodeWF.Avalonia.Markdown.Editor.Controls;

public sealed record MarkdownLiveEditorSnapshot
{
    private string? _text;
    private readonly int _textLength;
    private readonly Func<string>? _materializer;

    public string Text => _text ??= _materializer!();
    public int TextLength => _text?.Length ?? _textLength;
    public int ActiveBlock { get; }
    public int SelectionStart { get; }
    public int SelectionEnd { get; }

    public MarkdownLiveEditorSnapshot(string text, int activeBlock, int selectionStart, int selectionEnd)
    {
        _text = text;
        _textLength = text.Length;
        ActiveBlock = activeBlock;
        SelectionStart = selectionStart;
        SelectionEnd = selectionEnd;
    }

    internal MarkdownLiveEditorSnapshot(Func<string> materializer, int textLength,
        int activeBlock, int selectionStart, int selectionEnd)
    {
        _materializer = materializer;
        _textLength = textLength;
        ActiveBlock = activeBlock;
        SelectionStart = selectionStart;
        SelectionEnd = selectionEnd;
    }

        public bool Equals(MarkdownLiveEditorSnapshot? other) =>
        other is not null
        && TextLength == other.TextLength
        && ActiveBlock == other.ActiveBlock
        && SelectionStart == other.SelectionStart
        && SelectionEnd == other.SelectionEnd
        && string.Equals(Text, other.Text, StringComparison.Ordinal);

    public override int GetHashCode() =>
        HashCode.Combine(TextLength, ActiveBlock, SelectionStart, SelectionEnd);
}
public sealed record MarkdownLiveEditorState(MarkdownLiveEditorSnapshot Current,
    IReadOnlyList<MarkdownLiveEditorSnapshot> Undo, IReadOnlyList<MarkdownLiveEditorSnapshot> Redo)
{
        internal IReadOnlyList<object>? InternalUndo { get; init; }

    internal IReadOnlyList<object>? InternalRedo { get; init; }

    internal Func<IReadOnlyList<MarkdownLiveEditorSnapshot>>? UndoMaterializer { get; init; }
    internal Func<IReadOnlyList<MarkdownLiveEditorSnapshot>>? RedoMaterializer { get; init; }
}
