$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fixtureRoot = Join-Path ([IO.Path]::GetTempPath()) ('Vex-deb-test-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $fixtureRoot 'source with spaces'
$output = Join-Path $fixtureRoot 'output'
$nativeDpkg = Get-Command dpkg-deb -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
$global:VexDebFixture = @{
    AppDirectory = 'opt/vex'; Icon = 'usr/share/icons/hicolor/256x256/apps/vex.png'
    NativeDpkg = $nativeDpkg; Fail = $false; Inspections = 0
}
$global:VexDebCultures = 'zh-CN', 'zh-Hant', 'en-US', 'ja-JP'
$global:VexDebProjects = 'Vex', 'Vex.Core', 'Vex.Git'
function global:dpkg-deb {
    $context = $global:VexDebFixture
    if ($context.Fail) { $global:LASTEXITCODE = 31; return }
    if ($args.Count -ne 3 -or $args[0] -ne '--build') { throw "打包参数错误。$args" }
    $stage = $args[1]
    foreach ($entry in @(
        'DEBIAN/control', "$($context.AppDirectory)/Vex", $context.Icon,
        'usr/share/applications/vex.desktop', 'usr/share/mime/packages/vex.xml'
    )) {
        if (-not (Test-Path -LiteralPath (Join-Path $stage $entry) -PathType Leaf)) { throw "缺少安装入口或资源：$entry" }
    }
    foreach ($project in $global:VexDebProjects) {
        foreach ($culture in $global:VexDebCultures) {
            $name = '{0}_{1}.json' -f $project, $culture
            if (-not (Test-Path -LiteralPath (Join-Path $stage "$($context.AppDirectory)/i18n/$name") -PathType Leaf)) { throw "缺少语言资源：$name" }
        }
    }
    if (@(Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object {
        $_.Extension -in '.pdb', '.dbg' -or $_.FullName -match '\.dSYM[\\/]'
    }).Count) { throw '安装器包含调试符号。' }
    $desktop = [IO.File]::ReadAllText((Join-Path $stage 'usr/share/applications/vex.desktop'))
    if (-not $desktop.Contains('Icon=vex') -or -not $desktop.Contains('Exec=/opt/vex/Vex')) { throw '桌面菜单未绑定入口或图标。' }
    if (-not $desktop.Contains('MimeType=text/markdown')) { throw '桌面菜单未注册 Markdown 类型。' }
    $mime = [IO.File]::ReadAllText((Join-Path $stage 'usr/share/mime/packages/vex.xml'))
    if (-not $mime.Contains('text/markdown') -or -not $mime.Contains('*.md')) { throw 'MIME 注册不完整。' }
    $control = [IO.File]::ReadAllText((Join-Path $stage 'DEBIAN/control'))
    if (-not $control.Contains('Package: vex') -or $control -notmatch 'Architecture: (amd64|arm64)') { throw 'control 字段不完整。' }
    $context.Inspections++
    if ($context.NativeDpkg) { & $context.NativeDpkg.Source @args }
    else { [IO.File]::WriteAllText($args[2], '受控打包边界夹具，不是真实 DEB。'); $global:LASTEXITCODE = 0 }
}
try {
    New-Item -ItemType Directory -Path (Join-Path $source 'i18n'), (Join-Path $source 'fixture.dSYM/Contents') -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $source 'Vex.exe'), 'main binary stub')
    [IO.File]::WriteAllText((Join-Path $source 'vex'), 'cli stub')
    foreach ($project in $global:VexDebProjects) {
        foreach ($culture in $global:VexDebCultures) {
            [IO.File]::WriteAllText((Join-Path $source ("i18n/{0}_{1}.json" -f $project, $culture)), '{}')
        }
    }
    foreach ($symbol in 'fixture.pdb', 'fixture.dbg', 'fixture.dSYM/Contents/symbol') { [IO.File]::WriteAllText((Join-Path $source $symbol), 'symbols') }
    foreach ($pair in @(@('linux-x64', 'amd64'), @('linux-arm64', 'arm64'))) {
        $rid = $pair[0]
        & (Join-Path $repositoryRoot 'scripts/package-linux-deb.ps1') -Rid $rid -Version 1.2.3 -SourceDirectory $source -OutputDirectory $output -Force
        $package = Join-Path $output "Vex-v1.2.3-$rid.deb"
        $expected = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()
        if (-not ([IO.File]::ReadAllText("$package.sha256")).StartsWith("$expected  ")) { throw '安装包校验和错误。' }
        $controlText = [IO.File]::ReadAllText((Join-Path $output ("deb-" + $rid + '/package/DEBIAN/control')))
        if (-not $controlText.Contains("Architecture: $($pair[1])")) { throw "control 架构错误：$rid" }
    }
    $global:VexDebFixture.Fail = $true
    $failed = $false
    try { & (Join-Path $repositoryRoot 'scripts/package-linux-deb.ps1') -Rid linux-x64 -Version 1.2.3 -SourceDirectory $source -OutputDirectory $output -Force }
    catch { $failed = $true }
    if (-not $failed) { throw 'dpkg-deb 的失败未传递给发布任务。' }
    if ($global:VexDebFixture.Inspections -ne 2) { throw '两个 Linux 架构的安装结构均应验证。' }

    $global:LASTEXITCODE = 0
    Write-Host 'PASS：Linux 双架构安装入口、图标、MIME、十二个语言资源、符号剔除、架构字段、校验和与失败传播。'
} finally {
    Remove-Item Function:/dpkg-deb
    Remove-Variable -Name VexDebFixture -Scope Global
    Remove-Variable -Name VexDebCultures -Scope Global
    Remove-Variable -Name VexDebProjects -Scope Global
    $resolvedFixture = [IO.Path]::GetFullPath($fixtureRoot)
    $resolvedTemp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $resolvedFixture.StartsWith($resolvedTemp, [StringComparison]::OrdinalIgnoreCase)) { throw '拒绝清理临时目录之外的路径。' }
    if (Test-Path -LiteralPath $resolvedFixture) { Remove-Item -LiteralPath $resolvedFixture -Recurse -Force }
}
