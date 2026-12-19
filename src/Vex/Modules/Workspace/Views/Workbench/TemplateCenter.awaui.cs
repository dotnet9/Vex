using System;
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
    private static readonly string[] Groups = [VexL.TemplateGroupAll, VexL.TemplateGroupDev, VexL.TemplateGroupOps, VexL.TemplateGroupMy];
    private static readonly Func<object?, object> RowKey = value => ((DocumentTemplate)value!).Id;
    private Func<object?, Node>? _row;
    private readonly Ref<Element> _dialog = new();

    protected override void OnMount()
    {
        _row = Row;
        Center.Changed += Invalidate;
        Root?.RequestAfterLayout(() => _dialog.Current?.Focus());
        Invalidate();
    }

    protected override void OnUnmount() => Center.Changed -= Invalidate;

    private Node Row(object? item) => new TemplateRow
    {
        Item = (DocumentTemplate)item!,
        Center = Center,
        EditRequested = () => Center.Begin(TemplateCenterViewModel.Mode.Edit),
        DeleteRequested = () => Center.Begin(TemplateCenterViewModel.Mode.Delete),
    };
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
        TemplateCenterViewModel.Mode.Save => VexL.TemplateSaveTitle,
        TemplateCenterViewModel.Mode.Edit => VexL.TemplateEditTitle,
        TemplateCenterViewModel.Mode.Delete => VexL.TemplateDeleteBtn,
        _ => VexL.TemplateCenterTitle,
    });

    private string ConfirmLabel() => T(Center.Page switch
    {
        TemplateCenterViewModel.Mode.Edit => VexL.TemplateEditSaveBtn,
        TemplateCenterViewModel.Mode.Delete => VexL.TemplateDeleteBtn,
        _ => VexL.TemplateSaveBtn,
    });
}
