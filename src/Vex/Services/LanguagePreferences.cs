using Vex.Services;

using Vex.Modules.Appearance.Services;

namespace Vex.Services;

public static class LanguagePreferences
{
    public static void Apply(I18nService i18n, AppSettingsService settings)
    {
        i18n.SetCulture(I18nService.ResolvePreference(settings.Load().Language));
        i18n.LanguageChanged += () => settings.Update(s => s.Language = i18n.Culture);
    }
}
