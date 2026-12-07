# Pengembangan Spicy Lyrics for AIMP

Panduan untuk mengubah kode, menguji, dan membuat rilis (installer). Panduan untuk pengguna ada
di [README.md](README.md).

---

## 1. Kebutuhan

### Wajib (untuk build plugin dan installer)

| Alat | Untuk | Cara pasang |
|---|---|---|
| Windows 10/11 64-bit | | |
| .NET SDK 8 (atau lebih baru) | Build plugin (target .NET Framework 4.8) | `winget install Microsoft.DotNet.SDK.8` |
| Inno Setup 6.5+ | Membuat file setup `.exe` | `winget install JRSoftware.InnoSetup` |
| AIMP 5.x 64-bit | Menguji plugin | [aimp.ru](https://www.aimp.ru/) |
| Koneksi internet | Restore paket NuGet saat build pertama | |

Visual Studio **tidak wajib**. Kalau mau, Visual Studio 2022 dengan workload
".NET desktop development" atau VS Code juga bisa dipakai.

### Opsional (alat lirik per kata)

| Alat | Untuk |
|---|---|
| Python 3.10–3.14 (`winget install Python.Python.3.14`) | Menjalankan `tools/align_lyrics.py` |
| GPU NVIDIA | Penyelarasan cepat. Tanpa GPU tetap jalan, tapi lambat. |

---

## 2. Struktur proyek

```
SpicyLyricsAimp/
├─ SpicyLyricsAimp.csproj      build plugin; <Version> = versi rilis
├─ build-installer.ps1         satu perintah: build + installer + ZIP alat
├─ src/
│  ├─ Plugin.cs                titik masuk AIMP: menu "Spicy Lyrics" + hotkey Ctrl+Shift+L
│  ├─ AimpBridge.cs            semua akses ke AIMP (lagu, posisi, cover, antrean, playlist, mute…)
│  ├─ LyricsProvider.cs        cari lirik: file di folder lagu → tag → lrclib.net (+ cache)
│  └─ LyricsForm.cs            jendela WebView2 + pesan ke/dari halaman (10x per detik)
├─ web/
│  ├─ index.html               seluruh tampilan (HTML/CSS/JS dalam satu file)
│  └─ vendor/kawarp.js         background bergerak (MIT, jangan diubah)
├─ installer/
│  ├─ SpicyLyricsAimp.iss      skrip Inno Setup (antarmuka bahasa Inggris)
│  └─ Uninstall-SpicyLyricsAimp.bat  uninstaller klik-dua-kali (disalin ke Output saat build)
└─ tools/
   ├─ align_lyrics.py          alat lirik per kata (Whisper / stable-ts)
   ├─ Pasang-Align-Lyrics.bat  pemasang alat untuk pengguna (klik dua kali)
   ├─ Buat-Lirik-Per-Kata.bat  menjalankan alat untuk pengguna (klik dua kali / seret folder)
   └─ PETUNJUK.txt             petunjuk singkat yang ikut di ZIP alat
```

Folder hasil build (`bin/`, `obj/`, `dist/`, `installer/Output/`, `tools/.venv/`) tidak masuk git.

---

## 3. Build dan uji cepat (saat mengubah kode)

### Build plugin

```powershell
cd SpicyLyricsAimp
dotnet build -c Release -p:Platform=x64
```

Hasilnya ada di `dist\x64\SpicyLyricsAimp\`:

```
SpicyLyricsAimp.dll          proxy native aimp_dotnet (di-rename), yang dimuat AIMP
SpicyLyricsAimp_plugin.dll   kode C# kita
AIMP.SDK.dll, Microsoft.Web.WebView2.Core.dll, Microsoft.Web.WebView2.WinForms.dll
native\WebView2Loader.dll    HARUS di subfolder (lihat bagian 7)
web\index.html, web\vendor\kawarp.js
```

### Memasang hasil build ke AIMP untuk uji

Pilih salah satu:

- **Lewat installer** (paling mirip pengguna): buat installer (bagian 4), lalu jalankan.
- **Manual:**
  1. Tutup AIMP.
  2. Hapus folder lama `C:\Program Files\AIMP\Plugins\SpicyLyricsAimp`.
  3. Salin folder `dist\x64\SpicyLyricsAimp` ke `C:\Program Files\AIMP\Plugins\` (butuh izin admin).
  4. Buka AIMP. Kalau plugin baru pertama kali dipasang, centang di Pengaturan → Plugins.

Yang perlu disalin ulang tergantung bagian yang berubah:

| Yang diubah | Yang disalin ulang | Perlu restart AIMP? |
|---|---|---|
| `web/index.html` | `web\index.html` saja | Tidak. Tekan **F5** di jendela lirik. |
| Kode C# (`src/`) | `SpicyLyricsAimp_plugin.dll` | Ya |
| Paket NuGet / `.csproj` | seluruh folder | Ya |

Tips: `web/index.html` bisa langsung diedit di folder plugin AIMP, lalu tekan **F5**. Bisa juga
dibuka di Chrome/Edge biasa untuk mode demo. **F12** di jendela lirik membuka DevTools.

---

## 4. Membuat rilis (installer)

```powershell
cd SpicyLyricsAimp
powershell -ExecutionPolicy Bypass -File build-installer.ps1
```

Skrip ini:

1. membaca versi dari `<Version>` di `SpicyLyricsAimp.csproj`
2. mem-build plugin (Release x64)
3. mengompilasi `installer/SpicyLyricsAimp.iss` dengan versi itu
4. membuat ZIP alat lirik per kata

Hasilnya di `installer\Output\`:

| File | Dibagikan ke |
|---|---|
| `SpicyLyricsAimp-Setup-<versi>.exe` (±2,5 MB) | Semua pengguna |
| `SpicyLyricsAimp-AlignTools-<versi>.zip` | Pengguna lanjutan (opsional) |

Kalau `dotnet` atau Inno Setup tidak ada di PATH: `build-installer.ps1 -Dotnet C:\path\dotnet.exe -Iscc C:\path\ISCC.exe`.

### Yang dilakukan installer

- Mencari folder AIMP dari registry (`Uninstall\AIMP`), dengan cadangan `C:\Program Files\AIMP`.
- Menolak folder tanpa `AIMP.exe` atau dengan AIMP 32-bit (dicek dari header PE).
- Meminta AIMP di folder itu ditutup dulu.
- Mengunduh dan memasang **WebView2 Runtime** dan **Visual C++ Runtime (x64)** dari Microsoft,
  hanya kalau belum ada.
- Menyalin plugin ke `<AIMP>\Plugins\SpicyLyricsAimp\`, dan menghapus `WebView2Loader.dll` lama
  dari folder utama kalau ada.
- Membuat uninstaller (muncul di Pengaturan Windows → Apps).
- Bahasa installer: Indonesia atau Inggris, mengikuti bahasa Windows.

### Menguji installer tanpa menyentuh AIMP asli

Buat folder tiruan yang berisi salinan `AIMP.exe`, lalu pasang tanpa izin admin dengan `/CURRENTUSER`:

```powershell
$fake = "$env:TEMP\FakeAIMP"
New-Item -ItemType Directory -Force $fake | Out-Null
Copy-Item "C:\Program Files\AIMP\AIMP.exe" $fake
installer\Output\SpicyLyricsAimp-Setup-0.1.0.exe /VERYSILENT /CURRENTUSER /DIR="$fake" /LOG="$fake\setup.log"
Get-ChildItem "$fake\Plugins\SpicyLyricsAimp" -Recurse
& "$fake\Plugins\SpicyLyricsAimp\unins000.exe" /VERYSILENT     # uninstall
```

Catatan: di mode senyap (`/VERYSILENT`), WebView2 dan VC++ tidak diunduh. Unduhan hanya
terjadi di mode biasa (wizard).

---

## 5. Daftar periksa sebelum merilis

1. **Naikkan versi** di tiga tempat:
   - `SpicyLyricsAimp.csproj` → `<Version>` (installer dan nama file ikut otomatis)
   - `src/Plugin.cs` → argumen ketiga `[AimpPlugin("Spicy Lyrics", "rioBMO", "0.1.0", ...)]`
   - `src/LyricsProvider.cs` → `UserAgent` (`SpicyLyricsAimp/0.1 ...`)
2. **Buat repo GitHub** `github.com/rioBMO/SpicyLyricsAimp` kalau belum ada. Link ini ada di
   User-Agent yang dikirim ke lrclib.net (lrclib meminta setiap aplikasi menyertakan link proyek),
   dan juga di installer serta README.
3. Jalankan `build-installer.ps1`.
4. **Uji di AIMP sungguhan** (sebaiknya lewat installer):
   - [ ] Plugin muncul di Pengaturan → Plugins dengan nama, penulis, dan versi yang benar
   - [ ] Menu "Spicy Lyrics" dan Ctrl+Shift+L membuka jendela
   - [ ] Lirik dari `.lrc` di folder lagu, dari tag, dan dari lrclib (lagu tanpa lirik lokal)
   - [ ] Per kata: `.elrc` tepat, dan estimasi untuk `.lrc` biasa
   - [ ] Cover dan background bergerak berganti saat ganti lagu
   - [ ] Up Next (cover, klik, ✕) dan tab Playlist / Album / Folder
   - [ ] Tombol play/pause, next/prev, shuffle, repeat, volume, mute, ❤
   - [ ] Tukar sisi (scrollbar di kiri), layar penuh (ikon berganti), F5
   - [ ] Uninstall menghapus folder plugin
5. Buat **Release** di GitHub (tag `v<versi>`), lalu unggah kedua file dari `installer\Output\`.

Opsional: menandatangani installer (code signing) supaya peringatan SmartScreen tidak muncul.
Ini butuh sertifikat berbayar, lalu tambahkan `SignTool=` di `.iss`.

---

## 6. Alat lirik per kata (untuk developer)

Pengguna memakai file `.bat` (lihat README). Untuk developer, perintah langsungnya:

```powershell
cd SpicyLyricsAimp
python -m venv tools\.venv
tools\.venv\Scripts\python -m pip install torch --index-url https://download.pytorch.org/whl/cu126   # tanpa NVIDIA: .../whl/cpu
tools\.venv\Scripts\python -m pip install stable-ts soundfile soxr mutagen
tools\.venv\Scripts\python tools\align_lyrics.py "C:\Users\kamu\Music"
```

Opsi: `--force` (buat ulang `.elrc`), `--model small|medium|large-v3` (bawaan `medium`),
`--lang id|en|auto`, `--max-drift 2.5`, `--cpu`.

- Jangan jalankan `pip install --upgrade pip` di venv ini. Upgrade yang gagal di tengah jalan
  (file terkunci) merusak pip, sehingga venv harus dibuat ulang.
- `ffmpeg` tidak dibutuhkan. Audio dibaca dengan `soundfile`, jadi M4A/AAC belum didukung.

---

## 7. Catatan teknis penting (jebakan yang pernah terjadi)

| Topik | Penjelasan |
|---|---|
| **Folder utama plugin hanya boleh berisi DLL .NET** | Loader aimp_dotnet mencoba memuat setiap `*.dll` di folder utama sebagai assembly .NET. DLL native (`WebView2Loader.dll`) membuatnya error. Loader lalu mencoba menulis log ke `C:\aimp_dotnet.log`, yang gagal tanpa izin admin, sehingga **plugin tidak muncul tanpa pesan apa pun**. Karena itu `WebView2Loader.dll` ditaruh di `native\`, dan `LyricsForm` memanggil `SetLoaderDllFolderPath(...\native)`. |
| Cache plugin gagal di AIMP | Kalau plugin pernah gagal dimuat, `%APPDATA%\AIMP\AIMP.ini` → `[Plugins.CachedInfo]` bisa berisi `SpicyLyricsAimp.dll=0|||||...` (kolom nama kosong). Hapus baris itu saat AIMP tertutup. |
| `ServiceFileInfo.GetFileInfoFromFileUri` rusak di AimpSDK 5.3 | Wrapper-nya mengirim objek FileInfo `null` ke AIMP, jadi selalu gagal. Cover lagu lain (Up Next, Playlist) dibaca langsung dari file: blok `PICTURE` di FLAC dan `APIC` di ID3 (`AimpBridge.ReadEmbeddedPicture`). |
| File lagu sedang dibuka AIMP | Buka dengan `FileShare.ReadWrite`. AIMP sering membuka lagu berikutnya lebih dulu (gapless). |
| Proxy aimp_dotnet butuh VC++ Runtime | `vcruntime140.dll` dan `msvcp140.dll` x64. Installer memasangnya kalau belum ada. |
| Data WebView2 | Disimpan di `%LOCALAPPDATA%\SpicyLyricsAimp\WebView2`, karena Program Files tidak bisa ditulis. `localStorage` (pengaturan ⚙) ikut di sana. |
| User-Agent lrclib | Wajib berisi nama, versi, dan link proyek (lihat daftar periksa rilis). |
| Spicy Lyrics berlisensi AGPL-3.0 | **Jangan menyalin kodenya.** Yang boleh diambil hanya ide dan angka pengaturan (misalnya skala 0,95 → 1,05, frekuensi pegas). Kawarp sendiri berlisensi MIT, jadi boleh disertakan apa adanya. |
| File `.bat` harus berakhiran baris CRLF | Dengan LF saja, `goto` dan label di cmd bisa gagal. Kalau file `.bat` diedit dengan editor yang mengubah ke LF, kembalikan ke CRLF. |
| Uji halaman di Edge headless | `--virtual-time-budget` membuat animasi Web Animations tidak pernah selesai. Pakai waktu sungguhan, misalnya lewat DevTools Protocol. |
