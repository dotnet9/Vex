namespace CodeWF.Avalonia.Markdown.Editor.Services;

public sealed class MarkdownCaretEventArgs : EventArgs
{
    public MarkdownCaretEventArgs(int line, int column, int lineCount)
    {
        Line = line;
        Column = column;
        LineCount = Math.Max(1, lineCount);
    }

    public int Line { get; }

    public int Column { get; }

    public int LineCount { get; }
}

public sealed class MarkdownEditorSearchResultEventArgs : EventArgs
{
    public MarkdownEditorSearchResultEventArgs(string message, int currentIndex, int totalCount)
    {
        Message = message;
        CurrentIndex = currentIndex;
        TotalCount = totalCount;
    }

    public string Message { get; }

    public int CurrentIndex { get; }

    public int TotalCount { get; }
}

public sealed class MarkdownEditorActionEventArgs : EventArgs
{
    public MarkdownEditorActionEventArgs(MarkdownEditorAction action)
    {
        Action = action;
    }

    public MarkdownEditorAction Action { get; }
}
