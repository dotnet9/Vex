namespace CodeWF.Avalonia.Markdown.Editor.Controls;

/// <summary>临时演练或切换文档时保存正文、活动块、选择及跨块撤销历史。</summary>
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

    /// <summary>
    /// 值相等按可见状态（正文、活动块、选区）判定。编译器为 record 合成的相等会把物化委托
    /// 也算进去，而 <c>CaptureText()</c> 每次捕获返回的都是新闭包——同一状态的两份快照会被判成不等。
    /// </summary>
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
    /// <summary>
    /// 操作式撤销条目（文本编辑=块级翻转量，其余=整篇快照）。视图内 CaptureState/RestoreState
    /// 走此通道，撤销粒度与内存特性得以跨视图切换保留；null 表示旧快照契约（整栈降级为快照条目）。
    /// </summary>
    internal IReadOnlyList<object>? InternalUndo { get; init; }

    internal IReadOnlyList<object>? InternalRedo { get; init; }

    internal Func<IReadOnlyList<MarkdownLiveEditorSnapshot>>? UndoMaterializer { get; init; }
    internal Func<IReadOnlyList<MarkdownLiveEditorSnapshot>>? RedoMaterializer { get; init; }
}
