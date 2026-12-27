$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fixtureRoot = Join-Path ([IO.Path]::GetTempPath()) ('Vex-harmony-test-' + [Guid]::NewGuid().ToString('N'))
$template = Join-Path $fixtureRoot 'templates/content/awaui-harmony-app/App/entry/src/main'
$stage = Join-Path $fixtureRoot 'stage'
$output = Join-Path $fixtureRoot 'output'
$publish = Join-Path $fixtureRoot 'publish'
$script = Join-Path $repositoryRoot 'scripts/publish-harmonyos.ps1'

function New-StubLibrary([int] $machine, [bool] $exported) {
    $library = New-Object byte[] 128
    $library[0] = 0x7F; $library[1] = 0x45; $library[2] = 0x4C; $library[3] = 0x46; $library[4] = 2
    $library[18] = [byte] ($machine -band 0xFF); $library[19] = [byte] (($machine -shr 8) -band 0xFF)
    if ($exported) {
        $export = [Text.Encoding]::ASCII.GetBytes('awaui_ohos_app_init')
        [Array]::Copy($export, 0, $library, 64, $export.Length)
    }
    return ,$library
}

$global:VexHarmonyFixture = @{
    Library = [byte[]] (New-StubLibrary 183 $true); PublishArgs = @(); HvigorArgs = ''; Fail = $false
    Abi = 'arm64-v8a'; Shims = $true; Machine = 183; Exported = $true; LibraryName = 'VexApp.so'
}
function global:dotnet {
    $context = $global:VexHarmonyFixture
    $context.PublishArgs += ($args -join ' ')
    if ($args[0] -eq 'publish') {
        $target = $args[[Array]::IndexOf($args, '-o') + 1]
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        $context.Library = [byte[]] (New-StubLibrary $context.Machine $context.Exported)
        [IO.File]::WriteAllBytes((Join-Path $target $context.LibraryName), $context.Library)
        if ($context.Shims) {
            foreach ($shim in 'libicuuc.so', 'libicui18n.so') { [IO.File]::WriteAllText((Join-Path $target $shim), 'icu shim stub') }
        }
        [IO.File]::WriteAllText((Join-Path $target 'icudt_stub.dat'), 'icu data stub')
        Write-Output 'stub publish'
        $global:LASTEXITCODE = 0
        return
    }
    if (($args -join ' ') -match 'nuget locals global-packages') { Write-Output 'global-packages: /nowhere/packages'; $global:LASTEXITCODE = 0; return }
    throw "意外的 dotnet 调用：$($args -join ' ')"
}
function global:hvigorw {
    $context = $global:VexHarmonyFixture
    $context.HvigorArgs = $args -join ' '
    $cwd = (Get-Location).Path
    $abi = $context.Abi
    foreach ($required in @(
        'build-profile.json5', 'hvigorfile.ts', 'AppScope/app.json5', 'AppScope/resources/base/media/app_icon.png',
        'entry/build-profile.json5', 'entry/oh-package.json5', 'entry/hvigorfile.ts',
        'entry/src/main/module.json5', 'entry/src/main/cpp/CMakeLists.txt', 'entry/src/main/cpp/awaui_ohos_napi.cpp',
        'entry/src/main/cpp/types/libawaui_ohos/index.d.ts', 'entry/src/main/ets/entryability/EntryAbility.ets',
        'entry/src/main/ets/pages/Index.ets', 'entry/src/main/resources/base/profile/main_pages.json',
        "entry/libs/$abi/libVexApp.so"
    )) {
        if (-not (Test-Path -LiteralPath (Join-Path $cwd $required) -PathType Leaf)) { throw "宿主壳缺少：$required" }
    }
    foreach ($other in @('arm64-v8a', 'x86_64') | Where-Object { $_ -ne $abi }) {
        if (Test-Path -LiteralPath (Join-Path $cwd "entry/libs/$other")) { throw "未构建的架构不应出现在宿主壳中：$other" }
    }
    $profile = Get-Content -LiteralPath (Join-Path $cwd 'entry/build-profile.json5') -Raw
    if ($profile -notmatch ('"abiFilters"\s*:\s*\[\s*"' + [Regex]::Escape($abi) + '"\s*\]')) { throw 'abiFilters 未按构建架构收敛。' }
    $appJson = Get-Content -LiteralPath (Join-Path $cwd 'AppScope/app.json5') -Raw
    if ($appJson -notmatch '"versionName"\s*:\s*"1\.2\.3"' -or $appJson -notmatch '"versionCode"\s*:\s*10203000') { throw '版本未注入宿主壳。' }
    if ($appJson -notmatch '"bundleName"\s*:\s*"com\.codewf\.vex"') { throw '包名被意外改写。' }
    $cmake = Get-Content -LiteralPath (Join-Path $cwd 'entry/src/main/cpp/CMakeLists.txt') -Raw
    if (-not $cmake.Contains('libVexApp.so')) { throw 'CMake 未链接 Vex 原生库。' }
    if ($context.Fail) { $global:LASTEXITCODE = 1; return }
    $outputs = Join-Path $cwd 'entry/build/default/outputs/default'
    New-Item -ItemType Directory -Force -Path $outputs | Out-Null
    [IO.File]::WriteAllText((Join-Path $outputs 'entry-default-unsigned.hap'), 'hap stub')
    $global:LASTEXITCODE = 0
}
function Invoke-Fixture([hashtable] $Case) {
    $parameters = @{
        OutputDirectory = $output; StageDirectory = $stage
        TemplatesPackageRoot = (Join-Path $fixtureRoot 'templates'); Force = $true
    }
    foreach ($key in $Case.Keys) { $parameters[$key] = $Case[$key] }
    & $script @parameters
}

try {
    foreach ($glue in 'cpp/awaui_ohos_napi.cpp', 'cpp/types/libawaui_ohos/index.d.ts', 'ets/entryability/EntryAbility.ets', 'ets/pages/Index.ets') {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent (Join-Path $template $glue)) | Out-Null
        [IO.File]::WriteAllText((Join-Path $template $glue), 'template glue stub')
    }

    Invoke-Fixture @{ Abi = 'arm64'; Icu = 'system'; Version = '1.2.3'; Hap = $true }
    $hap = Join-Path $output 'Vex-v1.2.3-ohos-arm64-unsigned.hap'
    if (-not (Test-Path -LiteralPath $hap)) { throw '未生成 HAP 产物。' }
    $expected = (Get-FileHash -LiteralPath $hap -Algorithm SHA256).Hash.ToLowerInvariant()
    if (-not ([IO.File]::ReadAllText("$hap.sha256")).StartsWith("$expected  ")) { throw 'HAP 校验和错误。' }
    $publishCall = @($global:VexHarmonyFixture.PublishArgs | Where-Object { $_ -like 'publish *' })[0]
    foreach ($needle in '-r linux-musl-arm64', '-p:AwAUIHarmonyOS=true', '-p:AwAUIHarmonyOSIcuMode=system', '-p:InvariantGlobalization=false') {
        if (-not $publishCall.Contains($needle)) { throw "publish 参数缺少：$needle" }
    }
    if ($publishCall.Contains('-p:PublishAot=true')) { throw 'PublishAot 不得作为全局属性传播到引用工程。' }
    if (-not $global:VexHarmonyFixture.HvigorArgs.Contains('assembleHap --mode module -p product=default -p buildMode=release --no-daemon')) {
        throw "hvigor 参数错误：$($global:VexHarmonyFixture.HvigorArgs)"
    }
    $stagedApp = Join-Path (Join-Path $stage 'arm64') 'App'
    foreach ($shim in 'libicuuc.so', 'libicui18n.so') {
        if (-not (Test-Path -LiteralPath (Join-Path $stagedApp "entry/libs/arm64-v8a/$shim") -PathType Leaf)) { throw "系统 ICU 垫片未随包分发：$shim" }
    }

    $global:VexHarmonyFixture.Abi = 'x86_64'
    $global:VexHarmonyFixture.Shims = $false
    $global:VexHarmonyFixture.Machine = 62
    Invoke-Fixture @{ Abi = 'x64'; Icu = 'trimmed'; Version = '1.2.3'; Hap = $true }
    if (-not (Test-Path -LiteralPath (Join-Path $output 'Vex-v1.2.3-ohos-x64-unsigned.hap'))) { throw '未生成模拟器架构的 HAP 产物。' }
    if (-not (Test-Path -LiteralPath (Join-Path (Join-Path (Join-Path $stage 'x64') 'App') 'entry/src/main/resources/rawfile/icudt_stub.dat'))) { throw '裁剪 ICU 数据未进入 rawfile。' }
    $publishCall = @($global:VexHarmonyFixture.PublishArgs | Where-Object { $_ -like '*linux-musl-x64*' })[-1]
    foreach ($needle in '-p:AwAUIHarmonyOSIcuMode=trimmed', '-p:InvariantGlobalization=false') {
        if (-not $publishCall.Contains($needle)) { throw "x64 publish 参数缺少：$needle" }
    }
    $global:VexHarmonyFixture.Abi = 'arm64-v8a'
    $global:VexHarmonyFixture.Shims = $true
    $global:VexHarmonyFixture.Machine = 183

    $global:VexHarmonyFixture.Fail = $true
    $failed = $false
    try { Invoke-Fixture @{ Abi = 'arm64'; Icu = 'system'; Version = '1.2.3'; Hap = $true } } catch { $failed = $true }
    if (-not $failed) { throw 'hvigorw 的失败未传递给发布任务。' }
    $global:VexHarmonyFixture.Fail = $false

    $global:VexHarmonyFixture.Machine = 62
    $failed = $false
    try { Invoke-Fixture @{ Abi = 'arm64'; Icu = 'system'; Version = '1.2.3' } } catch { $failed = $true }
    if (-not $failed) { throw 'x86_64 产物被当作 arm64-v8a 放行。' }
    $global:VexHarmonyFixture.Machine = 183
    $global:VexHarmonyFixture.Exported = $false
    $failed = $false
    try { Invoke-Fixture @{ Abi = 'arm64'; Icu = 'system'; Version = '1.2.3' } } catch { $failed = $true }
    if (-not $failed) { throw '未导出入口函数的产物被放行。' }
    $global:VexHarmonyFixture.Exported = $true

    $global:VexHarmonyFixture.LibraryName = 'libVexApp.so'
    Remove-Item -LiteralPath (Join-Path $stage 'arm64/publish') -Recurse -Force
    Invoke-Fixture @{ Abi = 'arm64'; Icu = 'system'; Version = '1.2.3' }
    $global:VexHarmonyFixture.LibraryName = 'VexApp.so'
    New-Item -ItemType Directory -Force -Path $publish | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $publish 'VexApp.so'), [byte[]] (New-StubLibrary 183 $true))
    foreach ($shim in 'libicuuc.so', 'libicui18n.so') { [IO.File]::WriteAllText((Join-Path $publish $shim), 'icu shim stub') }
    $publishCount = $global:VexHarmonyFixture.PublishArgs.Count
    Invoke-Fixture @{ Abi = 'arm64'; Icu = 'system'; Version = '1.2.3'; Hap = $true; PublishDirectory = $publish }
    if ($global:VexHarmonyFixture.PublishArgs.Count -ne $publishCount) { throw '指定预编译产物时不应再次调用 dotnet publish。' }
    if (-not (Test-Path -LiteralPath (Join-Path $output 'Vex-v1.2.3-ohos-arm64-unsigned.hap'))) { throw '预编译产物未打出 HAP。' }

    $global:LASTEXITCODE = 0
    Write-Host 'PASS：鸿蒙 NativeAOT 交叉编译参数、ELF 架构与入口导出门禁、模板宿主壳组装、ICU 垫片与数据、ABI 与版本注入、HAP 校验和与失败传播。'
} finally {
    Remove-Item Function:/dotnet, Function:/hvigorw
    Remove-Variable -Name VexHarmonyFixture -Scope Global
    $resolvedFixture = [IO.Path]::GetFullPath($fixtureRoot)
    $resolvedTemp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $resolvedFixture.StartsWith($resolvedTemp, [StringComparison]::OrdinalIgnoreCase)) { throw '拒绝清理临时目录之外的路径。' }
    if (Test-Path -LiteralPath $resolvedFixture) { Remove-Item -LiteralPath $resolvedFixture -Recurse -Force }
}
