using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using Vex.Modules.Workspace.ViewModels;
using Vex.Services;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class LanguageManagerPane
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public int LanguageVersion { get; set; }
    public Action? Closed { get; set; }

    private readonly State<string> _project = new(string.Empty);
    private readonly State<string?> _selectedCulture = new((string?)null);
    private readonly State<string> _status = new(string.Empty);
    private readonly State<bool> _addVisible = new(false);
    private readonly State<string> _addCulture = new(string.Empty);
    private readonly State<string> _addName = new(string.Empty);
    private readonly State<LanguageRow[]> _rows = new(Array.Empty<LanguageRow>());
    private readonly Ref<Element> _dialog = new();
    private Func<object?, Node>? _rowTemplate;
    private readonly LanguageFileStore Store = new(I18nService.RootFolder);

    public sealed record LanguageRow(string Key, string[] Values);

    protected override void OnMount()
    {
        _project.Value = Store.Projects.FirstOrDefault() ?? string.Empty;
        _rowTemplate = value => RenderRow((LanguageRow)value);
        Root?.RequestAfterLayout(FocusDialog);
        RefreshRows();
    }

    private void FocusDialog() => _dialog.Current?.Focus();

    private string Project => _project.Value;

    private IReadOnlyList<string> Cultures => Store.Cultures;

    private string CultureName(string culture)
    {
        var at = CultureIndex(culture);
        return at >= 0 ? Vm.I18n.LanguageNames[at] : ReadLanguageName(culture);
    }

    private string ReadLanguageName(string culture)
    {
        foreach (var project in Store.Projects)
        {
            var name = Store.GetValue(project, culture, "language");
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        return culture;
    }

    private bool IsBuiltin(string culture) => Store.IsBuiltin(culture);

    private string DeleteLabel => _selectedCulture.Value is { } culture
        ? Vm.T(Lang.LanguageManagerPane.ManagerDelete) + " · " + culture
        : Vm.T(Lang.LanguageManagerPane.ManagerDelete);

    private string HeadColumns() => GridColumns();

    private string RowColumns() => GridColumns();

    private string GridColumns()
    {
        var count = Math.Max(1, Cultures.Count);
        return "grid-template-columns:minmax(220px,260px) repeat(" + count + ",minmax(160px,1fr));";
    }

    private static string RowKey(object? value) => value is LanguageRow row ? row.Key : string.Empty;

    private Node RenderRow(object? value)
    {
        var row = (LanguageRow)value!;
        return new LanguageManagerRow
        {
            Row = row,
            Cultures = Cultures,
            Columns = RowColumns(),
            Pane = this,
        };
    }

    private void RefreshRuntime()
    {
        Vm.I18n.Reload();
        Vex.Core.Lang.Reload();
        Vex.Git.Lang.Reload();
    }

    private void RefreshRows()
    {
        var keys = Store.Keys(Project);
        var cultures = Cultures;
        _rows.Value = keys.Select(key => new LanguageRow(key,
            cultures.Select(culture => Store.GetValue(Project, culture, FullPath(key)) ?? string.Empty).ToArray())).ToArray();
    }

    private string FullPath(string key) => Project.Length == 0 ? key : Project + "." + key;

    private void SelectProject(string project)
    {
        _project.Value = project;
        _selectedCulture.Value = null;
        RefreshRows();
    }

    private void SelectColumn(string culture)
    {
        if (IsBuiltin(culture))
        {
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerBuiltinLocked);
            return;
        }
        _selectedCulture.Value = _selectedCulture.Value == culture ? null : culture;
    }

    public void OnCellChanged(string key, string culture, string value)
    {
        if (Store.SetValue(Project, culture, FullPath(key), value))
        {
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerUnsaved) + " · " + key;
        }
    }

    private void OpenAdd()
    {
        _addCulture.Value = string.Empty;
        _addName.Value = string.Empty;
        _addVisible.Value = true;
    }

    private void SetAddCulture(string value) => _addCulture.Value = value;

    private void SetAddName(string value) => _addName.Value = value;

    private void CancelAdd() => _addVisible.Value = false;

    private void ConfirmAdd()
    {
        var culture = _addCulture.Value.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(culture, @"^[a-z]{2,8}(-[A-Za-z0-9]{2,8})?$"))
        {
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerInvalidCulture, culture);
            return;
        }
        if (Cultures.Contains(culture))
        {
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerExists, culture);
            return;
        }
        Store.CreateLanguage(culture, _addName.Value.Trim());
        _addVisible.Value = false;
        RefreshRuntime();
        _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerAddedFormat, culture);
        RefreshRows();
    }

    private void ConfirmDelete()
    {
        if (_selectedCulture.Value is not { } culture)
        {
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerPickColumnHint);
            return;
        }
        Store.DeleteLanguage(culture);
        _selectedCulture.Value = null;
        RefreshRuntime();
        _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerDeletedFormat, culture);
        RefreshRows();
    }

    private void SaveAll()
    {
        var saved = 0;
        foreach (var project in Store.Projects)
        {
            foreach (var culture in Store.Cultures)
            {
                if (!Store.IsDirty(project, culture)) continue;
                Store.Save(project, culture);
                saved++;
            }
        }
        RefreshRuntime();
        _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerSavedFormat, saved);
    }

    private void Close() => Closed?.Invoke();

    private string T(string key) => Vm.T(key);

    private string T(string key, params object[] arguments) => Vm.T(key, arguments);

    private LanguageRow[] Rows => _rows.Value;

    private int CultureIndex(string culture)
    {
        for (var index = 0; index < Cultures.Count; index++)
        {
            if (Cultures[index] == culture) return index;
        }
        return -1;
    }
}
