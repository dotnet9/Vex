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
    private readonly State<bool> _deleteArmed = new(false);
    private readonly State<string> _addCulture = new(string.Empty);
    private readonly State<string> _addName = new(string.Empty);
    private readonly State<LanguageRow[]> _rows = new(Array.Empty<LanguageRow>());
    private readonly Ref<Element> _dialog = new();
    private Func<object?, Node>? _rowTemplate;
    private readonly LanguageFileStore Store = new(I18nService.RootFolder);

    public sealed record LanguageRow(string Key, string[] Values);

    public List<string> CultureOptions { get; } = BuildCultureOptions();

    public static List<string> BuildCultureOptions()
    {
        try
        {
            return System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.AllCultures)
                .Where(c => !string.IsNullOrEmpty(c.Name))
                .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(c => c.NativeName, StringComparer.OrdinalIgnoreCase)
                .Select(c => $"{c.NativeName} ({c.Name})")
                .ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    public Func<string, System.Threading.CancellationToken, System.Threading.Tasks.Task<IEnumerable<object?>?>> CultureProvider { get; } =
        async (query, token) =>
        {
            await System.Threading.Tasks.Task.Delay(60, token);
            return BuildCultureOptions()
                .Where(option => option.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || option.EndsWith(query, StringComparison.OrdinalIgnoreCase))
                .Cast<object?>()
                .ToList();
        };

    public void OnAddCultureTextChanged(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var match = System.Text.RegularExpressions.Regex.Match(text, @"\(([A-Za-z]{2,8}(-[A-Za-z0-9]{2,8})?)\)$");
        if (match.Success)
        {
            _addCulture.Value = match.Groups[1].Value;
            _addName.Value = text[..match.Index].TrimEnd();
        }
    }

    protected override void OnMount()
    {
        _project.Value = Store.Projects.FirstOrDefault() ?? string.Empty;
        _rowTemplate = value => RenderRow((LanguageRow)value!);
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

    private bool HasCustomLanguage => Store.Cultures.Any(culture => !IsBuiltin(culture));

    public bool HasUnsavedChanges => Store.Projects.Any(project =>
        Store.Cultures.Any(culture => Store.IsDirty(project, culture)));

    public string MissingWatermark => Vm.T(Lang.LanguageManagerPane.ManagerMissing);

    private static string CultureChip(string culture) => culture switch
    {
        "zh-CN" => "中",
        "zh-Hant" => "繁",
        "en-US" => "EN",
        "ja-JP" => "日",
        _ => culture.Split('-')[0].ToUpperInvariant(),
    };

    private void DisarmDelete()
    {
        _deleteArmed.Value = false;
    }

    private string DeleteLabel => _selectedCulture.Value is { } culture
        ? (_deleteArmed.Value
            ? Vm.T(Lang.LanguageManagerPane.ManagerArmFormat, culture)
            : Vm.T(Lang.LanguageManagerPane.ManagerDelete) + " · " + culture)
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

    private string FullPath(string key) => key;

    private void SelectProject(string project)
    {
        _project.Value = project;
        DisarmDelete();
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
        _deleteArmed.Value = false;
    }

    public void OnCellChanged(string key, string culture, string value)
    {
        if (Store.SetValue(Project, culture, FullPath(key), value))
        {
            Vm.LanguageManagerUnsaved = true;
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerUnsaved) + " · " + key;
        }
    }

    private void OpenAdd()
    {
        _deleteArmed.Value = false;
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
        if (culture.Length == 0)
        {
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerPickColumnHint, culture);
            return;
        }
        try
        {
            System.Globalization.CultureInfo.GetCultureInfo(culture);
        }
        catch (System.Globalization.CultureNotFoundException)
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
        if (!_deleteArmed.Value)
        {
            _deleteArmed.Value = true;
            _status.Value = Vm.T(Lang.LanguageManagerPane.ManagerArmFormat, culture);
            return;
        }
        Store.DeleteLanguage(culture);
        _selectedCulture.Value = null;
        _deleteArmed.Value = false;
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
        Vm.LanguageManagerUnsaved = false;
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
