using System.ComponentModel;
using Avalonia.Controls;
using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public partial class ShellWorkflowNotice : UserControl
{
    private ShellDocumentProtection? _protection;

    public ShellWorkflowNotice()
    {
        InitializeComponent();
        
        DataContextChanged += (_, _) =>
        {
            if (_protection is not null) _protection.PropertyChanged -= OnProtectionPropertyChanged;
            _protection = (DataContext as MainWindowViewModel)?.Protection;
            if (_protection is not null) _protection.PropertyChanged += OnProtectionPropertyChanged;
            ApplyErrorClass();
        };
    }

    private void OnProtectionPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        ApplyErrorClass();

    private void ApplyErrorClass()
    {
        if (Content is not Border border) return;
        if (_protection?.HasErrorNotice == true) border.Classes.Add("error");
        else border.Classes.Remove("error");
    }
}
