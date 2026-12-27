using System;
using System.Linq;
using AwAUI.UI;
using Vex.Modules.Workspace.Services;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Views.Workbench;

public sealed partial class TemplateCenter
{
    public WorkbenchViewModel Vm { get; set; } = null!;
    public TemplateCenterViewModel Center { get; set; } = null!;
    public Action? Closed { get; set; }
    public Action<DocumentTemplate>? NewRequested { get; set; }
    private static readonly string[] Groups = [Lang.TemplateCenter.TemplateGroupAll, Lang.TemplateCenter.TemplateGroupDev, Lang.TemplateCenter.TemplateGroupOps, Lang.TemplateCenterViewModel.TemplateGroupMy];
    private readonly Ref<Element> _dialog = new();
    private readonly Ref<Element> _search = new();
    private readonly Ref<Element> _list = new();
    private TemplateCenterViewModel.Mode _page;
    private bool _folderPickerOpen;

    private void ToggleFolderPicker() => _folderPickerOpen = !_folderPickerOpen;

    private void PickFolder(string name)
    {
        _folderPickerOpen = false;
        Center.PickFolder(name);
    }

    private void ClearSearch() => Center.Filter("");

    private void BeginEdit() => Center.Begin(TemplateCenterViewModel.Mode.Edit);

    private void BeginDelete() => Center.Begin(TemplateCenterViewModel.Mode.Delete);

    protected override void OnMount()
    {
        _page = Center.Page;
        Center.Changed += OnCenterChanged;
        Root?.RequestAfterLayout(FocusInitial);
        Invalidate();
    }

    protected override void OnUnmount() => Center.Changed -= OnCenterChanged;

    private void FocusInitial()
    {
        if (Center.Page == TemplateCenterViewModel.Mode.Browse && _search.Current is { } search) search.Focus();
        else _dialog.Current?.Focus();
    }

    private void RevealSelected()
    {
        if (_list.Current is not { } list) return;
        var selected = list.ElementChildren.FirstOrDefault(item => item.Classes.Contains("selected"));
        if (selected is not null) _ = list.ScrollController?.ScrollIntoView(selected, ScrollAlignment.Nearest);
    }

    private void OnCenterChanged()
    {
        if (Center.Page != TemplateCenterViewModel.Mode.Save && Center.Page != TemplateCenterViewModel.Mode.Edit)
        {
            _folderPickerOpen = false;
        }
        var entered = Center.Page != _page;
        _page = Center.Page;
        Invalidate();
        Root?.RequestAfterLayout(entered ? FocusInitial : RevealSelected);
    }

    private string T(string key) => Vm.T(key);
    private void Close() => Closed?.Invoke();
    private void Cancel()
    {
        if (Center.Page == TemplateCenterViewModel.Mode.Browse) Close();
        else Center.Begin(TemplateCenterViewModel.Mode.Browse);
    }

    private void HandleKey(KeyEvent e)
    {
        if (e.Key == "Escape") Cancel();
        else if (e.Key == "Enter" && Center.Page == TemplateCenterViewModel.Mode.Browse) Apply();
        else return;
        e.PreventDefault();
        e.StopPropagation();
    }

    private void Apply()
    {
        if (Center.Apply()) Close();
    }

    private void Create()
    {
        if (Center.Preview is { } item) NewRequested?.Invoke(item);
    }

    private string Title() => T(Center.Page switch
    {
        TemplateCenterViewModel.Mode.Save => Lang.TemplateCenter.TemplateSaveTitle,
        TemplateCenterViewModel.Mode.Edit => Lang.TemplateCenter.TemplateEditTitle,
        TemplateCenterViewModel.Mode.Delete => Lang.TemplateCenter.TemplateDeleteBtn,
        _ => Lang.TemplateCenter.TemplateCenterTitle,
    });

    private string ConfirmLabel() => T(Center.Page switch
    {
        TemplateCenterViewModel.Mode.Edit => Lang.TemplateCenter.TemplateEditSaveBtn,
        TemplateCenterViewModel.Mode.Delete => Lang.TemplateCenter.TemplateDeleteBtn,
        _ => Lang.TemplateCenter.TemplateSaveBtn,
    });
}
