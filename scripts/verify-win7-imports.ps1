param(
    [Parameter(Mandatory = $true)][string]$Directory
)

$ErrorActionPreference = 'Stop'

$ApiSetPrefix = 'api-ms-'
$Win8PlusFunctions = @(
    'WaitOnAddress', 'WakeByAddressSingle', 'WakeByAddressAll',
    'GetSystemTimePreciseAsFileTime', 'SetThreadDescription', 'GetThreadDescription',
    'GetDpiForWindow', 'SetProcessDpiAwarenessContext', 'AdjustWindowRectExForDpi',
    'GetSystemMetricsForDpi', 'VirtualAlloc2', 'VirtualFree2',
    'GetProcessMitigationPolicy', 'SetProcessMitigationPolicy'
)

function Read-Imports([string]$path) {
    $bytes = [IO.File]::ReadAllBytes($path)
    $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ([BitConverter]::ToUInt16($bytes, $peOffset) -ne 0x4550) { throw "PE signature missing: $path" }
    $coff = $peOffset + 4
    $sectionCount = [BitConverter]::ToUInt16($bytes, $coff + 2)
    $optionalSize = [BitConverter]::ToUInt16($bytes, $coff + 16)
    $optional = $coff + 20
    $magic = [BitConverter]::ToUInt16($bytes, $optional)
    if ($magic -ne 0x20B) { throw "PE32+ expected: $path" }
    $importDir = $optional + 120
    $importRva = [BitConverter]::ToUInt32($bytes, $importDir)
    $sections = $optional + $optionalSize
    $map = @{}
    for ($i = 0; $i -lt $sectionCount; $i++) {
        $entry = $sections + $i * 40
        $virtualSize = [BitConverter]::ToUInt32($bytes, $entry + 8)
        $virtualAddress = [BitConverter]::ToUInt32($bytes, $entry + 12)
        $rawPointer = [BitConverter]::ToUInt32($bytes, $entry + 20)
        $map[$virtualAddress] = @($rawPointer, [Math]::Max($virtualSize, [BitConverter]::ToUInt32($bytes, $entry + 16)))
    }
    function RvaToOffset([uint32]$rva) {
        $picked = $null
        foreach ($start in $map.Keys) {
            $info = $map[$start]
            if ($rva -ge $start -and $rva -lt ($start + [uint32]$info[1])) {
                if ($null -eq $picked -or $start -gt $picked[0]) { $picked = @($start, $info[0]) }
            }
        }
        if ($null -eq $picked) { throw "RVA $rva outside sections" }
        return [int]($rva - [uint32]$picked[0] + [uint32]$picked[1])
    }
    function ReadCString([int]$offset) {
        $end = $offset
        while ($bytes[$end] -ne 0) { $end++ }
        return [Text.Encoding]::ASCII.GetString($bytes, $offset, $end - $offset)
    }
    $imports = @()
    if ($importRva -eq 0) { return $imports }
    $descriptor = RvaToOffset $importRva
    while ($true) {
        $originalThunkRva = [BitConverter]::ToUInt32($bytes, $descriptor)
        $nameRva = [BitConverter]::ToUInt32($bytes, $descriptor + 12)
        if ($originalThunkRva -eq 0 -and $nameRva -eq 0) { break }
        $dllName = ReadCString (RvaToOffset $nameRva)
        $thunk = RvaToOffset $originalThunkRva
        while ($true) {
            $value = [BitConverter]::ToUInt64($bytes, $thunk)
            if ($value -eq 0) { break }
            if (($value -band 0x8000000000000000) -eq 0) {
                $imports += [PSCustomObject]@{ Dll = $dllName; Function = ReadCString (RvaToOffset ([uint32]($value -band 0xFFFFFFFF)) + 2) }
            }
            else {
                $imports += [PSCustomObject]@{ Dll = $dllName; Function = '#' + ($value -band 0xFFFF) }
            }
            $thunk += 8
        }
        $descriptor += 20
    }
    return $imports
}

$targets = Get-ChildItem -Path $Directory -Recurse -Include *.exe, *.dll |
    Where-Object { $_.FullName -notmatch '\\runtimes\\' }
if (-not $targets) { throw "no PE images found under $Directory" }

$violations = @()
foreach ($file in $targets) {
    foreach ($import in (Read-Imports $file.FullName)) {
        $dll = $import.Dll.ToLowerInvariant()
        $function = $import.Function
        if ($dll.StartsWith($ApiSetPrefix)) {
            $violations += "$($file.Name): api-set import $dll"
        }
        if ($Win8PlusFunctions -contains $function) {
            $violations += "$($file.Name): Win8+ function $function ($dll)"
        }
    }
}

$total = ($targets | Measure-Object).Count
if ($violations) {
    Write-Host "::error::Win7 import gate failed ($($violations.Count) violations):"
    $violations | ForEach-Object { Write-Host "  $_" }
    exit 1
}
Write-Host "Win7 import gate passed: $total PE images, no api-set or Win8+ imports."
