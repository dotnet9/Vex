using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CodeWF.Avalonia.Markdown.Controls;
using CodeWF.Avalonia.Markdown.Shared.Rendering;
using CodeWF.Toolkit.EventBus;
using ReactiveUI;
using Vex.Core.Messaging;
using Vex.Core.Regions;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Shell.ViewModels;

public sealed class ShellOutlineViewModel : ReactiveObject, IRegionTabItem
{
    private readonly IShellStatusPublisher _statusPublisher;
    private int _lastCaretLine = 1;
    private int _lastLineCount = 1;
    private readonly IAppSettingsStore? _settingsStore;
    private readonly IWorkspaceDocumentState? _document;
    private readonly ShellWindowLayoutViewModel _layout;
    private MarkdownOutlinePanel? _panel;
    private IReadOnlyList<MarkdownOutlineItem> _items = [];
    private IReadOnlyList<string> _expansionKeys = [];

    public ShellOutlineViewModel(IShellStatusPublisher statusPublisher,
        ShellWindowLayoutViewModel layout, IAppSettingsStore? settingsStore = null,
        IWorkspaceDocumentState? document = null)
    {
        _statusPublisher = statusPublisher;
        _layout = layout;
        _settingsStore = settingsStore;
        _document = document;
        _showOutlineNumbers = settingsStore?.Current.ShowOutlineNumbers ?? false;
        ToggleOutlineCommand = ReactiveCommand.Create(ToggleOutline);
        CodeWF.Toolkit.EventBus.EventBus.Default.Subscribe(this);
    }

    public string? TitleKey { get; } = VexL.SidebarOutline;

    private IReadOnlyList<OutlineRow> _currentRows = [];

        public IReadOnlyList<OutlineRow> OutlineItems => _currentRows;

    private OutlineRow? _currentOutlineItem;

        public OutlineRow? CurrentOutlineItem
    {
        get => _currentOutlineItem;
        private set
        {
            if (!SetProperty(ref _currentOutlineItem, value)) return;
            _panel?.CurrentRow = value;
        }
    }

    private bool _showOutlineNumbers;

        public bool ShowOutlineNumbers
    {
        get => _showOutlineNumbers;
        set
        {
            if (_showOutlineNumbers == value) return;
            _showOutlineNumbers = value;
            _settingsStore?.Update(settings => settings with { ShowOutlineNumbers = value });
            OnPropertyChanged(nameof(ShowOutlineNumbers));
        }
    }

        public ReactiveCommand<ReactiveUI.Primitives.RxVoid, ReactiveUI.Primitives.RxVoid> ToggleOutlineCommand { get; }

        public void ToggleOutline() => _layout.ToggleOutline();

        public void AttachPanel(MarkdownOutlinePanel panel)
    {
        if (ReferenceEquals(_panel, panel)) return;
        if (_panel is { } old)
        {
            old.NavigateRequested -= OnPanelNavigateRequested;
            old.ExpandedChanged -= OnPanelExpandedChanged;
        }

        _panel = panel;
        panel.NavigateRequested += OnPanelNavigateRequested;
        panel.ExpandedChanged += OnPanelExpandedChanged;
        ReapplyRows();
    }

    public void DetachPanel(MarkdownOutlinePanel panel)
    {
        if (!ReferenceEquals(_panel, panel)) return;
        panel.NavigateRequested -= OnPanelNavigateRequested;
        panel.ExpandedChanged -= OnPanelExpandedChanged;
        _panel = null;
    }

    [EventHandler]
    public void ApplyOutlineItemsChanged(OutlineItemsChangedCommand command)
    {
        
        
        
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyOutlineItemsChanged(command));
            return;
        }
        
        _items = command.Items;
        ReapplyRows();
        UpdateReadingState(_lastCaretLine, _lastLineCount);
    }

    [EventHandler]
    public void ApplyMarkdownTextChanged(MarkdownTextChangedCommand command)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyMarkdownTextChanged(command));
            return;
        }
        UpdateReadingState(command.CaretLine, command.LineCount);
    }

    [EventHandler]
    public void ApplyReadingPositionChanged(MarkdownReadingPositionChangedCommand command)
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyReadingPositionChanged(command));
            return;
        }
        UpdateReadingState(command.Line, _lastLineCount);
    }

        private void ReapplyRows()
    {
        var panel = _panel;
        if (panel is null) return;
        var rows = panel.SetItems(_items);
        var documentKey = OutlineExpansionState.PathKey(_document?.FilePath is { Length: > 0 } path
            ? path : "untitled");
        _expansionKeys = OutlineExpansionKey.BuildSequence(
            rows.Select(row => (row.Level, row.Title)), documentKey);
        var collapsed = OutlineExpansionState.Read(_settingsStore?.Current.CollapsedOutlineSections);
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].IsExpanded = !collapsed.Contains(_expansionKeys[i]);
        }

        _currentRows = rows;
        this.RaisePropertyChanged(nameof(OutlineItems));
        panel.RefreshRows();
        SyncCurrentToPanel();
    }

    private void OnPanelNavigateRequested(object? sender, OutlineRow row) => NavigateToOutlineItem(row);

    private void OnPanelExpandedChanged(object? sender, OutlineRow row)
    {
        
        var index = IndexOf(_currentRows, row);
        if (index >= 0 && index < _expansionKeys.Count)
        {
            var key = _expansionKeys[index];
            _settingsStore?.Update(settings => settings with
            {
                CollapsedOutlineSections = OutlineExpansionState.Set(settings.CollapsedOutlineSections, key, !row.IsExpanded)
            });
        }
    }

        private void UpdateReadingState(int caretLine, int lineCount)
    {
        _lastCaretLine = caretLine;
        _lastLineCount = lineCount;

        var panel = _panel;
        var rows = panel?.Rows ?? _currentRows;
        OutlineRow? current = null;
        foreach (var row in rows)
        {
            if (row.Line <= caretLine)
            {
                current = row;
            }
            else
            {
                break;
            }
        }

        CurrentOutlineItem = current;
    }

    private void SyncCurrentToPanel()
    {
        if (_panel is null) return;
        _panel.CurrentRow = CurrentOutlineItem;
    }

        public void NavigateToOutlineItem(OutlineRow row)
    {
        UpdateReadingState(row.Line, _lastLineCount);
        CodeWF.Toolkit.EventBus.EventBus.Default.Publish(new NavigateToLineCommand(row.Line));
        _statusPublisher.PublishResourceFormat(VexL.StatusNavigatedToOutlineFormat, row.Title);
    }

    private static int IndexOf(IReadOnlyList<OutlineRow> rows, OutlineRow? row)
    {
        if (row is null) return -1;
        for (var i = 0; i < rows.Count; i++)
        {
            if (ReferenceEquals(rows[i], row)) return i;
        }

        return -1;
    }

    private bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
        {
            return false;
        }

        this.RaiseAndSetIfChanged(ref storage, value, propertyName);
        return true;
    }

    private void OnPropertyChanged(string propertyName)
    {
        this.RaisePropertyChanged(propertyName);
    }
}
