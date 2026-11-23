@echo off
rem Membuat lirik per kata (.elrc) untuk lagu-lagu yang sudah punya lirik per baris (.lrc / tag).
rem Klik dua kali lalu pilih folder musik, atau seret folder / file lagu ke file ini.
setlocal
chcp 65001 >nul
title Buat lirik per kata
cd /d "%~dp0"
set "PYTHONIOENCODING=utf-8"

if not exist ".venv\Scripts\python.exe" (
    echo Alat belum dipasang. Klik dua kali "Pasang-Align-Lyrics.bat" dulu.
    pause
    exit /b 1
)

rem --- Folder / file yang diseret ke file ini
if not "%~1"=="" (
    ".venv\Scripts\python.exe" align_lyrics.py %*
    goto :done
)

rem --- Tanpa seret: pilih folder lewat dialog
set "TARGET="
for /f "usebackq delims=" %%F in (`powershell -NoProfile -STA -Command "[Console]::OutputEncoding = [Text.Encoding]::UTF8; Add-Type -AssemblyName System.Windows.Forms; $d = New-Object System.Windows.Forms.FolderBrowserDialog; $d.Description = 'Pilih folder musik (subfolder ikut diproses)'; $d.SelectedPath = [Environment]::GetFolderPath('MyMusic'); if ($d.ShowDialog() -eq 'OK') { $d.SelectedPath }"`) do set "TARGET=%%F"
if not defined TARGET (
    echo Tidak ada folder yang dipilih.
    pause
    exit /b 1
)
echo Memproses: %TARGET%
echo.
".venv\Scripts\python.exe" align_lyrics.py "%TARGET%"

:done
echo.
echo Selesai. Di AIMP, ganti lagu atau tekan F5 di jendela lirik untuk melihat hasilnya.
pause
