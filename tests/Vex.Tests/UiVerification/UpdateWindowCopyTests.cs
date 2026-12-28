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
    }
}
