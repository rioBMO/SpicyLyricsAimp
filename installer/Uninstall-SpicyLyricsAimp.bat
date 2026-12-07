@echo off
rem Menghapus Spicy Lyrics for AIMP: mencari uninstaller (unins000.exe) yang dibuat installer
rem lewat registry, lalu menjalankannya. Sama dengan uninstall lewat Settings > Apps.
setlocal
set "KEY=HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{0E67DF11-C077-4102-939B-4AA46071F113}_is1"
set "UNINS="
for /f "tokens=2,*" %%A in ('reg query "%KEY%" /v UninstallString /reg:64 2^>nul ^| findstr UninstallString') do set "UNINS=%%B"

if not defined UNINS (
    echo Spicy Lyrics for AIMP was not found. The plugin is not installed or has already been removed.
    pause
    exit /b 1
)

echo Please close AIMP before continuing.
pause
start "" %UNINS%
