using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Vex.Core.Markup;

public sealed class ApplicationResourceExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Application.Current!.GetResourceObservable(key).ToBinding();
}
