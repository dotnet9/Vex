using System;
using System.Collections.Generic;
using Vex.Services;
using Xunit;

namespace Vex.Tests.UiVerification;

[Collection("VexSequential")]
public sealed class UpdateWindowCopyTests
{
    private static readonly (string Culture, string Key, string Expected)[] Copy =
    [
        ("zh-CN", "Lang.UpdateWindowView.UpdateCheckingTitle", "正在检查更新…"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateCheckingTitle", "正在檢查更新…"),
        ("en-US", "Lang.UpdateWindowView.UpdateCheckingTitle", "Checking for updates…"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateCheckingTitle", "更新を確認中…"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateUpToDateTitle", "已是最新版本"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateUpToDateTitle", "已是最新版本"),
        ("en-US", "Lang.UpdateWindowView.UpdateUpToDateTitle", "You are up to date"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateUpToDateTitle", "最新です"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateDownloadingTitleFormat", "正在下载更新 {0}"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateDownloadingTitleFormat", "正在下載更新 {0}"),
        ("en-US", "Lang.UpdateWindowView.UpdateDownloadingTitleFormat", "Downloading update {0}"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateDownloadingTitleFormat", "更新 {0} をダウンロード中"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateReadyVerifiedFormat", "新版本 {0} 已通过校验，可以安装。"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateReadyVerifiedFormat", "新版本 {0} 已通過校驗，可以安裝。"),
        ("en-US", "Lang.UpdateWindowView.UpdateReadyVerifiedFormat", "Version {0} verified and ready to install."),
        ("ja-JP", "Lang.UpdateWindowView.UpdateReadyVerifiedFormat", "新バージョン {0} の検証が完了し、インストールできます。"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateUpgradeNow", "立即升级"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateUpgradeNow", "立即升級"),
        ("en-US", "Lang.UpdateWindowView.UpdateUpgradeNow", "Upgrade now"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateUpgradeNow", "今すぐ更新"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateInstall", "立即安装"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateInstall", "立即安裝"),
        ("en-US", "Lang.UpdateWindowView.UpdateInstall", "Install now"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateInstall", "今すぐインストール"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateCurrentVersionNote", "您目前使用版本为{0}版本，新版本更新日志如下："),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateCurrentVersionNote", "您目前使用版本為{0}版本，新版本更新日誌如下："),
        ("en-US", "Lang.UpdateWindowView.UpdateCurrentVersionNote", "You are on {0}. Release notes since then:"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateCurrentVersionNote", "現在のバージョンは {0}。最新の更新ログ："),
        ("zh-CN", "Lang.UpdateWindowView.UpdateConnecting", "正在连接服务器，请稍候…"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateConnecting", "正在連接伺服器，請稍候…"),
        ("en-US", "Lang.UpdateWindowView.UpdateConnecting", "Connecting to the update server…"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateConnecting", "サーバーに接続中です…"),
        ("zh-CN", "Lang.TitleBar.UpdateGroupRm", "删除"),
        ("zh-Hant", "Lang.TitleBar.UpdateGroupRm", "刪除"),
        ("en-US", "Lang.TitleBar.UpdateGroupRm", "Removed"),
        ("ja-JP", "Lang.TitleBar.UpdateGroupRm", "削除"),
        ("zh-CN", "Lang.ReleaseTags.UpdateTagNew", "新增"),
        ("zh-Hant", "Lang.ReleaseTags.UpdateTagNew", "新增"),
        ("en-US", "Lang.ReleaseTags.UpdateTagNew", "New"),
        ("ja-JP", "Lang.ReleaseTags.UpdateTagNew", "新機能"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateCheckFailedTitle", "检查失败，请重试。"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateCheckFailedTitle", "檢查失敗，請重試。"),
        ("en-US", "Lang.UpdateWindowView.UpdateCheckFailedTitle", "Check failed — please retry."),
        ("ja-JP", "Lang.UpdateWindowView.UpdateCheckFailedTitle", "確認に失敗しました。再試行してください。"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateRateLimitedSub", "更新源暂时限流，请稍后重试"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateRateLimitedSub", "更新源暫時限流，請稍後重試"),
        ("en-US", "Lang.UpdateWindowView.UpdateRateLimitedSub", "The update source is rate limited — please retry later"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateRateLimitedSub", "更新元がレート制限中です。しばらくしてから再試行してください"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateDownloadSubFormat", "已下载 {0} MB / {1} MB · 约 {2} 分钟"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateDownloadSubFormat", "已下載 {0} MB / {1} MB · 約 {2} 分鐘"),
        ("en-US", "Lang.UpdateWindowView.UpdateDownloadSubFormat", "Downloaded {0} / {1} MB · about {2} min"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateDownloadSubFormat", "ダウンロード済み {0} / {1} MB · 約 {2} 分"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateDownloadSubBytesFormat", "已下载 {0} MB / {1} MB"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateDownloadSubBytesFormat", "已下載 {0} MB / {1} MB"),
        ("en-US", "Lang.UpdateWindowView.UpdateDownloadSubBytesFormat", "Downloaded {0} / {1} MB"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateDownloadSubBytesFormat", "ダウンロード済み {0} / {1} MB"),
        ("zh-CN", "Lang.UpdateWindowView.UpdateLaunchingInstaller", "正在启动安装程序…"),
        ("zh-Hant", "Lang.UpdateWindowView.UpdateLaunchingInstaller", "正在啟動安裝程式…"),
        ("en-US", "Lang.UpdateWindowView.UpdateLaunchingInstaller", "Launching the installer…"),
        ("ja-JP", "Lang.UpdateWindowView.UpdateLaunchingInstaller", "インストーラーを起動中…"),
        ("zh-CN", "Lang.TitleBar.UpdatePillFoundTip", "发现新版本，点击查看更新日志"),
        ("zh-Hant", "Lang.TitleBar.UpdatePillFoundTip", "發現新版本，點擊查看更新日誌"),
        ("en-US", "Lang.TitleBar.UpdatePillFoundTip", "New version available. Click to view the release notes"),
        ("ja-JP", "Lang.TitleBar.UpdatePillFoundTip", "新バージョンを検出。クリックで更新履歴を表示"),
        ("zh-CN", "Lang.WorkbenchView.UpdateDownloadingExitHint", "更新正在下载，退出将取消下载。"),
        ("zh-Hant", "Lang.WorkbenchView.UpdateDownloadingExitHint", "更新正在下載，結束將取消下載。"),
        ("en-US", "Lang.WorkbenchView.UpdateDownloadingExitHint", "An update is downloading. Exiting now will cancel the download."),
        ("ja-JP", "Lang.WorkbenchView.UpdateDownloadingExitHint", "更新をダウンロード中です。終了するとダウンロードはキャンセルされます。"),
        ("zh-CN", "Lang.WorkbenchView.UpdateDownloadingExitConfirm", "退出并取消下载"),
        ("zh-Hant", "Lang.WorkbenchView.UpdateDownloadingExitConfirm", "結束並取消下載"),
        ("en-US", "Lang.WorkbenchView.UpdateDownloadingExitConfirm", "Exit and cancel download"),
        ("ja-JP", "Lang.WorkbenchView.UpdateDownloadingExitConfirm", "終了してダウンロードをキャンセル"),
    ];

    [Fact]
    public void UpdateWindowCopyMatchesPrototypeWording()
    {
        var service = new I18nService();
        var seen = new HashSet<string>();
        foreach (var (culture, key, expected) in Copy)
        {
            service.SetCulture(culture);
            Assert.True(seen.Add(key + "|" + culture), $"duplicate pin: {culture} {key}");
            Assert.Equal(expected, service.T(key));
        }
    }

    [Fact]
    public void RetiredUpdateDetailKeysAreRemoved()
    {
        var service = new I18nService();
        service.SetCulture(I18nService.DefaultCulture);
        Assert.Equal("Lang.UpdateWindowView.UpdateUpToDateDetail", service.T("Lang.UpdateWindowView.UpdateUpToDateDetail"));
        Assert.Equal("Lang.UpdateWindowView.UpdateAvailableDetail", service.T("Lang.UpdateWindowView.UpdateAvailableDetail"));
        Assert.Equal("Lang.UpdateWindowView.UpdateReadyDetail", service.T("Lang.UpdateWindowView.UpdateReadyDetail"));
        Assert.Equal("Lang.UpdateWindowView.UpdateMinimize", service.T("Lang.UpdateWindowView.UpdateMinimize"));
        Assert.Equal("Lang.UpdateWindowView.UpdateMinimizeTitle", service.T("Lang.UpdateWindowView.UpdateMinimizeTitle"));
        Assert.Equal("Lang.UpdateWindowView.UpdateMinimizedToast", service.T("Lang.UpdateWindowView.UpdateMinimizedToast"));
    }
}
