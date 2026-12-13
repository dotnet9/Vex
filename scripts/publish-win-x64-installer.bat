@echo off
                                                                                            
                                                                                   
                                                        
                                                                                                                             
setlocal
set "SCRIPT_DIR=%~dp0"

echo [Vex] Building win-x64 AOT installer (AOT publish + Inno Setup + SHA-256) ...
where pwsh >nul 2>nul && (set "PS=pwsh") || (set "PS=powershell")
%PS% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%package_windows.ps1" %*
set "EXITCODE=%ERRORLEVEL%"

if not "%EXITCODE%"=="0" (
    echo.
    echo [FAILED] installer build exit code %EXITCODE%
) else (
    echo.
    echo [OK] installer and checksums: repo root\artifacts\release\
)
pause
exit /b %EXITCODE%
