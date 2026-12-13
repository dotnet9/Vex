                            
                                                                                                            
                                       
[CmdletBinding()]
param(
    [string] $RuntimeIdentifier = "win-x64",
    [string] $Version = "",
    [string] $ArtifactsRoot = "",
    [string] $PublishRoot = "",
    [string] $RuntimeFrameworkVersion = "",
    [string] $NativeCompilerTargetsPath = "",
                                            
                                                                                                 
                                                         
    [string] $MetadataProfile = "complete"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..")).Path

if ([string]::IsNullOrWhiteSpace($Version)) {
    $props = Join-Path $repositoryRoot "Directory.Build.props"
    if (Test-Path -LiteralPath $props) {
        $match = Select-String -LiteralPath $props -Pattern '<Version>([^<]+)</Version>' |
            Select-Object -First 1
        if ($match) { $Version = $match.Matches[0].Groups[1].Value }
    }
}
Write-Host "发布 $RuntimeIdentifier (Version=$Version)"

[xml]$defaults = Get-Content -LiteralPath (Join-Path $repositoryRoot 'build/ProjectDefaults.props') -Raw
$tfm = if ($RuntimeIdentifier.StartsWith("win-", [StringComparison]::OrdinalIgnoreCase)) {
    [string]$defaults.Project.PropertyGroup.RepositoryWindowsTargetFramework
} else {
    [string]$defaults.Project.PropertyGroup.RepositoryTargetFramework
}
                                      
                                              
                                                                               
                                                                        
                                                                                   
if ($MetadataProfile -notin @("complete", "lean")) { throw "未知 MetadataProfile：$MetadataProfile（可选 complete/lean）" }
$ilcArgs = @(
    "-p:DebugSymbols=true", "-p:DebugType=portable",
    "-p:IlcSingleThreaded=true", "-p:IlcUseServerGc=false",
    "-p:IlcFoldIdenticalMethodBodies=true")
if ($MetadataProfile -eq "lean") {
                                                               
                                                               
                                        
    $ilcArgs += "-p:IlcGenerateCompleteTypeMetadata=false", "-p:IlcTrimMetadata=true", "-p:IlcOptimizationPreference=Speed"
} else {
    $ilcArgs += "-p:IlcGenerateCompleteTypeMetadata=true", "-p:IlcTrimMetadata=false", "-p:IlcOptimizationPreference=Size"
}
                                 
if ($RuntimeIdentifier.StartsWith("osx-", [StringComparison]::OrdinalIgnoreCase)) { $ilcArgs += "-p:StripSymbols=false" }
if ($ArtifactsRoot) { $ilcArgs += "-p:ArtifactsPath=$([IO.Path]::GetFullPath($ArtifactsRoot))" }
if ($PublishRoot) { $ilcArgs += "-p:PublishDir=$([IO.Path]::GetFullPath($PublishRoot))/" }
if ($RuntimeFrameworkVersion) { $ilcArgs += "-p:RuntimeFrameworkVersion=$RuntimeFrameworkVersion" }
if ($NativeCompilerTargetsPath) {
    $compilerTargets = (Resolve-Path -LiteralPath $NativeCompilerTargetsPath).Path
    $ilcArgs += "-p:ILCompilerTargetsPath=$compilerTargets"
}
                                    
$publishLog = Join-Path ([IO.Path]::GetTempPath()) ("vex-publish-" + $RuntimeIdentifier + ".log")
dotnet publish (Join-Path $repositoryRoot "src/Vex/Vex.csproj") -c Release -f $tfm -r $RuntimeIdentifier -m:1 @ilcArgs /p:PublishProfile=FolderProfile__$RuntimeIdentifier -p:Version=$Version 2>&1 | Tee-Object -FilePath $publishLog
if ($LASTEXITCODE -ne 0) { throw "publish failed for $RuntimeIdentifier" }

                                               
                                
                                                               
                                   
$trimWarnings = @(Select-String -LiteralPath $publishLog -Pattern 'warning IL\d+' -AllMatches)
$baselineFile = Join-Path $PSScriptRoot "aot-trim-warning-baseline.txt"
$baseline = $null
if (Test-Path -LiteralPath $baselineFile) {
    foreach ($line in Get-Content -LiteralPath $baselineFile -Encoding utf8) {
        if ($line -match "^\s*$([Regex]::Escape($RuntimeIdentifier))\s*=\s*(\d+)\s*$") { $baseline = [int]$Matches[1] }
    }
}
if ($null -eq $baseline) {
    if ($trimWarnings.Count -gt 0) {
        Write-Host "AOT 门禁提示：$RuntimeIdentifier 有 $($trimWarnings.Count) 条 IL 裁剪警告，基线文件未收录该 RID，暂不拦截。" -ForegroundColor Yellow
    }
} elseif ($trimWarnings.Count -gt $baseline) {
    $trimWarnings | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line -ForegroundColor Red }
    throw "AOT 零回归门禁失败：$RuntimeIdentifier 出现 $($trimWarnings.Count) 条 IL 裁剪警告，超过基线 $baseline（详见 $publishLog）"
} elseif ($trimWarnings.Count -lt $baseline) {
    Write-Host "AOT 门禁提示：$RuntimeIdentifier 裁剪警告降至 $($trimWarnings.Count) 条（基线 $baseline），可下调 scripts/aot-trim-warning-baseline.txt 收紧门禁。" -ForegroundColor Green
}
