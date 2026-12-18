[CmdletBinding()]
param(
    [string] $Version = '',
    [string] $OutputDirectory = '',
    [string] $InnoSetupCompiler = ''
)

$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'win-x64 安装包必须在 Windows 上制作。' }
$repositoryRoot = Split-Path -Parent $PSScriptRoot
if (-not $Version) {
    [xml] $props = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Directory.Build.props') -Raw
    $Version = [string] $props.Project.PropertyGroup.Version
}
if ($Version -notmatch '^\d+\.\d+\.\d+(?:\.\d+)?$') { throw '安装包版本必须是三段或四段数字。' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $repositoryRoot 'artifacts\release' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)

if (-not $InnoSetupCompiler) {
    $command = Get-Command ISCC.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { $InnoSetupCompiler = $command.Source }
    else {
        $candidates = @(
            if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe' }
            if ($env:ProgramFiles) { Join-Path $env:ProgramFiles 'Inno Setup 6/ISCC.exe' }
        )
        $registryRoots = @(
            'HKLM:/SOFTWARE/Microsoft/Windows/CurrentVersion/Uninstall',
            'HKLM:/SOFTWARE/WOW6432Node/Microsoft/Windows/CurrentVersion/Uninstall',
            'HKCU:/SOFTWARE/Microsoft/Windows/CurrentVersion/Uninstall'
        )
        $installations = Get-ChildItem -LiteralPath $registryRoots -ErrorAction SilentlyContinue |
            Get-ItemProperty -ErrorAction SilentlyContinue | Where-Object DisplayName -Like 'Inno Setup*'
        foreach ($installation in $installations) {
            if ($installation.InstallLocation) { $candidates += Join-Path $installation.InstallLocation 'ISCC.exe' }
        }
        $InnoSetupCompiler = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
}
if (-not $InnoSetupCompiler -or -not (Test-Path -LiteralPath $InnoSetupCompiler -PathType Leaf)) {
    throw '需要 Inno Setup 6。请安装后重试，或传入 -InnoSetupCompiler <ISCC.exe 路径>。'
}
$InnoSetupCompiler = (Resolve-Path -LiteralPath $InnoSetupCompiler).Path
if (-not (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue)) { throw '需要 global.json 指定的 .NET SDK。' }

$projectPath = Join-Path $repositoryRoot 'src\Vex\Vex.csproj'
$publishRoot = Join-Path $repositoryRoot 'artifacts\publish\win-x64\Vex'
if (Test-Path -LiteralPath $publishRoot) {
    Remove-Item -LiteralPath $publishRoot -Recurse -Force
}

Write-Host "==> NativeAOT publish win-x64 -> $publishRoot"
dotnet publish $projectPath -c Release -r win-x64 -p:PublishAot=true -o $publishRoot
if ($LASTEXITCODE -ne 0) { throw 'publish 失败：win-x64' }

$mainBinary = Join-Path $publishRoot 'Vex.exe'
if (-not (Test-Path -LiteralPath $mainBinary -PathType Leaf)) { throw "发布产物缺失：$mainBinary" }

Write-Host '==> 编译 Inno Setup 安装包'
& $InnoSetupCompiler '/DAppVersion=' + $Version (Join-Path $PSScriptRoot 'installer\VexNext.Setup.iss') | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Inno Setup 编译失败：exit $LASTEXITCODE" }

$installerPath = Join-Path $OutputDirectory ("VexNext-v$Version-win-x64-setup.exe")
if (-not (Test-Path -LiteralPath $installerPath -PathType Leaf)) { throw "安装包未生成：$installerPath" }

Write-Host '==> 生成 SHA256'
$hash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$installerPath.sha256" -Value "$hash  $(Split-Path $installerPath -Leaf)" -Encoding ascii
Write-Host "SHA256: $hash"

Write-Host "==> 完成：$installerPath"
