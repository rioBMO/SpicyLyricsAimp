# Build rilis Spicy Lyrics for AIMP: plugin (x64) + installer .exe + ZIP alat lirik per kata.
#
# Pemakaian (dari folder proyek):
#   powershell -ExecutionPolicy Bypass -File build-installer.ps1
#
# Hasil ada di installer\Output\:
#   SpicyLyricsAimp-Setup-<versi>.exe        <- dibagikan ke pengguna
#   SpicyLyricsAimp-AlignTools-<versi>.zip   <- opsional, alat lirik per kata dari audio
#
# Versi diambil dari <Version> di SpicyLyricsAimp.csproj.

param(
    [string]$Dotnet = 'dotnet',   # path dotnet.exe kalau tidak ada di PATH
    [string]$Iscc = ''            # path ISCC.exe (Inno Setup); dicari otomatis kalau kosong
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

[xml]$proj = Get-Content (Join-Path $root 'SpicyLyricsAimp.csproj')
$version = @($proj.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
if (-not $version) { throw 'Tidak menemukan <Version> di SpicyLyricsAimp.csproj' }
Write-Host "== Versi $version" -ForegroundColor Cyan

Write-Host '== Build plugin (Release x64)' -ForegroundColor Cyan
& $Dotnet build (Join-Path $root 'SpicyLyricsAimp.csproj') -c Release -p:Platform=x64
if ($LASTEXITCODE -ne 0) { throw 'Build plugin gagal' }

if (-not $Iscc) {
    $Iscc = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Iscc) { throw 'Inno Setup 6 tidak ditemukan. Pasang dengan: winget install JRSoftware.InnoSetup' }

Write-Host '== Membuat installer' -ForegroundColor Cyan
& $Iscc "/DAppVersion=$version" (Join-Path $root 'installer\SpicyLyricsAimp.iss')
if ($LASTEXITCODE -ne 0) { throw 'Kompilasi installer gagal' }

Write-Host '== Membuat ZIP alat lirik per kata' -ForegroundColor Cyan
$tools = Join-Path $root 'tools'
$zip = Join-Path $root "installer\Output\SpicyLyricsAimp-AlignTools-$version.zip"
Compress-Archive -Force -DestinationPath $zip -Path @(
    (Join-Path $tools 'align_lyrics.py'),
    (Join-Path $tools 'Pasang-Align-Lyrics.bat'),
    (Join-Path $tools 'Buat-Lirik-Per-Kata.bat'),
    (Join-Path $tools 'PETUNJUK.txt')
)

Copy-Item -Force (Join-Path $root 'installer\Uninstall-SpicyLyricsAimp.bat') (Join-Path $root "installer\Output\SpicyLyricsAimp-Uninstall-$version.bat")

Write-Host ''
Write-Host 'Selesai:' -ForegroundColor Green
Get-ChildItem (Join-Path $root 'installer\Output') | Where-Object { $_.Name -like "*$version*" } |
    ForEach-Object { '  {0}  ({1:N1} MB)' -f $_.FullName, ($_.Length / 1MB) }
