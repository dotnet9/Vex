                                                  
                                                        
                                   
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Step([string]$name, [scriptblock]$action) {
    Write-Host "==> $name" -ForegroundColor Cyan
    & $action
    if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne $null) { throw "步骤失败：$name (exit $LASTEXITCODE)" }
}

Step '构建解决方案' { dotnet build Vex.slnx -c Release -v q --nologo -m:1 }
Step 'xunit：Markdown' { dotnet test src/CodeWF.Avalonia.Markdown.Tests/CodeWF.Avalonia.Markdown.Tests.csproj --nologo }
Step 'xunit：Vex.Core' { dotnet test src/Vex.Core.Tests/Vex.Core.Tests.csproj --nologo }
Step 'xunit：MCP' { dotnet run --project tests/Vex.Mcp.Tests/Vex.Mcp.Tests.csproj -c Release }

Write-Host '分支推送门禁全部通过' -ForegroundColor Green
