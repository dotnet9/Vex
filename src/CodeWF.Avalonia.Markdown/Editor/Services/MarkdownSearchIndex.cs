using AvaloniaEdit;
using AvaloniaEdit.Document;
using System.Text.RegularExpressions;
using CodeWF.Avalonia.Markdown.Search;

namespace CodeWF.Avalonia.Markdown.Editor.Services;

internal enum MarkdownSearchFailure
{
    InvalidRegex,
    TimedOut
}

internal readonly record struct MarkdownSearchMatch(int Index, int Length, Match? RegexMatch = null);

internal sealed class MarkdownSearchIndex(TextDocument document)
{
    private string? _text;
    private ITextSourceVersion? _version;
    private string? _searchText;
    private bool _isMatchCase;
    private bool _isWholeWord;
    private bool _isRegex;
    private List<MarkdownSearchMatch> _matches = [];
    private MarkdownSearchFailure? _failure;
    private string? _failureDetail;

    internal int TextReadCount { get; private set; }
    internal int EvaluationCount { get; private set; }

    internal IReadOnlyList<MarkdownSearchMatch> GetMatches(
        MarkdownEditorSearchCommand command,
        out MarkdownSearchFailure? failure,
        out string? failureDetail)
    {
        var version = document.Version;
        if (!ReferenceEquals(version, _version))
        {
            _version = version;
            _text = document.Text;
            TextReadCount++;
            _searchText = null;
        }

        if (!string.Equals(_searchText, command.SearchText, StringComparison.Ordinal)
            || _isMatchCase != command.IsMatchCase
            || _isWholeWord != command.IsWholeWord
            || _isRegex != command.IsRegex)
        {
            _searchText = command.SearchText;
            _isMatchCase = command.IsMatchCase;
            _isWholeWord = command.IsWholeWord;
            _isRegex = command.IsRegex;
            Evaluate(command);
        }

        failure = _failure;
        failureDetail = _failureDetail;
        return _matches;
    }

    private void Evaluate(MarkdownEditorSearchCommand command)
    {
        EvaluationCount++;
        var result = MarkdownTextSearch.FindAll(
            _text ?? string.Empty,
            command.SearchText,
            command.IsMatchCase,
            command.IsWholeWord,
            command.IsRegex,
            out var textFailure,
            out _failureDetail);
        _failure = textFailure switch
        {
            MarkdownTextSearchFailure.InvalidRegex => MarkdownSearchFailure.InvalidRegex,
            MarkdownTextSearchFailure.TimedOut => MarkdownSearchFailure.TimedOut,
            _ => null,
        };
        switch (textFailure)
        {
            case MarkdownTextSearchFailure.InvalidRegex:
                CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownSearchIndex] invalid regex: {_failureDetail}");
                break;
            case MarkdownTextSearchFailure.TimedOut:
                CodeWF.Toolkit.Logging.Logger.Debug($"[MarkdownSearchIndex] timed out: {_failureDetail}");
                break;
        }

        _matches = result
            .Select(match => new MarkdownSearchMatch(match.Index, match.Length, match.RegexMatch))
            .ToList();
    }
}
