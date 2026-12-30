param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('osx-x64', 'osx-arm64')]
    [string]$Rid,

    [string]$Version = '0.1.0'
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Join-Path $PSScriptRoot '..'
$publishDirectory = Join-Path $solutionRoot 'temp_files\publish'
$outputDirectory = Join-Path $solutionRoot 'temp_files\packages'
$bundleRoot = Join-Path $outputDirectory ("dmg-" + $Rid)
$appRoot = Join-Path $bundleRoot '维刻 Vex.app'
$contentsMacOS = Join-Path $appRoot 'Contents\MacOS'
$contentsResources = Join-Path $appRoot 'Contents\Resources'

if (Test-Path $bundleRoot) { Remove-Item $bundleRoot -Recurse -Force }
New-Item -ItemType Directory -Path $contentsMacOS, $contentsResources | Out-Null

Write-Host "==> 收集发布产物"
$source = Join-Path $publishDirectory $Rid
if (Test-Path $source) { Copy-Item "$source\*" $contentsMacOS -Recurse -Force }

Write-Host "==> 写 Info.plist"
$infoPlist = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<!DOCTYPE plist PUBLIC `"//Apple//DTD PLIST 1.0//EN`" `"http://www.apple.com/DTDs/PropertyList-1.0.dtd`">`n<plist version=`"1.0`">`n<dict>`n    <key>CFBundleName</key><string>Vex</string>`n    <key>CFBundleDisplayName</key><string>维刻 Vex</string>`n    <key>CFBundleIdentifier</key><string>com.dotnet9.vex</string>`n    <key>CFBundleVersion</key><string>$Version</string>`n    <key>CFBundleShortVersionString</key><string>$Version</string>`n    <key>CFBundleExecutable</key><string>Vex</string>`n    <key>CFBundlePackageType</key><string>APPL</string>`n    <key>LSMinimumSystemVersion</key><string>11.0</string>`n</dict>`n</plist>`n"
Set-Content -Path (Join-Path $appRoot 'Contents\Info.plist') -Value $infoPlist -Encoding utf8

Write-Host "==> 打包 dmg（需要 hdiutil，macOS 环境执行）"
$dmgOutput = Join-Path $outputDirectory ("Vex-$Version-$Rid.dmg")
$createOk = $false
for ($attempt = 1; $attempt -le 3; $attempt++) {
    hdiutil create -volname "维刻 Vex" -srcfolder $bundleRoot -ov -format UDZO $dmgOutput
    if ($LASTEXITCODE -eq 0) { $createOk = $true; break }
    Write-Host "hdiutil create attempt $attempt failed (Resource busy is a known runner flake), retrying in 5s"
    Start-Sleep -Seconds 5
}
if (-not $createOk) { throw 'hdiutil 失败，请在 macOS 中执行打包步骤' }
Write-Host "==> 生成 SHA256"
$hash = (Get-FileHash -LiteralPath $dmgOutput -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$dmgOutput.sha256" -Value "$hash  $(Split-Path $dmgOutput -Leaf)" -Encoding ascii
Write-Host "SHA256: $hash"


Write-Host '==> 打包绿色版压缩包'
$publishSource = Join-Path $publishDirectory $Rid
Get-ChildItem -Path $publishSource -Recurse -Include *.pdb, *.dbg, *.dSYM -File | Remove-Item -Force
$portableZip = Join-Path $outputDirectory ("Vex-$Version-$Rid.zip")
Compress-Archive -Path (Join-Path $publishSource "*") -DestinationPath $portableZip -Force
$zipHash = (Get-FileHash -LiteralPath $portableZip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$portableZip.sha256" -Value "$zipHash  $(Split-Path $portableZip -Leaf)" -Encoding ascii
Write-Host "SHA256: $zipHash"

Write-Host "==> 完成：$dmgOutput"
