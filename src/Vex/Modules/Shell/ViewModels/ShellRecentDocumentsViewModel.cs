using System.Collections.ObjectModel;
using ReactiveUI;
using Vex.Core.Models;
using Vex.Core.Services;
using Vex.Modules.Shell.Services;

namespace Vex.Modules.Shell.ViewModels;

public sealed class ShellRecentDocumentsViewModel : ReactiveObject
{
    private const int MaxRecentDocuments = 5;
    private const int MaxRecentFolders = 5;
    private static readonly string[] RecentDocumentPropertyNames =
    [
        nameof(HasRecentDocuments),
        nameof(HasRecentDocument1),
        nameof(HasRecentDocument2),
        nameof(HasRecentDocument3),
        nameof(HasRecentDocument4),
        nameof(HasRecentDocument5),
        nameof(RecentDocument1Text),
        nameof(RecentDocument2Text),
        nameof(RecentDocument3Text),
        nameof(RecentDocument4Text),
        nameof(RecentDocument5Text),
        nameof(RecentDocument1ToolTip),
        nameof(RecentDocument2ToolTip),
        nameof(RecentDocument3ToolTip),
        nameof(RecentDocument4ToolTip),
        nameof(RecentDocument5ToolTip)
    ];

    private static readonly string[] RecentFolderPropertyNames =
    [
        nameof(HasRecentFolders),
        nameof(HasRecentFolder1),
        nameof(HasRecentFolder2),
        nameof(HasRecentFolder3),
        nameof(HasRecentFolder4),
        nameof(HasRecentFolder5),
        nameof(RecentFolder1Text),
        nameof(RecentFolder2Text),
        nameof(RecentFolder3Text),
        nameof(RecentFolder4Text),
        nameof(RecentFolder5Text),
        nameof(RecentFolder1ToolTip),
        nameof(RecentFolder2ToolTip),
        nameof(RecentFolder3ToolTip),
        nameof(RecentFolder4ToolTip),
        nameof(RecentFolder5ToolTip)
    ];

    private readonly IAppLocalizer _localizer;
    private readonly IRecentDocumentStore _recentDocumentStore;
    private readonly IRecentFolderStore _recentFolderStore;
    private readonly IShellStatusPublisher _statusPublisher;

    public ShellRecentDocumentsViewModel(
        IAppLocalizer localizer,
        IRecentDocumentStore recentDocumentStore,
        IRecentFolderStore recentFolderStore,
        IShellStatusPublisher statusPublisher)
    {
        _localizer = localizer;
        _recentDocumentStore = recentDocumentStore;
        _recentFolderStore = recentFolderStore;
        _statusPublisher = statusPublisher;
        LoadRecentDocuments();
        LoadRecentFolders();
    }

    public ObservableCollection<RecentDocument> RecentDocuments { get; } = [];

    /// <summary>最近打开的工作区文件夹；条目复用 <see cref="RecentDocument"/>（展示形态同「文件名 - 父目录」）。</summary>
    public ObservableCollection<RecentDocument> RecentFolders { get; } = [];

    public bool HasRecentFolders => RecentFolders.Count > 0;

    public bool HasRecentFolder1 => RecentFolders.Count > 0;

    public bool HasRecentFolder2 => RecentFolders.Count > 1;

    public bool HasRecentFolder3 => RecentFolders.Count > 2;

    public bool HasRecentFolder4 => RecentFolders.Count > 3;

    public bool HasRecentFolder5 => RecentFolders.Count > 4;

    public bool HasRecentDocuments => RecentDocuments.Count > 0;

    public bool HasRecentDocument1 => RecentDocuments.Count > 0;

    public bool HasRecentDocument2 => RecentDocuments.Count > 1;

    public bool HasRecentDocument3 => RecentDocuments.Count > 2;

    public bool HasRecentDocument4 => RecentDocuments.Count > 3;

    public bool HasRecentDocument5 => RecentDocuments.Count > 4;

    public string RecentDocument1Text => GetRecentDocumentText(0);

    public string RecentDocument2Text => GetRecentDocumentText(1);

    public string RecentDocument3Text => GetRecentDocumentText(2);

    public string RecentDocument4Text => GetRecentDocumentText(3);

    public string RecentDocument5Text => GetRecentDocumentText(4);

    public string RecentDocument1ToolTip => GetRecentDocumentToolTip(0);

    public string RecentDocument2ToolTip => GetRecentDocumentToolTip(1);

    public string RecentDocument3ToolTip => GetRecentDocumentToolTip(2);

    public string RecentDocument4ToolTip => GetRecentDocumentToolTip(3);

    public string RecentDocument5ToolTip => GetRecentDocumentToolTip(4);

    public bool TryGetDocument(int index, out RecentDocument? document)
    {
        if (index < 0 || index >= RecentDocuments.Count)
        {
            document = null;
            return false;
        }

        document = RecentDocuments[index];
        return true;
    }

    public bool TryGetFolder(int index, out RecentDocument? folder)
    {
        if (index < 0 || index >= RecentFolders.Count)
        {
            folder = null;
            return false;
        }

        folder = RecentFolders[index];
        return true;
    }

    public void ClearRecentDocuments()
    {
        RecentDocuments.Clear();
        SaveRecentDocuments();
        RecentFolders.Clear();
        SaveRecentFolders();
        NotifyRecentDocumentsChanged();
        NotifyRecentFoldersChanged();
        _statusPublisher.PublishResource(VexL.StatusRecentFilesCleared);
    }

    public void AddRecentDocument(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var existing = RecentDocuments.FirstOrDefault(item => item.Path.Equals(fullPath,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        if (existing is not null)
        {
            RecentDocuments.Remove(existing);
        }

        RecentDocuments.Insert(0, new RecentDocument(fullPath));
        while (RecentDocuments.Count > MaxRecentDocuments)
        {
            RecentDocuments.RemoveAt(RecentDocuments.Count - 1);
        }

        SaveRecentDocuments();
        NotifyRecentDocumentsChanged();
    }

    public void RemoveRecentDocument(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var existing = RecentDocuments.FirstOrDefault(item => item.Path.Equals(fullPath,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        if (existing is null)
        {
            return;
        }

        RecentDocuments.Remove(existing);
        SaveRecentDocuments();
        NotifyRecentDocumentsChanged();
    }

    public void AddRecentFolder(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var existing = RecentFolders.FirstOrDefault(item => item.Path.Equals(fullPath,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        if (existing is not null)
        {
            RecentFolders.Remove(existing);
        }

        RecentFolders.Insert(0, new RecentDocument(fullPath));
        while (RecentFolders.Count > MaxRecentFolders)
        {
            RecentFolders.RemoveAt(RecentFolders.Count - 1);
        }

        SaveRecentFolders();
        NotifyRecentFoldersChanged();
    }

    public void RemoveRecentFolder(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var existing = RecentFolders.FirstOrDefault(item => item.Path.Equals(fullPath,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
        if (existing is null)
        {
            return;
        }

        RecentFolders.Remove(existing);
        SaveRecentFolders();
        NotifyRecentFoldersChanged();
    }

    private void LoadRecentDocuments()
    {
        foreach (var document in _recentDocumentStore.Load(MaxRecentDocuments))
        {
            RecentDocuments.Add(document);
        }

        NotifyRecentDocumentsChanged();
    }

    private void LoadRecentFolders()
    {
        foreach (var folder in _recentFolderStore.Load(MaxRecentFolders))
        {
            RecentFolders.Add(folder);
        }

        NotifyRecentFoldersChanged();
    }

    private void SaveRecentDocuments()
    {
        _recentDocumentStore.Save(RecentDocuments);
    }

    private void SaveRecentFolders()
    {
        _recentFolderStore.Save(RecentFolders);
    }

    private void NotifyRecentDocumentsChanged()
    {
        foreach (var propertyName in RecentDocumentPropertyNames)
        {
            OnPropertyChanged(propertyName);
        }
    }

    private void NotifyRecentFoldersChanged()
    {
        foreach (var propertyName in RecentFolderPropertyNames)
        {
            OnPropertyChanged(propertyName);
        }
    }

    private string GetRecentDocumentText(int index)
    {
        return index >= 0 && index < RecentDocuments.Count
            ? RecentDocuments[index].DisplayText
            : _localizer.Get(VexL.RecentNoFiles);
    }

    private string GetRecentDocumentToolTip(int index)
    {
        return index >= 0 && index < RecentDocuments.Count
            ? RecentDocuments[index].Path
            : string.Empty;
    }

    public string RecentFolder1Text => GetRecentFolderText(0);

    public string RecentFolder2Text => GetRecentFolderText(1);

    public string RecentFolder3Text => GetRecentFolderText(2);

    public string RecentFolder4Text => GetRecentFolderText(3);

    public string RecentFolder5Text => GetRecentFolderText(4);

    public string RecentFolder1ToolTip => GetRecentFolderToolTip(0);

    public string RecentFolder2ToolTip => GetRecentFolderToolTip(1);

    public string RecentFolder3ToolTip => GetRecentFolderToolTip(2);

    public string RecentFolder4ToolTip => GetRecentFolderToolTip(3);

    public string RecentFolder5ToolTip => GetRecentFolderToolTip(4);

    private string GetRecentFolderText(int index)
    {
        return index >= 0 && index < RecentFolders.Count
            ? RecentFolders[index].DisplayText
            : _localizer.Get(VexL.RecentNoFolders);
    }

    private string GetRecentFolderToolTip(int index)
    {
        return index >= 0 && index < RecentFolders.Count
            ? RecentFolders[index].Path
            : string.Empty;
    }

    private void OnPropertyChanged(string propertyName)
    {
        this.RaisePropertyChanged(propertyName);
    }
}
