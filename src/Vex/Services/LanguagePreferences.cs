using Vex.Core.Services;
using Vex.Services;

namespace Vex.Services;

public static class LanguagePreferences
{
    public static void Apply(I18nService i18n, IAppSettingsStore settings)
    {
        i18n.SetCulture(I18nService.ResolvePreference(settings.Current.CultureName));
        i18n.LanguageChanged += () => settings.Update(s => s with { CultureName = i18n.Culture });
    }
}
