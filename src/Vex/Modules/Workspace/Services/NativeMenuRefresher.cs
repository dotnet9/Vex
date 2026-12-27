using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using AwAUI.Platform;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Services;

internal sealed record MenuDynamicState(
    bool LineNumbers,
    bool WordCount,
    bool Watermark,
    int LanguageVersion,
    IReadOnlyList<string> RecentPaths)
{
    internal static MenuDynamicState From(WorkbenchViewModel vm) => new(
        vm.Writing.LineNumbers,
        vm.Writing.ShowCount,
        vm.Writing.ShowWatermark,
        vm.LanguageVersion,
        vm.RecentPaths);
}

internal sealed class NativeMenuRefresher : IDisposable
{
    private static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(120);

    private readonly WorkbenchViewModel _vm;
    private readonly Action<string> _openRecent;
    private readonly TimeSpan _debounce;
    private readonly Action<Action> _post;
    private readonly object _gate = new();
    private Timer? _timer;
    private bool _pending;
    private NativeMenuCatalog _catalog = null!;
    private MenuDynamicState _applied = null!;

    internal int AppliedRefreshes { get; private set; }

    public NativeMenuRefresher(WorkbenchViewModel vm, Action<string> openRecent)
        : this(vm, openRecent, DefaultDebounce, null)
    {
    }

    internal NativeMenuRefresher(WorkbenchViewModel vm, Action<string> openRecent, TimeSpan debounce, Action<Action>? post)
    {
        _vm = vm;
        _openRecent = openRecent;
        _debounce = debounce;
        _post = post ?? DefaultPost;
    }

    internal NativeMenu Attach()
    {
        if (_catalog is not null) return _catalog.Menu;
        _applied = MenuDynamicState.From(_vm);
        _catalog = MenuCatalog.BuildMenu(NativeMenuSource.From(_vm, _openRecent));
        _vm.PropertyChanged += OnVmPropertyChanged;
        return _catalog.Menu;
    }

    internal void Detach()
    {
        if (_catalog is null) return;
        _vm.PropertyChanged -= OnVmPropertyChanged;
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
        }
        _catalog = null!;
    }

    public void Dispose() => Detach();

    internal void RefreshNow()
    {
        if (_catalog is null) return;
        var next = MenuDynamicState.From(_vm);
        var previous = _applied;
        var checksChanged = previous.LineNumbers != next.LineNumbers
            || previous.WordCount != next.WordCount
            || previous.Watermark != next.Watermark;
        var recentChanged = !previous.RecentPaths.SequenceEqual(next.RecentPaths, StringComparer.Ordinal);
        var languageChanged = previous.LanguageVersion != next.LanguageVersion;
        if (!checksChanged && !recentChanged && !languageChanged) return;
        if (languageChanged)
        {
            var original = _catalog.Menu;
            original.Items.Clear();
            var fresh = MenuCatalog.BuildMenu(NativeMenuSource.From(_vm, _openRecent));
            foreach (var child in fresh.Menu.Items)
            {
                original.Items.Add(child);
            }
            _catalog = fresh with { Menu = original };
        }
        else
        {
            if (checksChanged)
            {
                _catalog.LineNumbers.IsChecked = next.LineNumbers;
                _catalog.WordCount.IsChecked = next.WordCount;
                _catalog.Watermark.IsChecked = next.Watermark;
            }
            if (recentChanged)
            {
                _catalog.Recent.Submenu!.Items.Clear();
                foreach (var item in MenuCatalog.RecentItems(NativeMenuSource.From(_vm, _openRecent)))
                {
                    _catalog.Recent.Submenu.Items.Add(item);
                }
            }
        }
        _applied = next;
        AppliedRefreshes++;
        _catalog.Menu.NotifyChanged();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => Signal();

    private void Signal()
    {
        if (_catalog is null || _pending) return;
        _pending = true;
        _post(RunPending);
    }

    private void RunPending()
    {
        _pending = false;
        try
        {
            RefreshNow();
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[NativeMenuRefresher] {error.Message}", error);
        }
    }

    private void DefaultPost(Action action)
    {
        lock (_gate)
        {
            if (_timer is not null)
            {
                _timer.Change(_debounce, Timeout.InfiniteTimeSpan);
                return;
            }
            _timer = new Timer(_ => Dispatch(action), null, _debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private void Dispatch(Action action)
    {
        try
        {
            var uiPost = Vex.VexApplication.UiPost;
            if (uiPost is null) action();
            else uiPost(action);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[NativeMenuRefresher] {error.Message}", error);
        }
    }
}
