using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;
using Vex.Core.Models;
using Vex.Core.Services;

namespace Vex.Modules.Shell.Views;

public static class GitBadgeConverters
{
    public static readonly IValueConverter NotNone = new NotNoneConverter();
    public static readonly IValueConverter Geometry = new GeometryConverter();
    public static readonly IValueConverter Word = new WordConverter();
    public static readonly IMultiValueConverter Brush = new BrushConverter();

    private static IAppLocalizer? Localizer
    {
        get
        {
            try
            {
                return App.Services.GetService(typeof(IAppLocalizer)) as IAppLocalizer;
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[GitBadgeConverters] {ex}", ex);
                
                return null;
            }
        }
    }

    private static string? GeometryKey(WorkspaceGitStatus status, bool lead) => (status, lead) switch
    {
        
        (WorkspaceGitStatus.TrackedClean, _) => "WBGitLockIcon",
        (WorkspaceGitStatus.Modified or WorkspaceGitStatus.Renamed, true) => "WBGitCheckIcon",
        (WorkspaceGitStatus.New, true) => "WBGitPlusIcon",
        (WorkspaceGitStatus.Untracked, true) => null,
        (WorkspaceGitStatus.Deleted, _) => "WBGitRemovedIcon",
        (WorkspaceGitStatus.Conflicted, _) => "WBGitConflictedIcon",
        (WorkspaceGitStatus.New or WorkspaceGitStatus.Untracked, false) => "WBGitAddedIcon",
        (WorkspaceGitStatus.Modified, false) => "WBGitModifiedIcon",
        (WorkspaceGitStatus.Renamed, false) => "WBGitRenamedIcon",
        _ => null,
    };

    private static string? BrushKey(WorkspaceGitStatus status, bool lead) => (status, lead) switch
    {
        (WorkspaceGitStatus.TrackedClean, _) => "VexGitLockBrush",
        (WorkspaceGitStatus.Modified or WorkspaceGitStatus.Renamed, true) => "VexGitCheckBrush",
        (WorkspaceGitStatus.New, true) => "VexGitNewBrush",
        (WorkspaceGitStatus.Untracked, true) => null,
        (WorkspaceGitStatus.Deleted, _) => "VexGitDeletedBrush",
        (WorkspaceGitStatus.Conflicted, _) => "VexGitConflictedBrush",
        (WorkspaceGitStatus.New or WorkspaceGitStatus.Untracked, false) => "VexGitNewBrush",
        (WorkspaceGitStatus.Modified, false) => "VexGitModifiedBrush",
        (WorkspaceGitStatus.Renamed, false) => "VexGitRenamedBrush",
        _ => null,
    };

    private sealed class NotNoneConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not WorkspaceGitStatus status || status == WorkspaceGitStatus.None) return false;
            
            return !(status == WorkspaceGitStatus.Untracked && parameter as string == "lead");
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private sealed class GeometryConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not WorkspaceGitStatus status || status == WorkspaceGitStatus.None) return null;
            var lead = parameter as string == "lead";
            var key = GeometryKey(status, lead);
            if (key is null) return null;
            return Application.Current?.TryGetResource(key, ThemeVariant.Default, out var geometry) == true
                ? geometry
                : null;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private sealed class BrushConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Count < 1 || values[0] is not WorkspaceGitStatus status || status == WorkspaceGitStatus.None)
            {
                return null;
            }

            var lead = parameter as string == "lead";
            var theme = values.Count > 1 && values[1] is ThemeVariant variant ? variant : ThemeVariant.Default;
            var key = BrushKey(status, lead);
            if (key is null) return null;
            return Application.Current?.TryGetResource(key, theme, out var brush) == true ? brush : null;
        }
    }

    private sealed class WordConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not WorkspaceGitStatus status || status == WorkspaceGitStatus.None) return null;
            var key = status switch
            {
                WorkspaceGitStatus.TrackedClean => VexL.GitBadgeTrackedClean,
                WorkspaceGitStatus.New => VexL.GitBadgeNew,
                WorkspaceGitStatus.Untracked => VexL.GitBadgeUntracked,
                WorkspaceGitStatus.Modified => VexL.GitBadgeModified,
                WorkspaceGitStatus.Renamed => VexL.GitBadgeRenamed,
                WorkspaceGitStatus.Deleted => VexL.GitBadgeDeleted,
                WorkspaceGitStatus.Conflicted => VexL.GitBadgeConflicted,
                _ => null,
            };
            return key is null ? null : Localizer?.Get(key);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
