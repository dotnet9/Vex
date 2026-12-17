using System.Text;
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
    private (string Text, bool MatchCase, bool WholeWord, bool Regex)? _previewSearchQuery;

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
        var total = RunPreviewFind(command);
        PublishPreviewSearchResult(total > 0 ? 1 : 0, total);
    }

    private void PreviewSearchMove(EditorSearchCommand command, bool forward)
    {
        if (_previewSearchQuery != PreviewQuery(command)) RunPreviewFind(command);
        if (PreviewMarkdownViewer.MatchCount == 0)
        {
            PublishPreviewSearchResult(0, 0);
            return;
        }

        var moved = forward ? PreviewMarkdownViewer.FindNext() : PreviewMarkdownViewer.FindPrevious();
        if (!moved)
        {
            PublishPreviewSearchResult(0, 0);
            return;
        }

        StopReadingRestore();
        _scrollRequestVersion++;
        PublishPreviewSearchResult(PreviewMarkdownViewer.CurrentMatchIndex + 1, PreviewMarkdownViewer.MatchCount);
    }

    private void PreviewSearchReplace(EditorSearchCommand command, bool all)
    {
        if (_viewModel is null || _viewModel.IsPresenting) return;
        var markdown = _viewModel.Markdown;
        var matches = MarkdownTextSearch.FindAll(
            markdown, command.SearchText,
            command.IsMatchCase, command.IsWholeWord, command.IsRegex,
            out var failure, out var failureDetail);
        if (failure is not null)
        {
            PublishPreviewSearchStatus(App.Services.GetRequiredService<IAppLocalizer>()
                .Format(VexL.FindRegexInvalid, failureDetail ?? string.Empty));
            return;
        }
        if (matches.Count == 0)
        {
            PublishPreviewSearchResult(0, 0);
            return;
        }

        string newMarkdown;
        if (all)
        {
            var replacements = new List<string>(matches.Count);
            foreach (var match in matches)
            {
                if (!TryPreviewReplacement(command, match, out var replacement)) return;
                replacements.Add(replacement);
            }
            var builder = new StringBuilder(markdown.Length);
            var offset = 0;
            for (var i = 0; i < matches.Count; i++)
            {
                builder.Append(markdown, offset, matches[i].Index - offset);
                builder.Append(replacements[i]);
                offset = matches[i].Index + matches[i].Length;
            }
            builder.Append(markdown, offset, markdown.Length - offset);
            newMarkdown = builder.ToString();
        }
        else
        {
            if (_previewSearchQuery != PreviewQuery(command)) RunPreviewFind(command);
            if (!TryPreviewReplacement(command, matches[0], out var replacement)) return;
            newMarkdown = markdown.Remove(matches[0].Index, matches[0].Length).Insert(matches[0].Index, replacement);
        }

        if (!_viewModel.CommitDocumentEdit(markdown, newMarkdown)) return;
        StopReadingRestore();
        _scrollRequestVersion++;
        RunPreviewFind(command);
        PublishPreviewSearchResult(
            PreviewMarkdownViewer.MatchCount > 0 ? 1 : 0,
            PreviewMarkdownViewer.MatchCount);
    }

    private int RunPreviewFind(EditorSearchCommand command)
    {
        var total = PreviewMarkdownViewer.Find(command.SearchText, command.IsMatchCase, command.IsWholeWord, command.IsRegex);
        _previewSearchQuery = PreviewQuery(command);
        return total;
    }

    private static (string Text, bool MatchCase, bool WholeWord, bool Regex) PreviewQuery(EditorSearchCommand command) =>
        (command.SearchText, command.IsMatchCase, command.IsWholeWord, command.IsRegex);

    private bool TryPreviewReplacement(EditorSearchCommand command, MarkdownTextSearchMatch match, out string replacement)
    {
        replacement = command.ReplacementText;
        if (!command.IsRegex || match.RegexMatch is null) return true;
        try
        {
            replacement = match.RegexMatch.Result(command.ReplacementText);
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
