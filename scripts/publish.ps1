param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('win-x64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')]
    [string]$Rid,
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Join-Path $PSScriptRoot '..'
$projectPath = Join-Path $solutionRoot 'src\Vex\Vex.csproj'
$output = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) }
    else { Join-Path $solutionRoot "temp_files/publish/$Rid" }

Write-Host "==> 构建 Release 依赖（含语言源生成器）"
dotnet build $projectPath -c Release
if ($LASTEXITCODE -ne 0) { throw "build 失败：$Rid" }

Write-Host "==> NativeAOT publish $Rid -> $output"
$publishLog = Join-Path ([IO.Path]::GetTempPath()) ("vex-publish-" + $Rid + ".log")
dotnet publish $projectPath -c Release -r $Rid -p:PublishAot=true -p:BuildProjectReferences=false -o $output 2>&1 | Tee-Object -FilePath $publishLog
if ($LASTEXITCODE -ne 0) { throw "publish 失败：$Rid" }

$trimWarnings = @(Select-String -LiteralPath $publishLog -Pattern 'warning IL\d+' -AllMatches)
$baselineFile = Join-Path $PSScriptRoot 'aot-trim-warning-baseline.txt'
$baseline = $null
if (Test-Path -LiteralPath $baselineFile) {
    foreach ($line in Get-Content -LiteralPath $baselineFile -Encoding utf8) {
        if ($line -match "^\s*$([Regex]::Escape($Rid))\s*=\s*(\d+)\s*$") { $baseline = [int]$Matches[1] }
    }
}
if ($null -eq $baseline) {
    if ($trimWarnings.Count -gt 0) {
        Write-Host "AOT 门禁提示：$Rid 有 $($trimWarnings.Count) 条 IL 裁剪警告，基线文件未收录该 RID，暂不拦截。"
    }
} elseif ($trimWarnings.Count -gt $baseline) {
    $trimWarnings | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }
    throw "AOT 零回归门禁失败：$Rid 出现 $($trimWarnings.Count) 条 IL 裁剪警告，超过基线 $baseline（详见 $publishLog）"
} elseif ($trimWarnings.Count -lt $baseline) {
    Write-Host "AOT 门禁提示：$Rid 裁剪警告降至 $($trimWarnings.Count) 条（基线 $baseline），可下调 scripts/aot-trim-warning-baseline.txt 收紧门禁。"
}

$cliProject = Join-Path $solutionRoot 'src\Vex.Console\Vex.Console.csproj'
dotnet publish $cliProject -c Release -r $Rid -p:PublishAot=true -p:IlcSingleThreaded=true -o (Join-Path $output 'cli')
if ($LASTEXITCODE -ne 0) { throw "CLI publish 失败：$Rid" }
$cliName = if ($Rid.StartsWith('win')) { 'vex.exe' } else { 'vex' }
if (-not (Test-Path -LiteralPath (Join-Path $output "cli/$cliName") -PathType Leaf)) { throw "CLI 发布产物缺失：$Rid" }

Write-Host "==> 生成 SHA256"
$binary = Join-Path $output 'Vex'
if ($Rid.StartsWith('win')) { $binary += '.exe' }
if (Test-Path $binary) {
    $hash = (Get-FileHash $binary -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -Path "$binary.sha256" -Value "$hash  $(Split-Path $binary -Leaf)" -Encoding ascii
    Write-Host "SHA256: $hash"
} else {
    throw "发布产物缺失：$binary"
}

Write-Host "==> 完成 $Rid"
