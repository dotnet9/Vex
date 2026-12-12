using Avalonia.Threading;
using System.Runtime.CompilerServices;

namespace Vex.Modules.Shell.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly object _fileCheckGate = new();
    private long _fileWatchEpoch;
    private long _fileEventRevision;
    private long _externalCandidateRevision;
    private long _activeFileReadEpoch = -1;
    private Task? _activeFileReadTask;
    private DateTime? _firstFileEventUtc;
    private bool _fileWatcherNeedsRestart;

    // 单文件外部变化轮询：AOT 下是唯一感知路径（FSW 事件监控禁用，见 StartCurrentFileWatcher）；
    // JIT 上兜 FSW 静默死亡的底——溢出后停止抛事件有官方确认案例（dotnet/runtime#81226）。
    // 只做戳比较，无变化零动作；间隔与工作区指纹轮询同频。
    private const int CurrentFilePollIntervalMs = 10_000;
    private Timer? _currentFilePollTimer;
    private (bool Exists, long Length, DateTimeOffset WriteTime) _lastPolledFileStamp;
    private string? _lastPolledImageStamp;

    private void StartCurrentFilePolling()
    {
        StopCurrentFilePolling();
        if (_watchedFilePath is not { } path) return;
        _lastPolledFileStamp = ReadFileStamp(path);
        _lastPolledImageStamp = ComputeDirectoryImageStamp(Path.GetDirectoryName(path));
        _currentFilePollTimer = new Timer(_ => Dispatcher.UIThread.Post(CurrentFilePollTick),
            null, CurrentFilePollIntervalMs, CurrentFilePollIntervalMs);
    }

    private void StopCurrentFilePolling()
    {
        _currentFilePollTimer?.Dispose();
        _currentFilePollTimer = null;
    }

    private void CurrentFilePollTick()
    {
        try
        {
            if (_watchedFilePath is not { } path) return;
            var stamp = ReadFileStamp(path);
            if (stamp != _lastPolledFileStamp)
            {
                _lastPolledFileStamp = stamp;
                ScheduleCurrentFileCheck();
            }

            // 同目录图片：单文件打开（无工作区根）时没有工作区事件流，同目录外部改图在这里感知。
            var imageStamp = ComputeDirectoryImageStamp(Path.GetDirectoryName(path));
            if (imageStamp != _lastPolledImageStamp)
            {
                _lastPolledImageStamp = imageStamp;
                var imagePaths = ListDirectoryImagePaths(Path.GetDirectoryName(path));
                if (imagePaths.Count > 0)
                {
                    CodeWF.Avalonia.Markdown.Controls.MarkdownImage.ReloadReferencing(imagePaths);
                }
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[MainWindowViewModel.FileMonitoring] {ex}", ex);
            // 轮询永不打断文档操作；下一轮再试。
        }
    }

    private static string? ComputeDirectoryImageStamp(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return null;
        try
        {
            var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var hash = new HashCode();
            var count = 0;
            foreach (var file in Directory.EnumerateFiles(directory)
                         .Where(IsReferencedImageFilePath)
                         .OrderBy(Path.GetFileName, comparer))
            {
                var info = new FileInfo(file);
                if (!info.Exists) continue;
                count++;
                // 不能只看文件数和目录最新时间：较旧时间戳图片被替换时，旧指纹会完全不变。
                hash.Add(Path.GetFileName(file), comparer);
                hash.Add(info.Length);
                hash.Add(info.LastWriteTimeUtc.Ticks);
            }

            return $"{count}:{hash.ToHashCode():X8}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> ListDirectoryImagePaths(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return [];
        try
        {
            return Directory.EnumerateFiles(directory)
                .Where(IsReferencedImageFilePath)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void StopCurrentFileWatcher()
    {
        StopCurrentFilePolling();
        lock (_fileCheckGate)
        {
            ++_fileWatchEpoch;
            ++_fileEventRevision;
            _firstFileEventUtc = null;
            _currentFileChangeTimer?.Dispose();
            _currentFileChangeTimer = null;
        }
        if (_currentFileWatcher is not null)
        {
            _currentFileWatcher.EnableRaisingEvents = false;
            _currentFileWatcher.Changed -= HandleWatchedFileChanged;
            _currentFileWatcher.Created -= HandleWatchedFileChanged;
            _currentFileWatcher.Deleted -= HandleWatchedFileChanged;
            _currentFileWatcher.Renamed -= HandleWatchedFileChanged;
            _currentFileWatcher.Error -= HandleCurrentFileWatcherError;
            _currentFileWatcher.Dispose();
            _currentFileWatcher = null;
        }
        _watchedFilePath = null;
        _watchedFileLastWriteTimeUtc = null;
        _fileWatcherNeedsRestart = false;
    }

    private void HandleWatchedFileChanged(object sender, FileSystemEventArgs args)
    {
        // FSW 回调跑在线程池上，处理器抛未捕获异常会终止整个进程（#41737 设计行为，JIT/AOT 同罪）：
        // 与工作区监视器的 GuardCrash 同一口径，处理器自身必须兜底。
        try
        {
            if (!ReferenceEquals(sender, _currentFileWatcher) || _watchedFilePath is not { } path) return;
            if (PathsEqual(path, args.FullPath) || args is RenamedEventArgs renamed && PathsEqual(path, renamed.OldFullPath))
            {
                ScheduleCurrentFileCheck();
            }
            else if (IsReferencedImageFilePath(args.FullPath))
            {
                // 监视器盯的是文档所在目录：被引用图片同目录改写时走到这里（单文件打开、无工作区根的场景，
                // 工作区事件流覆盖不到）。FSW 线程触发，派发 UI 线程做精确重载。
                Dispatcher.UIThread.Post(() =>
                    CodeWF.Avalonia.Markdown.Controls.MarkdownImage.ReloadReferencing([args.FullPath]));
            }
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"单文件监视事件处理异常（不中断监视）：{exception.Message}");
        }
    }

    private void HandleCurrentFileWatcherError(object sender, ErrorEventArgs args)
    {
        // 同 HandleWatchedFileChanged：线程池回调必须自兜底，且这里正是「长跑静默死亡」的
        // 唯一信号口（#81226/#137415）——标记重启后由下一次戳检查或戳轮询接管。
        try
        {
            if (!ReferenceEquals(sender, _currentFileWatcher)) return;
            _fileWatcherNeedsRestart = true;
            ScheduleCurrentFileCheck();
        }
        catch (Exception exception)
        {
            CodeWF.Toolkit.Logging.Logger.Debug($"单文件监视 Error 处理异常（不中断监视）：{exception.Message}");
        }
    }

    private void ScheduleCurrentFileCheck()
    {
        lock (_fileCheckGate)
        {
            if (_watchedFilePath is null) return;
            var epoch = _fileWatchEpoch;
            ++_fileEventRevision;
            _firstFileEventUtc ??= DateTime.UtcNow;
            var remaining = 2000 - (DateTime.UtcNow - _firstFileEventUtc.Value).TotalMilliseconds;
            _currentFileChangeTimer ??= new Timer(_ => Dispatcher.UIThread.Post(() =>
            {
                if (epoch != _fileWatchEpoch) return;
                lock (_fileCheckGate) _firstFileEventUtc = null;
                _ = ReloadWatchedFileAsync();
            }));
            _currentFileChangeTimer.Change(TimeSpan.FromMilliseconds(Math.Clamp(remaining, 1, 500)), Timeout.InfiniteTimeSpan);
        }
    }

    public async Task RetryCurrentFileAsync()
    {
        var restart = _fileWatcherNeedsRestart || _currentFileWatcher is null;
        if (restart) StartCurrentFileWatcher();
        ++_fileEventRevision;
        await ReloadWatchedFileAsync();
    }

    /// <summary>候选读取不修改共享正文；只提交同一文档、同一次读取的稳定结果。</summary>
    private Task ReloadWatchedFileAsync()
    {
        if (_activeFileReadEpoch == _fileWatchEpoch && _activeFileReadTask is { IsCompleted: false }) return _activeFileReadTask;
        return _activeFileReadTask = ReadCurrentFileCandidateAsync();
    }

    private async Task ReadCurrentFileCandidateAsync()
    {
        if (_watchedFilePath is not { } path || !IsCurrentDocumentPath(path)) return;
        if (_fileWatcherNeedsRestart)
        {
            try { StartCurrentFileWatcher(); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Protection.FileReadError = _localizer.Get(VexL.StatusCurrentFileUnavailable);
                return;
            }
        }
        var epoch = _fileWatchEpoch;
        if (_activeFileReadEpoch == epoch) return;
        _activeFileReadEpoch = epoch;
        var document = _document;
        var documentVersion = _documentOpenVersion;
        long revision = 0;
        try
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                revision = Interlocked.Read(ref _fileEventRevision);
                try
                {
                    var before = ReadFileStamp(path);
                    if (!before.Exists) throw new FileNotFoundException(null, path);
                    var incoming = await _documentService.ReloadAsync(document);
                    var after = ReadFileStamp(path);
                    if (epoch != _fileWatchEpoch || documentVersion != _documentOpenVersion || !IsCurrentDocumentPath(path)) return;
                    if (revision != Interlocked.Read(ref _fileEventRevision) || before != after)
                    {
                        if (attempt < 2) { await Task.Delay(100 * (attempt + 1)); continue; }
                        ScheduleCurrentFileCheck();
                        return;
                    }
                    Protection.FileReadError = null;
                    _watchedFileLastWriteTimeUtc = after.WriteTime;
                    if (Core.Services.MarkdownTextComparer.EqualsNormalizedLineEndings(_lastSavedMarkdown, incoming.Markdown))
                    {
                        if (Protection.External is not null) ++_externalCandidateRevision;
                        Protection.External = null;
                    }
                    else if (_settingsStore.Current.AutoSave == true)
                    {
                        // 自动保存开启时磁盘为唯一真值：外部修改静默自动载入（2026-10-27 拍板），
                        // 未落盘键入随载入丢弃，载入前内容经统一内容通道进撤销栈可找回。
                        if (Protection.External is not null) ++_externalCandidateRevision;
                        ApplyExternalVersionSilently(incoming);
                    }
                    else if (Protection.External is not { } previous
                             || !Core.Services.MarkdownTextComparer.EqualsNormalizedLineEndings(previous.Markdown, incoming.Markdown))
                    {
                        ++_externalCandidateRevision;
                        Protection.External = incoming;
                    }
                    return;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    if (epoch != _fileWatchEpoch || documentVersion != _documentOpenVersion) return;
                    if (attempt < 2) { await Task.Delay(100 * (attempt + 1)); continue; }
                    Protection.External = null;
                    Protection.FileReadError = _localizer.Get(VexL.StatusCurrentFileUnavailable);
                    _statusPublisher.PublishResource(VexL.StatusCurrentFileUnavailable);
                }
            }
        }
        finally
        {
            if (_activeFileReadEpoch == epoch) _activeFileReadEpoch = -1;
            if (epoch == _fileWatchEpoch && revision != Interlocked.Read(ref _fileEventRevision)) ScheduleCurrentFileCheck();
        }
    }

    private static (bool Exists, long Length, DateTimeOffset WriteTime) ReadFileStamp(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? (true, info.Length, new DateTimeOffset(info.LastWriteTimeUtc)) : (false, 0, default);
    }
}
