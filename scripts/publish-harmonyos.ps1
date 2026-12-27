param(
    [ValidateSet('arm64', 'x64')]
    [string]$Abi = 'arm64',

    [ValidateSet('system', 'trimmed', 'invariant')]
    [string]$Icu = 'system',

    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    [string]$Version = '',
    [string]$OutputDirectory = '',
    [string]$StageDirectory = '',
    [string]$PublishDirectory = '',
    [string]$TemplatesPackageRoot = '',

    [switch]$Hap,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectDirectory = Join-Path $repositoryRoot 'src/Vex.HarmonyOS'
if (-not $Version) {
    $Version = ([regex]::Match((Get-Content -LiteralPath (Join-Path $repositoryRoot 'Directory.Build.props') -Raw), '<Version>([^<]+)</Version>')).Groups[1].Value
}
if ($Version -notmatch '^\d+\.\d+\.\d+(?:\.\d+)?$') { throw '版本必须是三段或四段数字。' }
$parts = @($Version.Split('.') | ForEach-Object { [int] $_ })
while ($parts.Count -lt 4) { $parts += 0 }
$versionCode = $parts[0] * 10000000 + $parts[1] * 100000 + $parts[2] * 1000 + $parts[3]
if ($versionCode -gt 2147483647) { throw "版本号超出 versionCode 范围：$Version" }

$rid = if ($Abi -eq 'x64') { 'linux-musl-x64' } else { 'linux-musl-arm64' }
$ohosAbi = if ($Abi -eq 'x64') { 'x86_64' } else { 'arm64-v8a' }
$expectedMachine = if ($Abi -eq 'x64') { 62 } else { 183 }
$stage = if ($StageDirectory) { [IO.Path]::GetFullPath($StageDirectory) }
    else { Join-Path $repositoryRoot 'temp_files/harmony' }
$stage = Join-Path $stage $Abi
$publish = if ($PublishDirectory) { [IO.Path]::GetFullPath($PublishDirectory) }
    else { Join-Path $stage 'publish' }
$app = Join-Path $stage 'App'
$output = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) }
    else { Join-Path $repositoryRoot 'temp_files/packages' }

if (-not $PublishDirectory) {
    Write-Host "==> NativeAOT 交叉编译 $rid（ICU：$Icu）"
    $publishLog = Join-Path ([IO.Path]::GetTempPath()) ("vex-publish-" + $rid + ".log")
    $invariant = if ($Icu -eq 'invariant') { 'true' } else { 'false' }
    $publishArguments = @(
        'publish', (Join-Path $projectDirectory 'Vex.HarmonyOS.csproj'),
        '-c', $Configuration, '-r', $rid,
        '-p:AwAUIHarmonyOS=true', "-p:AwAUIHarmonyOSIcuMode=$Icu", "-p:InvariantGlobalization=$invariant",
        '-o', $publish
    )
    dotnet @publishArguments 2>&1 | Tee-Object -FilePath $publishLog
    if ($LASTEXITCODE -ne 0) { throw "publish 失败：$rid（详见 $publishLog）" }

    $trimWarnings = if (Test-Path -LiteralPath $publishLog) { @(Select-String -LiteralPath $publishLog -Pattern 'warning IL\d+' -AllMatches) } else { @() }
    $baselineFile = Join-Path $PSScriptRoot 'aot-trim-warning-baseline.txt'
    $baseline = $null
    if (Test-Path -LiteralPath $baselineFile) {
        foreach ($line in Get-Content -LiteralPath $baselineFile -Encoding utf8) {
            if ($line -match "^\s*$([Regex]::Escape($rid))\s*=\s*(\d+)\s*$") { $baseline = [int] $Matches[1] }
        }
    }
    if ($null -eq $baseline) {
        if ($trimWarnings.Count -gt 0) {
            Write-Host "AOT 门禁提示：$rid 有 $($trimWarnings.Count) 条 IL 裁剪警告，基线文件未收录该 RID，暂不拦截。"
        }
    } elseif ($trimWarnings.Count -gt $baseline) {
        $trimWarnings | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }
        throw "AOT 零回归门禁失败：$rid 出现 $($trimWarnings.Count) 条 IL 裁剪警告，超过基线 $baseline（详见 $publishLog）"
    }
}

$library = Join-Path $publish 'VexApp.so'
if (-not (Test-Path -LiteralPath $library -PathType Leaf)) { $library = Join-Path $publish 'libVexApp.so' }
if (-not (Test-Path -LiteralPath $library -PathType Leaf)) { throw "发布产物缺失：$publish 下未找到 VexApp.so 或 libVexApp.so" }
$bytes = [IO.File]::ReadAllBytes($library)
if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x7F -or $bytes[1] -ne 0x45 -or $bytes[2] -ne 0x4C -or $bytes[3] -ne 0x46) { throw "产物不是 ELF 文件：$library" }
if ($bytes[4] -ne 2) { throw "产物不是 64 位 ELF：$library" }
$machine = $bytes[18] -bor ($bytes[19] -shl 8)
if ($machine -ne $expectedMachine) { throw "产物架构不符：e_machine=$machine，期望 $expectedMachine（$ohosAbi）：$library" }
if (-not [Text.Encoding]::Latin1.GetString($bytes).Contains('awaui_ohos_app_init', [StringComparison]::Ordinal)) { throw "产物未导出 awaui_ohos_app_init：$library" }
Write-Host "NativeAOT HarmonyOS verification passed; abi=$ohosAbi, size=$($bytes.Length)"

Write-Host '==> 组装鸿蒙宿主壳'
if (-not $TemplatesPackageRoot) {
    $templatesVersion = ([regex]::Match((Get-Content -LiteralPath (Join-Path $repositoryRoot 'Directory.Packages.props') -Raw), '<PackageVersion Include="AwAUI\.Templates" Version="([^"]+)"')).Groups[1].Value
    if (-not $templatesVersion) { throw 'Directory.Packages.props 未锁定 AwAUI.Templates 版本。' }
    $locals = dotnet nuget locals global-packages --list
    if ($LASTEXITCODE -ne 0) { throw '无法定位 NuGet 全局包目录。' }
    $globalPackages = ([regex]::Match(($locals -join "`n"), 'global-packages:\s*(.+?)\s*$', 'Multiline')).Groups[1].Value
    if (-not $globalPackages) { throw '无法解析 NuGet 全局包目录。' }
    $TemplatesPackageRoot = Join-Path $globalPackages ('awaui.templates/' + $templatesVersion.ToLowerInvariant())
}
$template = Join-Path $TemplatesPackageRoot 'content/awaui-harmony-app'
if (-not (Test-Path -LiteralPath (Join-Path $template 'App'))) {
    $packageFile = Get-ChildItem -LiteralPath $TemplatesPackageRoot -Filter '*.nupkg' | Select-Object -First 1
    if (-not $packageFile) { throw "找不到 AwAUI.Templates 模板内容：$TemplatesPackageRoot" }
    $expanded = Join-Path $stage 'template-package'
    if (Test-Path -LiteralPath $expanded) { Remove-Item -LiteralPath $expanded -Recurse -Force }
    [IO.Compression.ZipFile]::ExtractToDirectory($packageFile.FullName, $expanded)
    $template = Join-Path $expanded 'content/awaui-harmony-app'
}

if (Test-Path -LiteralPath $app) {
    $stagedProfile = Join-Path $app 'build-profile.json5'
    if (-not (Test-Path -LiteralPath $stagedProfile) -or -not (Get-Content -LiteralPath $stagedProfile -Raw).Contains('"runtimeOS": "HarmonyOS"')) {
        throw "暂存目录不是鸿蒙宿主工程，拒绝清理：$app"
    }
    Remove-Item -LiteralPath $app -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $app | Out-Null
Copy-Item -Path (Join-Path $projectDirectory 'App/*') -Destination $app -Recurse -Force
foreach ($glue in 'entry/src/main/cpp/awaui_ohos_napi.cpp', 'entry/src/main/cpp/types', 'entry/src/main/ets') {
    $source = Join-Path (Join-Path $template 'App') $glue
    if (-not (Test-Path -LiteralPath $source)) { throw "模板包缺少宿主文件：$glue" }
    Copy-Item -LiteralPath $source -Destination (Join-Path $app $glue) -Recurse -Force
}

$libs = Join-Path $app "entry/libs/$ohosAbi"
New-Item -ItemType Directory -Force -Path $libs | Out-Null
Copy-Item -LiteralPath $library -Destination (Join-Path $libs 'libVexApp.so') -Force
if ($Icu -eq 'system') {
    foreach ($shim in 'libicuuc.so', 'libicui18n.so') {
        $source = Join-Path $publish $shim
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "系统 ICU 模式缺少垫片：$shim" }
        Copy-Item -LiteralPath $source -Destination (Join-Path $libs $shim) -Force
    }
}
if ($Icu -eq 'trimmed') {
    $rawfile = Join-Path $app 'entry/src/main/resources/rawfile'
    New-Item -ItemType Directory -Force -Path $rawfile | Out-Null
    Get-ChildItem -LiteralPath $publish -Filter 'icudt*.dat' | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $rawfile -Force }
}

$appJsonPath = Join-Path $app 'AppScope/app.json5'
$appJson = Get-Content -LiteralPath $appJsonPath -Raw
$appJson = [regex]::Replace($appJson, '("versionCode"\s*:\s*)\d+', ('${1}' + $versionCode), 1)
$appJson = [regex]::Replace($appJson, '("versionName"\s*:\s*)"[^"]*"', ('${1}"' + $Version + '"'), 1)
Set-Content -LiteralPath $appJsonPath -Value $appJson -Encoding utf8 -NoNewline
$entryProfilePath = Join-Path $app 'entry/build-profile.json5'
$entryProfile = Get-Content -LiteralPath $entryProfilePath -Raw
$entryProfile = [regex]::Replace($entryProfile, '("abiFilters"\s*:\s*)\[[^\]]*\]', ('${1}["' + $ohosAbi + '"]'), 1)
Set-Content -LiteralPath $entryProfilePath -Value $entryProfile -Encoding utf8 -NoNewline

if (-not $Hap) {
    Write-Host "==> 完成：原生库与宿主壳位于 $stage"
    return
}

Write-Host "==> hvigorw assembleHap（$($Configuration.ToLowerInvariant())，未签名）"
Push-Location $app
try {
    hvigorw assembleHap --mode module -p product=default "-p buildMode=$($Configuration.ToLowerInvariant())" --no-daemon
    if ($LASTEXITCODE -ne 0) { throw "HAP 打包失败：exit $LASTEXITCODE" }
} finally {
    Pop-Location
}
$outputs = Join-Path $app 'entry/build/default/outputs/default'
$hapPath = Join-Path $outputs 'entry-default-signed.hap'
$signed = Test-Path -LiteralPath $hapPath -PathType Leaf
if (-not $signed) { $hapPath = Join-Path $outputs 'entry-default-unsigned.hap' }
if (-not (Test-Path -LiteralPath $hapPath -PathType Leaf)) { throw "HAP 产物缺失：$outputs" }

New-Item -ItemType Directory -Force -Path $output | Out-Null
$suffix = if ($signed) { '' } else { '-unsigned' }
$target = Join-Path $output ("Vex-v{0}-ohos-{1}{2}.hap" -f $Version, $Abi, $suffix)
if ((Test-Path -LiteralPath $target) -and -not $Force) { throw "产物已存在：$target（-Force 覆盖）" }
Copy-Item -LiteralPath $hapPath -Destination $target -Force
$hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$target.sha256" -Value "$hash  $(Split-Path $target -Leaf)" -Encoding ascii
Write-Host "SHA256: $hash"
Write-Host "==> 完成：$target"
