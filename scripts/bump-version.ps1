[CmdletBinding()]
param(
                                           
    [switch] $DryRun,
                                                 
    [string] $FromTag,
    [string] $RepositoryRoot = ''
)
$ErrorActionPreference = 'Stop'
                                                             
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
if (-not $RepositoryRoot) {
    if (-not $PSScriptRoot) { throw '无法定位脚本目录，请用 -RepositoryRoot 指定仓库根。' }
    $RepositoryRoot = Split-Path -Parent $PSScriptRoot
}

                                      
                                  
$majorTitles = @('破坏', 'breaking')
$minorTitles = @('功能', '需求', 'feat')
$patchTitles = @('修复', '优化', 'fix')
                                                    

$propsPath = Join-Path $RepositoryRoot 'Directory.Build.props'
$props = Get-Content -LiteralPath $propsPath -Raw -Encoding utf8
if ($props -notmatch '<Version>(\d+(?:\.\d+){1,3})</Version>') {
    throw "Directory.Build.props 中未找到 <Version> 节点：$propsPath"
}
                                     
$currentText = $Matches[1]
                                            
                               
$baselineText = $props
try { $tagProps = git -C $RepositoryRoot show "${FromTag}:Directory.Build.props" 2>$null; if ($LASTEXITCODE -eq 0 -and $tagProps) { $baselineText = $tagProps -join "`n" } } catch { }
if ($baselineText -notmatch '<Version>(\d+(?:\.\d+){1,3})</Version>') {
    throw "无法从 $FromTag 读取基线版本。"
}
$current = [version]($Matches[1])
$segments = @($current.Major, $current.Minor, $current.Build, $current.Revision)
for ($i = 0; $i -lt 4; $i++) { if ($segments[$i] -lt 0) { $segments[$i] = 0 } }

if (-not $FromTag) {
    $FromTag = git -C $RepositoryRoot tag --sort=-v:refname | Select-Object -First 1
    if (-not $FromTag) { throw '仓库中没有任何 tag，请用 -FromTag 指定起点。' }
}
if ($FromTag -notmatch '^v') { $FromTag = "v$FromTag" }

$subjects = @(git -C $RepositoryRoot log --format=%s "$FromTag..HEAD")
if ($LASTEXITCODE -ne 0) { throw "读取 $FromTag..HEAD 提交失败。" }

$tierRank = @{ major = 3; minor = 2; patch = 1; revision = 0 }
$tierName = @{ major = '主版本(破坏)'; minor = '次版本(功能)'; patch = '修补(修复/优化)'; revision = '修订(杂项)' }
$highest = $null
$rows = foreach ($subject in $subjects) {
                                                         
    if ($subject -notmatch '^([A-Za-z\u4e00-\u9fff]+)') { $head = '' } else { $head = $Matches[1] }
    $tier = 'revision'
    if ($majorTitles -contains $head) { $tier = 'major' }
    elseif ($minorTitles -contains $head) { $tier = 'minor' }
    elseif ($patchTitles -contains $head) { $tier = 'patch' }
    if ($null -eq $highest -or $tierRank[$tier] -gt $tierRank[$highest]) { $highest = $tier }
    [pscustomobject]@{ Tier = $tier; Subject = $subject }
}

if (-not $subjects) {
    Write-Host "自 $FromTag 以来没有新提交，版本保持 $($current)。" -ForegroundColor Yellow
    return
}

for ($i = 0; $i -lt 4; $i++) { if ($null -eq $segments[$i]) { $segments[$i] = 0 } }
$index = @{ major = 0; minor = 1; patch = 2; revision = 3 }[$highest]
$segments[$index]++
                     
for ($i = $index + 1; $i -lt 4; $i++) { $segments[$i] = 0 }
$newVersion = ($segments -join '.')

$rows | Group-Object Tier | ForEach-Object { '{0}  ×{1}' -f $tierName[$_.Name], $_.Count } |
    ForEach-Object { Write-Host "  $_" }
Write-Host "范围: $FromTag..HEAD（$($subjects.Count) 个提交，取 $($tierName[$highest])）"
Write-Host "版本: $current -> $newVersion" -ForegroundColor Green
if ($DryRun) {
    Write-Host 'DryRun：未写回 Directory.Build.props。' -ForegroundColor Yellow
    return
}

 $updated = $props -replace "<Version>$([Regex]::Escape($currentText))</Version>", "<Version>$newVersion</Version>"
if ($updated -eq $props) { throw "版本替换未命中：<Version>$currentText</Version> 不在文件中？" }
Set-Content -LiteralPath $propsPath -Value $updated -Encoding utf8 -NoNewline
Write-Host "已写回 $propsPath" -ForegroundColor Green
