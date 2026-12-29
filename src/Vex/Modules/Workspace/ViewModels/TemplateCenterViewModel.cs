using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.Views.Workbench;

namespace Vex.Modules.Workspace.ViewModels;

public sealed class TemplateCenterViewModel(WorkbenchViewModel workbench, DocumentTemplates catalog)
{
    public enum Mode { Browse, Save, Edit, Delete }
    public Mode Page { get; private set; }
    public DocumentTemplate? Selected { get; private set; }
    public bool Detailed { get; private set; }
    public IReadOnlyList<InstantBlock> OutlineBlocks { get; private set; } = Array.Empty<InstantBlock>();
    public DocumentTemplate? Preview => !Detailed && Selected?.Outline is { } outline ? Selected with { Body = outline } : Selected;

    public void ToggleDetails()
    {
        Detailed = !Detailed;
        Changed?.Invoke();
    }
    public DocumentTemplate[] Items { get; private set; } = [];
    public string[] Tags { get; private set; } = [];
    public string Query { get; private set; } = "";
    public int Group { get; private set; }
    public string ActiveTag { get; private set; } = "";
    public string Message { get; private set; } = "";
    public string Name { get; set => field = Update(field, value); } = "";
    public string Folder { get; set => field = Update(field, value); } = "";
    public string Keywords { get; set => field = Update(field, value); } = "";
    public string Body { get; set => field = Update(field, value); } = "";
    public bool CanApply => Selected is not null && workbench.Layout is not ("read" or "map");
    public event Action? Changed;

    private DocumentTemplate[] _all = [];
    private string[] _dataGroups = [];
    private DocumentTemplate? _confirmed;
    public string T(string key) => workbench.T(key);

    private string Update(string old, string next)
    {
        if (old != next && _confirmed is not null)
        {
            _confirmed = null;
            Message = "";
            Changed?.Invoke();
        }
        return next;
    }

    public void Open(bool save = false)
    {
        _all = [];
        Selected = null;
        Query = "";
        Detailed = false;
        SelectGroup(0);
        Try(() =>
        {
            _all = catalog.Load();
            _dataGroups = _all.Select(item => item.Group).Where(name => name.Length > 0).Distinct()
                .OrderBy(name => name, StringComparer.Ordinal).ToArray();
            SelectGroup(0);
            if (save) Begin(Mode.Save);
        });
    }

    private string? _pendingBody;
    private string? _pendingName;

    public void OpenSaveForFile(string path)
    {
        _pendingBody = null;
        _pendingName = null;
        try
        {
            _pendingBody = File.ReadAllText(path);
            _pendingName = Path.GetFileNameWithoutExtension(path);
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[TemplateCenter] {error}", error);
        }
        Open(true);
    }

    public void SelectGroup(int group)
    {
        Group = group;
        ActiveTag = "";
        Refresh();
    }

    public string[] FolderOptions
    {
        get
        {
            var options = _all.Select(item => item.Group).Where(name => name.Length > 0).Distinct()
                .OrderBy(name => name, StringComparer.Ordinal).ToList();
            if (Folder.Length > 0 && !options.Contains(Folder, StringComparer.Ordinal))
            {
                options.Insert(0, Folder);
            }
            return [.. options];
        }
    }

    public string FolderLabel(string name) => name switch
    {
        "develop" => T(Lang.TemplateCenter.TemplateGroupDev),
        "operations" => T(Lang.TemplateCenter.TemplateGroupOps),
        "my" => T(Lang.TemplateCenterViewModel.TemplateGroupMy),
        _ => name,
    };

    public void PickFolder(string name)
    {
        Folder = name;
    }

    public void Filter(string text)
    {
        Query = text;
        Refresh();
    }

    public void ToggleTag(string tag)
    {
        ActiveTag = ActiveTag == tag ? "" : tag;
        Refresh();
    }

    private void Refresh()
    {
        var query = Query.Trim();
        var filtered = _all.Where(item => Group switch
        {
            3 => !item.BuiltIn,
            >= 1 and <= 2 when Group <= _dataGroups.Length => item.Group == _dataGroups[Group - 1],
            _ => true
        }).Where(item => query.Length == 0 ||
            item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Group.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Summary.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Tags.Any(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
        Tags = filtered.SelectMany(item => item.Tags).GroupBy(tag => tag)
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.CurrentCulture)
            .Select(group => group.Key).ToArray();
        if (!Tags.Contains(ActiveTag)) ActiveTag = "";
        Items = ActiveTag.Length == 0 ? filtered : filtered.Where(item => item.Tags.Contains(ActiveTag)).ToArray();
        Select(Items.FirstOrDefault(item => item.Id == Selected?.Id) ?? Items.FirstOrDefault());
    }

    public void MoveSelection(int delta)
    {
        if (Items.Length == 0) return;
        var index = Selected is null ? 0 : Array.IndexOf(Items, Selected);
        index = Math.Clamp(index + delta, 0, Items.Length - 1);
        Select(Items[index]);
    }

    public void Select(DocumentTemplate? item)
    {
        Selected = item;
        OutlineBlocks = item?.Outline is { } text ? InstantEditing.Slice(text) : Array.Empty<InstantBlock>();
        Begin(Mode.Browse);
    }

    public void Begin(Mode mode)
    {
        if (mode is Mode.Edit or Mode.Delete && Selected is not { BuiltIn: false }) return;
        _confirmed = null;
        Message = "";
        Page = mode;
        if (mode is Mode.Edit or Mode.Save)
        {
            var entry = mode == Mode.Edit ? Selected : null;
            Name = entry?.Name ?? (mode == Mode.Save ? _pendingName : null) ?? Path.GetFileNameWithoutExtension(workbench.FileName) ?? "";
            Folder = entry?.Group ?? "my";
            Body = entry?.Body ?? (mode == Mode.Save ? _pendingBody : null) ?? workbench.Markdown;
            Keywords = entry is null ? "" : string.Join(", ", entry.Tags);
            if (mode == Mode.Save)
            {
                _pendingBody = null;
                _pendingName = null;
            }
        }
        if (mode == Mode.Delete) Message = workbench.T(Lang.TemplateCenterViewModel.TemplateConfirmDelete, Selected!.Name);
        Changed?.Invoke();
    }

    public void Confirm()
    {
        Try(() =>
        {
            if (Page == Mode.Delete && Selected is { BuiltIn: false } target)
            {
                catalog.Delete(target);
                workbench.SetStatus(workbench.T(Lang.TemplateCenterViewModel.TemplateDeletedToast, target.Name));
                _all = catalog.Load();
                Refresh();
                return;
            }
            if (Page is not (Mode.Save or Mode.Edit)) return;
            if (string.IsNullOrWhiteSpace(Body)) { Warn(Lang.TemplateCenterViewModel.TemplateEmptyBodyToast); return; }
            if (!DocumentTemplates.Valid(Name) || (Folder.Length != 0 && !DocumentTemplates.Valid(Folder)))
            {
                Warn(Lang.TemplateCenterViewModel.TemplateSaveInvalidName);
                return;
            }
            var tags = Keywords.Split([',', '，'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var metadata = Page == Mode.Edit ? Selected!.Metadata : new TemplateMetadata();
            var item = new DocumentTemplate(Folder, Name, Body, metadata with { Tags = tags }, false);
            var existing = _all.FirstOrDefault(t => string.Equals(t.Id, item.Id, StringComparison.OrdinalIgnoreCase));
            if (existing?.BuiltIn == true) { Warn(Lang.TemplateCenterViewModel.TemplateSaveHintBuiltin); return; }
            if (Page == Mode.Edit && existing is not null && existing != Selected) { Warn(Lang.TemplateCenterViewModel.TemplateEditClashHint); return; }
            if (Page == Mode.Save && existing is not null && existing != _confirmed)
            {
                _confirmed = existing;
                Warn(Lang.TemplateCenterViewModel.TemplateSaveHintOverwrite);
                return;
            }
            catalog.Save(item, Page == Mode.Edit ? Selected : existing);
            var key = Page == Mode.Edit ? Lang.TemplateCenterViewModel.TemplateEditSavedToast :
                existing is null ? Lang.TemplateCenterViewModel.TemplateSavedToast : Lang.TemplateCenterViewModel.TemplateOverwrittenToast;
            workbench.SetStatus(workbench.T(key, Name));
            _all = catalog.Load();
            Selected = item;
            Query = "";
            var folderIndex = Array.IndexOf(_dataGroups, Folder);
            SelectGroup(folderIndex >= 0 ? folderIndex + 1 : 3);
        });
    }

    public bool Apply()
    {
        if (!CanApply || Preview is not { } preview || Selected is not { } selected) return false;
        workbench.SetMarkdown(preview.Body);
        workbench.SetStatus(Gesture(workbench.T(Lang.TemplateCenterViewModel.TemplateAppliedToast, selected.Name)));
        return true;
    }

    internal static string Gesture(string text)
    {
        var mac = TitleBar.MacOSPlatform ?? OperatingSystem.IsMacOS();
        var formatted = TitleBar.FormatGesture(text, mac);
        return mac ? formatted.Replace("Ctrl", "⌘") : formatted;
    }

    public void Create(DocumentTemplate item)
    {
        workbench.NewDocument();
        workbench.SetMarkdown(item.Body);
        workbench.SetLayout("instant");
    }

    private void Warn(string key)
    {
        Message = T(key);
        Changed?.Invoke();
    }

    private void Try(Action operation)
    {
        try
        {
            operation();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException or System.Text.Json.JsonException)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[TemplateCenter] {error}", error);
            Warn(Lang.TemplateCenterViewModel.TemplateStorageError);
        }
    }
}
