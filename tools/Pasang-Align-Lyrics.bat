@echo off
rem Memasang alat lirik per kata (sekali saja). Cukup klik dua kali file ini.
setlocal
chcp 65001 >nul
title Pasang alat lirik per kata
cd /d "%~dp0"

echo ============================================================
echo  Pasang alat lirik per kata - Spicy Lyrics for AIMP
echo  Sekali saja. Unduhan sekitar 3 GB, butuh 10-30 menit.
echo ============================================================
echo.

rem --- Cari Python 3.10 - 3.14 (lewat "py" launcher, lalu "python")
set "PY="
for %%V in (3.14 3.13 3.12 3.11 3.10) do (
    if not defined PY py -%%V -c "import sys" >nul 2>&1 && set "PY=py -%%V"
)
if not defined PY (
    python -c "import sys; sys.exit(0 if (3, 10) <= sys.version_info[:2] <= (3, 14) else 1)" >nul 2>&1 && set "PY=python"
)
if not defined PY (
    echo Python 3.10 - 3.14 belum terpasang.
    echo.
    echo Halaman unduhan Python akan dibuka. Pilih "Python 3.14" untuk Windows 64-bit.
    echo Saat memasang, centang "Add python.exe to PATH".
    echo Setelah selesai, klik dua kali file ini lagi.
    start "" "https://www.python.org/downloads/windows/"
    pause
    exit /b 1
)
echo Python: %PY%

rem --- Lingkungan Python khusus di folder .venv (tidak mengganggu Python lain)
if not exist ".venv\Scripts\python.exe" (
    echo Membuat lingkungan Python di folder .venv ...
    %PY% -m venv .venv || goto :fail
)
set "VPY=.venv\Scripts\python.exe"

rem --- PyTorch: versi CUDA kalau ada GPU NVIDIA, kalau tidak versi CPU
rem     (pip sengaja tidak di-upgrade: upgrade yang gagal di tengah jalan bisa merusak .venv)
where nvidia-smi >nul 2>&1
if errorlevel 1 (
    echo GPU NVIDIA tidak terdeteksi: memasang versi CPU. Prosesnya nanti lebih lambat.
    set "TORCH_INDEX=https://download.pytorch.org/whl/cpu"
) else (
    echo GPU NVIDIA terdeteksi: memasang versi CUDA.
    set "TORCH_INDEX=https://download.pytorch.org/whl/cu126"
)
echo.
"%VPY%" -m pip install --disable-pip-version-check torch --index-url %TORCH_INDEX% || goto :fail
"%VPY%" -m pip install --disable-pip-version-check stable-ts soundfile soxr mutagen || goto :fail

echo.
echo ============================================================
echo  Selesai. Sekarang klik dua kali "Buat-Lirik-Per-Kata.bat",
echo  atau seret folder musik ke file itu.
echo ============================================================
pause
exit /b 0

:fail
echo.
echo Pemasangan gagal. Lihat pesan di atas, lalu coba klik dua kali file ini lagi.
pause
exit /b 1
