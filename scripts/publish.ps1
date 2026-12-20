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

Write-Host "==> NativeAOT publish $Rid -> $output"
dotnet publish $projectPath -c Release -r $Rid -p:PublishAot=true -o $output
if ($LASTEXITCODE -ne 0) { throw "publish 失败：$Rid" }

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
