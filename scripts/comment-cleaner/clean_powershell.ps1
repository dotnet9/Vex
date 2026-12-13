param(
    [string]$Root = ".",
    [string]$ArtifactRoot = (Join-Path $env:TEMP "vex-comment-cleanup")
)

$rootPath = [System.IO.Path]::GetFullPath($Root)
$artifactPath = [System.IO.Path]::GetFullPath($ArtifactRoot)
$excluded = @(".git", "bin", "obj", "artifacts", "node_modules", ".vs", ".idea")
$preserved = @("SPDX-License-Identifier", "Copyright", "Licensed under", "All rights reserved", "SIG # Begin signature block", "SIG # End signature block")
$files = Get-ChildItem -LiteralPath $rootPath -Recurse -File | Where-Object {
    $_.Extension -in @(".ps1", ".psm1", ".psd1") -and
    -not (($_.FullName.Substring($rootPath.Length).TrimStart([System.IO.Path]::DirectorySeparatorChar) -split '[\\/]') |
        Where-Object { $excluded -contains $_.ToLowerInvariant() })
}
$changed = 0
$removed = 0
foreach ($file in $files) {
    $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
    $hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $source = [System.Text.Encoding]::UTF8.GetString($bytes, $(if ($hasBom) { 3 } else { 0 }), $bytes.Length - $(if ($hasBom) { 3 } else { 0 }))
    $tokens = $null
    $parseErrors = $null
    [System.Management.Automation.Language.Parser]::ParseInput($source, [ref]$tokens, [ref]$parseErrors) | Out-Null
    $comments = @($tokens | Where-Object {
        $_.Kind -eq [System.Management.Automation.Language.TokenKind]::Comment -and
        -not ($preserved | Where-Object { $_.Length -gt 0 -and $_.ToLowerInvariant() -in $_.ToString().ToLowerInvariant() })
    })
    $comments = @($tokens | Where-Object {
        if ($_.Kind -ne [System.Management.Automation.Language.TokenKind]::Comment) { return $false }
        $commentText = $_.Text
        foreach ($notice in $preserved) {
            if ($commentText.IndexOf($notice, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) { return $false }
        }
        return $true
    })
    if ($comments.Count -eq 0) { continue }
    $builder = [System.Text.StringBuilder]::new($source)
    foreach ($comment in ($comments | Sort-Object { $_.Extent.StartOffset } -Descending)) {
        $start = $comment.Extent.StartOffset
        $length = $comment.Extent.EndOffset - $start
        for ($index = $start; $index -lt $start + $length; $index++) {
            if ($source[$index] -notin @("`r", "`n")) { [void]$builder.Remove($index, 1); $index--; $length-- }
        }
    }
    $cleaned = $builder.ToString()
    if ($cleaned -ceq $source) { continue }
    [System.IO.File]::WriteAllText($file.FullName, $cleaned, [System.Text.UTF8Encoding]::new($hasBom))
    $relative = $file.FullName.Substring($rootPath.Length).TrimStart([System.IO.Path]::DirectorySeparatorChar)
    $destination = Join-Path $artifactPath $relative
    $directory = Split-Path -Parent $destination
    [System.IO.Directory]::CreateDirectory($directory) | Out-Null
    [System.IO.File]::Copy($file.FullName, $destination, $true)
    $changed++
    $removed += $comments.Count
}
Write-Host "PowerShell files changed: $changed; comment tokens removed: $removed."
Write-Host "Changed source artifact: $artifactPath"
