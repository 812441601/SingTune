@echo off
setlocal
chcp 65001 >nul

set "SCRIPT=%~dp0Publish.ps1"
if not exist "%SCRIPT%" (
    echo Cannot find "%SCRIPT%".
    pause
    exit /b 1
)

where pwsh >nul 2>nul
if %errorlevel%==0 (
    pwsh -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" %*
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" %*
)
set "CODE=%errorlevel%"

echo.
if %CODE% neq 0 (
    echo Publish failed ^(exit code %CODE%^).
) else (
    echo Publish completed.
)

if not defined NO_PAUSE pause
exit /b %CODE%
