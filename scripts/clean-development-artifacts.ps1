                      
  
                                                 
                                            
  
[CmdletBinding(SupportsShouldProcess)]
param([switch]$IncludePublishArtifacts)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$repositoryPrefix = $repositoryRoot.TrimEnd('\') + '\'
$targets = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)

                                 
$projects = & git -C $repositoryRoot ls-files -- '*.csproj'
if ($LASTEXITCODE -ne 0) { throw 'Could not enumerate tracked projects.' }
foreach ($project in $projects) {
    $projectDirectory = Split-Path -Parent (Join-Path $repositoryRoot $project)
    foreach ($output in @('bin', 'obj', 'TestResults')) {
        [void]$targets.Add([IO.Path]::GetFullPath((Join-Path $projectDirectory $output)))
    }
}
if ($IncludePublishArtifacts) {
    [void]$targets.Add([IO.Path]::GetFullPath((Join-Path $repositoryRoot 'artifacts')))
}

foreach ($path in $targets) {
    if (-not $path.StartsWith($repositoryPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Target is outside the repository: $path"
    }
    if (-not (Test-Path -LiteralPath $path)) { continue }
    $ancestor = Get-Item -LiteralPath $path -Force
    while ($ancestor.FullName -ne $repositoryRoot) {
        if ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing linked directory: $($ancestor.FullName)"
        }
        $ancestor = $ancestor.Parent
        if ($null -eq $ancestor) { throw "Could not verify target ancestry: $path" }
    }
    if ($PSCmdlet.ShouldProcess($path, 'Remove generated directory')) {
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}
