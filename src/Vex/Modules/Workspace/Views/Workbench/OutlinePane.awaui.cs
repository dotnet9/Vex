using System;
using System.Collections.Generic;
using System.Linq;
using AwAUI.Mvvm;
using AwAUI.UI;
using Vex.Core.Outline;
using Vex.Modules.Appearance.Services;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class OutlinePane
{
    public WorkbenchViewModel Vm { get; set; } = null!;

    private ObservableStateAdapter<System.Collections.Generic.IReadOnlyList<OutlineItem>>? _itemsAdapter;
    private State<System.Collections.Generic.IReadOnlyList<OutlineItem>>? _items;
    private readonly State<HashSet<string>> _collapsed = new(new HashSet<string>());

    protected override void OnMount()
    {
        _itemsAdapter = ObservableStateAdapter.For(Vm, nameof(WorkbenchViewModel.OutlineItems), x => x.OutlineItems);
        _items = _itemsAdapter.State;
        _collapsed.Value = new HashSet<string>(AppSettingsService.CreateDefault().Load().CollapsedOutlineSections);
        Invalidate();
    }

    protected override void OnUnmount()
    {
        _itemsAdapter?.Dispose();
        _itemsAdapter = null;
        _items = null;
    }

    private string T(string key) => Vm.T(key);

    private System.Collections.Generic.IReadOnlyList<OutlineItem> VisibleItems()
    {
        var items = _items?.Value ?? [];
        var result = new List<OutlineItem>();
        var hidden = false;
        foreach (var item in items)
        {
            if (item.Level <= 1)
            {
                hidden = _collapsed.Value.Contains(item.Number);
                result.Add(item);
                continue;
            }
            if (!hidden)
            {
                result.Add(item);
            }
        }
        return result;
    }

    private bool HasChildren(OutlineItem item)
    {
        var items = _items?.Value;
        if (items is null)
        {
            return false;
        }
        for (var i = 0; i < items.Count; i++)
        {
            if (ReferenceEquals(items[i], item) || (items[i].Number == item.Number && items[i].Line == item.Line))
            {
                return i + 1 < items.Count && items[i + 1].Level > item.Level;
            }
        }
        return false;
    }

    private bool IsCollapsed(OutlineItem item) => _collapsed.Value.Contains(item.Number);

    private void ToggleSection(OutlineItem item)
    {
        if (_collapsed.Value.Contains(item.Number))
        {
            _collapsed.Value.Remove(item.Number);
        }
        else
        {
            _collapsed.Value.Add(item.Number);
        }
        _collapsed.Value = new HashSet<string>(_collapsed.Value);
        AppSettingsService.CreateDefault().Update(settings => settings.CollapsedOutlineSections = [.. _collapsed.Value]);
    }
}
