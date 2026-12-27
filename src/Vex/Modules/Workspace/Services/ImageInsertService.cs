using System;
using System.IO;
using System.Threading.Tasks;
using AwAUI.Platform;
using Vex.Modules.Workspace.ViewModels;

namespace Vex.Modules.Workspace.Services;

public static class ImageInsertService
{
    public static async Task<bool> InsertFromPickerAsync(WorkbenchViewModel vm, StorageProvider storage, string pickerTitle, string fileTypesLabel)
    {
        try
        {
            var file = await storage.OpenFileAsync(new FilePickerOptions
            {
                Title = pickerTitle,
                FileTypes = { new FilePickerFileType(fileTypesLabel)
                    { Patterns = { "*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp" } } }
            });
            if (file is null) return false;
            var reference = await vm.SaveImageReferenceAsync(file.Path);
            var label = Path.GetFileNameWithoutExtension(file.Path).Replace("[", string.Empty).Replace("]", string.Empty);
            vm.InsertAt(vm.EditorSelection().StartOffset, $"![{label}]({reference})");
            return true;
        }
        catch (Exception error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[InsertImage] {error}", error);
            vm.SetStatus(vm.T(Lang.WorkbenchView.ErrorMessageCannotOpenFile));
            return false;
        }
    }
}
