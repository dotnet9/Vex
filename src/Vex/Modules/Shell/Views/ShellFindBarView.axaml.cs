using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

using Vex.Modules.Shell.ViewModels;

namespace Vex.Modules.Shell.Views;

public partial class ShellFindBarView : UserControl
{
    private ShellFindBarViewModel? _model;

    public ShellFindBarView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        DetachedFromVisualTree += (_, _) => Unwire();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        Unwire();
        if (DataContext is ShellFindBarViewModel model)
        {
            _model = model;
            model.PropertyChanged += OnModelPropertyChanged;
        }
    }

    private void Unwire()
    {
        if (_model is null) return;
        _model.PropertyChanged -= OnModelPropertyChanged;
        _model = null;
    }

    private void OnModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellFindBarViewModel.IsVisible) or nameof(ShellFindBarViewModel.IsReplaceVisible))
        {
            QueuePreferredFocus();
        }
    }

    private void QueuePreferredFocus()
    {
        if (_model is not { IsVisible: true }) return;
        var preferReplace = _model.IsReplaceVisible;
        Dispatcher.UIThread.Post(() =>
        {
            if (_model is not { IsVisible: true } || !IsEffectivelyVisible) return;
            var preferReplaceNow = _model.IsReplaceVisible;
            Control? target = preferReplace && preferReplaceNow ? ReplaceTextBox : FindTextBox;
            if (target is null) return;
            target.Focus();
            if (target is TextBox box) box.SelectAll();
        }, DispatcherPriority.Background);
    }

    private void OnFindTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not ShellFindBarViewModel model)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            model.FindPrev();
        }
        else
        {
            model.FindNext();
        }

        e.Handled = true;
    }

    private void OnReplaceTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not ShellFindBarViewModel model)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            model.ReplaceAll();
        }
        else
        {
            model.ReplaceNext();
        }

        e.Handled = true;
    }
}
