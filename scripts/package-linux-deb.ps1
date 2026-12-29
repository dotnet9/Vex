param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('linux-x64', 'linux-arm64')]
    [string]$Rid,

    [string]$Version = '0.1.0',

    [string]$SourceDirectory = '',
    [string]$OutputDirectory = '',
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Join-Path $PSScriptRoot '..'
$publishDirectory = if ($SourceDirectory) { [IO.Path]::GetFullPath($SourceDirectory) }
    else { Join-Path $solutionRoot 'temp_files\publish' }
$outputDirectory = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) }
    else { Join-Path $solutionRoot 'temp_files\packages' }
$pkgRoot = Join-Path $outputDirectory ("deb-" + $Rid)
$packageRoot = Join-Path $pkgRoot 'package'
$debRoot = Join-Path $packageRoot 'DEBIAN'
$installRoot = Join-Path $packageRoot 'opt/vex'

Write-Host "==> 收集发布产物"
$source = if ($SourceDirectory) { $publishDirectory } else { Join-Path $publishDirectory $Rid }
if (-not (Test-Path $source)) { throw "发布产物缺失：$source（可传 -SourceDirectory 注入）" }
$debOutput = Join-Path $outputDirectory ("Vex-v$Version-$Rid.deb")
if ((Test-Path $debOutput) -and -not $Force) { throw "产物已存在：$debOutput（-Force 覆盖）" }
if (Test-Path $pkgRoot) { Remove-Item $pkgRoot -Recurse -Force }
New-Item -ItemType Directory -Path $debRoot, $installRoot | Out-Null

if (Test-Path $source) { Copy-Item (Join-Path $source '*') $installRoot -Recurse -Force }
$shaFile = Join-Path $source 'Vex.sha256'
if (Test-Path $shaFile) { Copy-Item $shaFile (Join-Path $installRoot 'Vex.sha256') -Force }

Write-Host "==> 剔除调试符号"
$symbols = @(Get-ChildItem -LiteralPath $installRoot -Recurse -File | Where-Object {
    $_.Extension -in '.pdb', '.dbg' -or $_.FullName -match '\.dSYM'
})
foreach ($symbol in $symbols) { Remove-Item -LiteralPath $symbol.FullName -Force }
if ($symbols.Count -gt 0) { Write-Host ("    已剔除 {0} 个符号文件" -f $symbols.Count) }

Write-Host "==> 写 control"
$architecture = if ($Rid -eq 'linux-x64') { 'amd64' } else { 'arm64' }
$control = "Package: vex`nVersion: $Version`nSection: editors`nPriority: optional`nArchitecture: $architecture`nMaintainer: Dotnet9 <dotnet9@dotnet9.com>`nDescription: 维刻 Vex - 围绕本地 Markdown 的写作工作区（AwAUI 线）`nHomepage: https://github.com/dotnet9/Vex`n"
Set-Content -Path (Join-Path $debRoot 'control') -Value $control -Encoding utf8

Write-Host "==> 写 desktop 入口"
$appsRoot = Join-Path $packageRoot 'usr/share/applications'
New-Item -ItemType Directory -Path $appsRoot | Out-Null
$desktop = "[Desktop Entry]`nName=Vex`nExec=/opt/vex/Vex`nType=Application`nCategories=Office;TextEditor;`nIcon=vex`nMimeType=text/markdown;text/x-markdown;`n"
Set-Content -Path (Join-Path $appsRoot 'vex.desktop') -Value $desktop -Encoding utf8

Write-Host "==> 安装图标"
$iconRoot = Join-Path $packageRoot 'usr/share/icons/hicolor/256x256/apps'
New-Item -ItemType Directory -Path $iconRoot | Out-Null
Copy-Item (Join-Path $solutionRoot 'logo.png') (Join-Path $iconRoot 'vex.png') -Force

Write-Host "==> 写 MIME 注册"
$mimeRoot = Join-Path $packageRoot 'usr/share/mime/packages'
New-Item -ItemType Directory -Path $mimeRoot | Out-Null
$mimeXml = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<mime-info xmlns=`"http://www.freedesktop.org/standards/shared-mime-info`">`n  <mime-type type=`"text/markdown`">`n    <sub-class-of type=`"text/plain`"/>`n    <comment>Markdown document</comment>`n    <glob pattern=`"*.md`"/>`n    <glob pattern=`"*.markdown`"/>`n  </mime-type>`n  <mime-type type=`"text/x-markdown`">`n    <sub-class-of type=`"text/plain`"/>`n    <comment>Markdown document</comment>`n    <glob pattern=`"*.mdown`"/>`n  </mime-type>`n</mime-info>`n"
Set-Content -Path (Join-Path $mimeRoot 'vex.xml') -Value $mimeXml -Encoding utf8

Write-Host "==> 打包 deb（需要 dpkg-deb，WSL 或 Linux 环境）"
$debOutput = Join-Path $outputDirectory ("Vex-v$Version-$Rid.deb")
dpkg-deb --build $packageRoot $debOutput
if ($LASTEXITCODE -ne 0) { throw 'dpkg-deb 失败，请在 WSL/Linux 中执行打包步骤' }
Write-Host "==> 生成 SHA256"
$hash = (Get-FileHash -LiteralPath $debOutput -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$debOutput.sha256" -Value "$hash  $(Split-Path $debOutput -Leaf)" -Encoding ascii
Write-Host "SHA256: $hash"


Write-Host '==> 打包绿色版压缩包'
$publishSource = $source
$portableTar = Join-Path $outputDirectory ("Vex-v$Version-$Rid.tar.gz")
tar --force-local --exclude='*.pdb' --exclude='*.dbg' --exclude='*.dSYM' -czf $portableTar -C ($publishSource.Replace([char]92, '/')) .
if ($LASTEXITCODE -ne 0) { throw "tar 打包失败：$Rid" }
$tarHash = (Get-FileHash -LiteralPath $portableTar -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$portableTar.sha256" -Value "$tarHash  $(Split-Path $portableTar -Leaf)" -Encoding ascii
Write-Host "SHA256: $tarHash"

Write-Host "==> 完成：$debOutput"
