@echo off
echo [VexNext] Building win-x64 AOT installer (AOT publish + Inno Setup + SHA-256) ...
where pwsh >nul 2>nul && (set "PS=pwsh") || (set "PS=powershell")
%PS% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0package_windows.ps1" %*
set "EXITCODE=%ERRORLEVEL%"

if not "%EXITCODE%"=="0" (
    echo.
    echo [FAILED] installer build exit code %EXITCODE%
) else (
    echo.
    echo [OK] installer and checksums: repo root\artifacts\release\
)
if "%~1"=="" pause
exit /b %EXITCODE%
