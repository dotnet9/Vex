using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using CodeWF.Avalonia.Markdown.Search;
using CodeWF.Toolkit.EventBus;
using Microsoft.Extensions.DependencyInjection;
using Vex.Core.Messaging;
using Vex.Core.Services;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views;

public partial class MarkdownPreviewView
{
    private readonly PreviewSearchCursor _previewCursor = new();
    private List<(int Start, int Length, Match? RegexMatch)> _previewSourceMatches = [];
    private (string Text, bool MatchCase, bool WholeWord, bool Regex)? _previewSearchQuery;
    private string? _previewCursorMarkdown;

    [EventHandler]
    private void OnEditorSearch(EditorSearchCommand command)
    {
        if (_viewModel is null || !IsEffectivelyVisible) return;
        var workbench = _viewModel.Workbench;
        if (EditorSearchRouting.Resolve(workbench.IsSourceVisible, workbench.IsInstantEditing, workbench.LiveEditor is not null)
            != EditorSearchTarget.Preview)
        {
            return;
        }

        switch (command.Action)
        {
            case EditorSearchAction.Count:
                PreviewSearchCount(command);
                break;
            case EditorSearchAction.FindNext:
                PreviewSearchMove(command, forward: true);
                break;
            case EditorSearchAction.FindPrev:
                PreviewSearchMove(command, forward: false);
                break;
            case EditorSearchAction.ReplaceNext:
                PreviewSearchReplace(command, all: false);
                break;
            case EditorSearchAction.ReplaceAll:
                PreviewSearchReplace(command, all: true);
                break;
        }
    }

    private void PreviewSearchCount(EditorSearchCommand command)
    {
        RefreshSourceMatches(command);
        PublishPreviewSearchResult(_previewCursor.Count > 0 ? 1 : 0, _previewCursor.Count);
    }

    private void PreviewSearchMove(EditorSearchCommand command, bool forward)
    {
        RefreshSourceMatches(command);
        if (_previewCursor.Count == 0)
        {
            PublishPreviewSearchResult(0, 0);
            return;
        }

        if (forward) _previewCursor.MoveNext(); else _previewCursor.MovePrevious();
        SyncViewerCurrentMatch();
        StopReadingRestore();
        _scrollRequestVersion++;
        PublishPreviewSearchResult(_previewCursor.CurrentIndex + 1, _previewCursor.Count);
    }

    private void PreviewSearchReplace(EditorSearchCommand command, bool all)
    {
        if (_viewModel is null || _viewModel.IsPresenting) return;
        RefreshSourceMatches(command);
        if (_previewCursor.Count == 0)
        {
            PublishPreviewSearchResult(0, 0);
            return;
        }

        var markdown = _viewModel.Markdown;
        if (all)
        {
            var replacements = new List<string>(_previewSourceMatches.Count);
            for (var i = 0; i < _previewSourceMatches.Count; i++)
            {
                if (!TryPreviewReplacement(command, _previewSourceMatches[i].RegexMatch, out var replacement)) return;
                replacements.Add(replacement);
            }

            var builder = new StringBuilder(markdown.Length);
            var offset = 0;
            for (var i = 0; i < _previewSourceMatches.Count; i++)
            {
                var (start, length, _) = _previewSourceMatches[i];
                builder.Append(markdown, offset, start - offset);
                builder.Append(replacements[i]);
                offset = start + length;
            }
            builder.Append(markdown, offset, markdown.Length - offset);
            ApplyPreviewReplacement(command, markdown, builder.ToString());
            return;
        }

        // 无当前项先定位（与源码/即时首击语义一致），有当前项替换当前高亮项。
        if (!_previewCursor.HasCurrent)
        {
            _previewCursor.MoveNext();
            SyncViewerCurrentMatch();
            StopReadingRestore();
            _scrollRequestVersion++;
            PublishPreviewSearchResult(_previewCursor.CurrentIndex + 1, _previewCursor.Count);
            return;
        }

        var target = _previewCursor.Current;
        var sourceMatch = _previewSourceMatches[_previewCursor.CurrentIndex];
        if (!TryPreviewReplacement(command, sourceMatch.RegexMatch, out var replacementText)) return;
        var replaced = markdown.Remove(target.Start, target.Length).Insert(target.Start, replacementText);
        ApplyPreviewReplacement(command, markdown, replaced, target.Start, replacementText.Length);
    }

    private void ApplyPreviewReplacement(
        EditorSearchCommand command,
        string expectedMarkdown,
        string newMarkdown,
        int replacedStart = -1,
        int replacementLength = 0)
    {
        if (_viewModel is null || !_viewModel.CommitDocumentEdit(expectedMarkdown, newMarkdown))
        {
            RefreshSourceMatches(command);
            PublishPreviewSearchResult(_previewCursor.HasCurrent ? _previewCursor.CurrentIndex + 1 : 0, _previewCursor.Count);
            return;
        }

        StopReadingRestore();
        _scrollRequestVersion++;
        RefreshSourceMatches(command);
        if (replacedStart >= 0)
        {
            _previewCursor.AdvanceAfterReplace(replacedStart, replacementLength, CurrentRanges());
            SyncViewerCurrentMatchAfterRender();
        }
        PublishPreviewSearchResult(_previewCursor.HasCurrent ? _previewCursor.CurrentIndex + 1 : 0, _previewCursor.Count);
    }

    private void RefreshSourceMatches(EditorSearchCommand command)
    {
        if (_viewModel is null) return;
        var query = PreviewQuery(command);
        var markdown = _viewModel.Markdown;
        if (_previewSearchQuery == query && _previewCursorMarkdown == markdown)
        {
            return;
        }

        _previewSourceMatches = MarkdownTextSearch.FindAll(
            markdown, command.SearchText,
            command.IsMatchCase, command.IsWholeWord, command.IsRegex,
            out var failure, out var failureDetail)
            .Select(match => (match.Index, match.Length, match.RegexMatch))
            .ToList();
        _previewSearchQuery = query;
        _previewCursorMarkdown = markdown;
        if (failure is not null)
        {
            _previewSourceMatches = [];
            _previewCursor.Reset([]);
            PreviewMarkdownViewer.ClearSearch();
            PublishPreviewSearchStatus(App.Services.GetRequiredService<IAppLocalizer>()
                .Format(VexL.FindRegexInvalid, failureDetail ?? string.Empty));
            return;
        }

        _previewCursor.Reset(CurrentRanges());
        RunPreviewFind(command);
    }

    private List<(int Start, int Length)> CurrentRanges() =>
        _previewSourceMatches.Select(match => (match.Start, match.Length)).ToList();

    private void RunPreviewFind(EditorSearchCommand command) =>
        PreviewMarkdownViewer.Find(command.SearchText, command.IsMatchCase, command.IsWholeWord, command.IsRegex);

    private void SyncViewerCurrentMatch() =>
        SyncViewerCurrentMatchAt(_previewCursor.CurrentIndex);

    private void SyncViewerCurrentMatchAfterRender()
    {
        var ordinal = _previewCursor.CurrentIndex;
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            PreviewMarkdownViewer.SearchChanged -= handler;
            Dispatcher.UIThread.Post(() => SyncViewerCurrentMatchAt(ordinal), DispatcherPriority.Background);
        };
        PreviewMarkdownViewer.SearchChanged += handler;
    }

    private void SyncViewerCurrentMatchAt(int ordinal)
    {
        var viewerCount = PreviewMarkdownViewer.MatchCount;
        if (viewerCount == 0 || ordinal < 0) return;
        PreviewMarkdownViewer.SelectSearchMatch(Math.Min(ordinal, viewerCount - 1));
    }

    private static (string Text, bool MatchCase, bool WholeWord, bool Regex) PreviewQuery(EditorSearchCommand command) =>
        (command.SearchText, command.IsMatchCase, command.IsWholeWord, command.IsRegex);

    private bool TryPreviewReplacement(EditorSearchCommand command, Match? regexMatch, out string replacement)
    {
        replacement = command.ReplacementText;
        if (!command.IsRegex || regexMatch is null) return true;
        try
        {
            replacement = regexMatch.Result(command.ReplacementText);
            return true;
        }
        catch (ArgumentException exception)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MarkdownPreviewView] {exception}", exception);
            PublishPreviewSearchStatus(App.Services.GetRequiredService<IAppLocalizer>()
                .Format(VexL.FindRegexInvalid, exception.Message));
            return false;
        }
    }

    private void PublishPreviewSearchResult(int current, int total)
    {
        var localizer = App.Services.GetRequiredService<IAppLocalizer>();
        var message = total > 0
            ? localizer.Format(VexL.FindCountMatches, total)
            : localizer.Get(VexL.FindCountNone);
        EventBus.Default.Publish(new EditorSearchResultCommand(message, current, total));
    }

    private void PublishPreviewSearchStatus(string message) =>
        EventBus.Default.Publish(new EditorSearchResultCommand(message, 0, 0));
}
