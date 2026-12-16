using CodeWF.Avalonia.Markdown.Core.Blocks;

namespace CodeWF.Avalonia.Markdown.Core;

public sealed class MarkdownBlockEditorCore
{
    private readonly List<MarkdownBlockModel> _models;

    public MarkdownBlockEditorCore(List<MarkdownBlockModel> models) => _models = models;

    public IReadOnlyList<MarkdownBlockModel> Blocks => _models;

    public int Count => _models.Count;

        public sealed record BlockEditResult(bool Changed, int FocusIndex, int Caret);

        public bool EnsureFirstBlock()
    {
        if (_models.Count > 0) return false;
        _models.Add(new MarkdownBlockModel { Kind = MarkdownBlockKind.Paragraph });
        return true;
    }

        public BlockEditResult Enter(int index, int caret)
    {
        if (index < 0 || index >= _models.Count)
            return new BlockEditResult(false, Math.Clamp(index, 0, Math.Max(0, _models.Count - 1)), caret);

        var model = _models[index];
        
        if (model.Kind is MarkdownBlockKind.Code or MarkdownBlockKind.Raw)
            return new BlockEditResult(false, index, caret);
        caret = Math.Clamp(caret, 0, model.Text.Length);
        var next = new MarkdownBlockModel
        {
            Kind = model.Kind == MarkdownBlockKind.Heading ? MarkdownBlockKind.Paragraph : model.Kind,
            Text = model.Text[caret..],
            IndentLevel = model.IndentLevel,
            QuoteDepth = model.QuoteDepth,
            IsTask = model.IsTask,
            IsOrdered = model.IsOrdered,
            OrderedNumber = model.OrderedNumber + (model.IsOrdered ? 1 : 0),
            
            Source = model.Kind is MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote ? model.Source : null
        };
        model.Text = model.Text[..caret];
        var focusIndex = index + 1;
        if (model.Kind == MarkdownBlockKind.ListItem && model.Text.Length == 0)
        {
            
            model.Kind = MarkdownBlockKind.Paragraph;
            model.IsTask = model.IsOrdered = false;
            focusIndex = index;
        }
        else
        {
            _models.Insert(index + 1, next);
            if (model.IsOrdered)
            {
                for (var following = index + 2; following < _models.Count; following++)
                {
                    var item = _models[following];
                    if (!ReferenceEquals(item.Source, model.Source)) break;
                    if (item.IsOrdered && item.IndentLevel == model.IndentLevel) item.OrderedNumber++;
                }
            }
        }

        return new BlockEditResult(true, focusIndex, 0);
    }

        public BlockEditResult? MergeForward(int index)
    {
        if (index < 0 || index >= _models.Count - 1) return null;
        var current = _models[index];
        if (current.Kind is MarkdownBlockKind.Code or MarkdownBlockKind.Raw) return null;
        var next = _models[index + 1];
        if (next.Kind is MarkdownBlockKind.Code or MarkdownBlockKind.Raw) return null;
        var caret = current.Text.Length;
        current.Text += next.Text;
        _models.RemoveAt(index + 1);
        return new BlockEditResult(true, index, caret);
    }

        public BlockEditResult? Backspace(int index)
    {
        if (index < 0 || index >= _models.Count) return null;
        var current = _models[index];
        if (current.Kind is MarkdownBlockKind.Code or MarkdownBlockKind.Raw) return null;
        if (current.Kind is MarkdownBlockKind.Heading or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote)
        {
            
            current.Kind = MarkdownBlockKind.Paragraph;
            current.HeadingLevel = current.QuoteDepth = current.IndentLevel = 0;
            current.IsTask = current.IsOrdered = false;
            return new BlockEditResult(true, index, 0);
        }

        var adjacent = index - 1;
        if (adjacent < 0 || adjacent >= _models.Count
            || _models[adjacent].Kind is not (MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading
                or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote))
            return null;
        var left = _models[adjacent];
        var caret = left.Text.Length;
        left.Text += current.Text;
        _models.RemoveAt(index);
        return new BlockEditResult(true, adjacent, caret);
    }

        public bool ConvertBlock(int index, MarkdownBlockKind kind, int headingLevel = 0,
        bool isTask = false, bool isOrdered = false)
    {
        if (index < 0 || index >= _models.Count) return false;
        if (kind is not (MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading
                or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote)
            || _models[index].Kind is not (MarkdownBlockKind.Paragraph or MarkdownBlockKind.Heading
                or MarkdownBlockKind.ListItem or MarkdownBlockKind.Quote))
            return false;
        var model = _models[index];
        model.Kind = kind;
        model.HeadingLevel = kind == MarkdownBlockKind.Heading ? Math.Clamp(headingLevel, 1, 6) : 0;
        model.IsTask = kind == MarkdownBlockKind.ListItem && isTask;
        model.IsOrdered = kind == MarkdownBlockKind.ListItem && isOrdered;
        model.OrderedNumber = kind == MarkdownBlockKind.ListItem && isOrdered ? 1 : 0;
        model.QuoteDepth = kind == MarkdownBlockKind.Quote ? Math.Max(1, model.QuoteDepth) : 0;
        if (kind != MarkdownBlockKind.ListItem) model.IndentLevel = 0;
        model.IsChecked = false;
        return true;
    }

        public BlockEditResult? EnterBlockMarker(int index, string text, int start, int end, string input)
    {
        if (index < 0 || index >= _models.Count || input.Length == 0 || !input.Contains(' ')
            || input.AsSpan().ContainsAny('\r', '\n')) return null;
        var model = _models[index];
        if (model.Kind is not (MarkdownBlockKind.Paragraph or MarkdownBlockKind.Quote)
            || start < 0 || end < start || end > text.Length) return null;

        var edited = text.Remove(start, end - start).Insert(start, input);
        var marker = 0;
        while (marker < 3 && marker < edited.Length && edited[marker] == ' ') marker++;
        
        if (marker == 3 && marker < edited.Length && edited[marker] == ' ') return null;
        var caret = start + input.Length;
        if (caret <= marker || caret > edited.Length) return null;
        var rest = edited[marker..];

        MarkdownBlockKind kind; int headingLevel = 0, orderedNumber = 0, markerLength;
        var ordered = false;
        var isTask = false;
        var taskChecked = false;
        if (rest.Length > 1 && rest[0] == '>' && rest[1] is ' ' or '\t')
        {
            kind = MarkdownBlockKind.Quote; markerLength = 2;
        }
        else if (model.Kind == MarkdownBlockKind.Quote)
        {
            
            return null;
        }
        else if (rest.Length > 1 && rest[0] == '#' && (markerLength = rest.TakeWhile(c => c == '#').Count()) is >= 1 and <= 6
            && markerLength < rest.Length && rest[markerLength] == ' ')
        {
            kind = MarkdownBlockKind.Heading; headingLevel = markerLength; markerLength++;
        }
        else if (rest.Length > 1 && (rest[0] is '-' or '*' or '+') && rest[1] == ' ')
        {
            kind = MarkdownBlockKind.ListItem; markerLength = 2;
        }
        else if (TryParseOrderedMarker(rest, out orderedNumber, out markerLength))
        {
            kind = MarkdownBlockKind.ListItem; ordered = true;
        }
        else if (TryParseTaskMarker(rest, out taskChecked, out markerLength))
        {
            kind = MarkdownBlockKind.ListItem; isTask = true;
        }
        else return null;

        
        if (caret < marker + markerLength) return null;
        var body = marker + markerLength;
        while (body < edited.Length && edited[body] is ' ' or '\t') body++;

        model.HeadingLevel = 0; model.IsTask = false; model.IsChecked = false;
        switch (kind)
        {
            case MarkdownBlockKind.Heading:
                model.Kind = MarkdownBlockKind.Heading;
                model.HeadingLevel = headingLevel;
                model.QuoteDepth = 0; model.IndentLevel = 0; model.IsOrdered = false; model.OrderedNumber = 0;
                break;
            case MarkdownBlockKind.ListItem when ordered:
                model.Kind = MarkdownBlockKind.ListItem;
                model.IsOrdered = true; model.OrderedNumber = orderedNumber;
                model.QuoteDepth = 0; model.IndentLevel = 0;
                break;
            case MarkdownBlockKind.ListItem when isTask:
                model.Kind = MarkdownBlockKind.ListItem;
                model.IsTask = true; model.IsChecked = taskChecked;
                model.IsOrdered = false; model.OrderedNumber = 0;
                model.QuoteDepth = 0; model.IndentLevel = 0;
                break;
            case MarkdownBlockKind.ListItem:
                model.Kind = MarkdownBlockKind.ListItem;
                model.IsOrdered = false; model.OrderedNumber = 0;
                model.QuoteDepth = 0; model.IndentLevel = 0;
                break;
            default:
                model.QuoteDepth = model.Kind == MarkdownBlockKind.Quote ? model.QuoteDepth + 1 : 1;
                model.Kind = MarkdownBlockKind.Quote;
                break;
        }
        model.Text = edited[body..];
        model.Source ??= new MarkdownBlockSource(string.Empty, string.Empty, string.Empty, "\n", string.Empty) { IsGenerated = true };
        return new BlockEditResult(true, index,
            Math.Min(Math.Max(0, caret - body), model.Text.Length));
    }

        private static bool TryParseOrderedMarker(string rest, out int number, out int markerLength)
    {
        number = 0; markerLength = 0;
        var digits = 0;
        while (digits < rest.Length && digits < 9 && rest[digits] is >= '0' and <= '9') digits++;
        if (digits == 0 || digits >= rest.Length || rest[digits] is not ('.' or ')') || digits + 1 >= rest.Length
            || rest[digits + 1] != ' ') return false;
        if (!int.TryParse(rest[..digits], out number)) return false;
        markerLength = digits + 2;
        return true;
    }

        private static bool TryParseTaskMarker(string rest, out bool checked_, out int markerLength)
    {
        checked_ = false; markerLength = 0;
        
        if (rest.Length >= 3 && rest[0] == '[' && rest[1] == ']' && rest[2] == ' ')
        {
            markerLength = 3;
            return true;
        }

        if (rest.Length >= 4 && rest[0] == '[' && rest[2] == ']' && rest[3] == ' '
            && rest[1] is ' ' or 'x' or 'X')
        {
            checked_ = rest[1] is 'x' or 'X';
            markerLength = 4;
            return true;
        }

        return false;
    }

        public BlockEditResult? EnterFenceMarker(int index, string text, int start, int end, string input)
    {
        if (index < 0 || index >= _models.Count) return null;
        var model = _models[index];
        if (model.Kind != MarkdownBlockKind.Paragraph
            || start < 0 || end < start || end > text.Length || input.Length < 3) return null;

        var edited = text.Remove(start, end - start).Insert(start, input);
        var marker = 0;
        while (marker < 3 && marker < edited.Length && edited[marker] == ' ') marker++;
        if (edited.Length - marker < 3 || edited[marker] != '`' || edited[marker + 1] != '`' || edited[marker + 2] != '`')
            return null;

        var language = edited[(marker + 3)..].Trim();
        
        
        if (language.Contains(' ') || language.Contains('`')) return null;
        model.Kind = MarkdownBlockKind.Code;
        model.IsFenced = true;
        model.Language = language;
        model.Text = string.Empty;
        model.QuoteDepth = 0; model.IndentLevel = 0; model.HeadingLevel = 0;
        model.IsTask = false; model.IsOrdered = false; model.OrderedNumber = 0;
        model.Source ??= new MarkdownBlockSource(string.Empty, string.Empty, string.Empty, "\n", string.Empty) { IsGenerated = true };
        return new BlockEditResult(true, index, 0);
    }

        public bool IndentListItem(int index, int delta)
    {
        if (index < 0 || index >= _models.Count) return false;
        var model = _models[index];
        if (model.Kind != MarkdownBlockKind.ListItem) return false;
        model.IndentLevel = Math.Max(0, model.IndentLevel + delta);
        return true;
    }
}
