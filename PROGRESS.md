# Progress

Status pengerjaan Spicy Lyrics for AIMP: apa yang sudah selesai, apa yang sudah diuji, dan apa
yang masih perlu dikerjakan. Centang kotaknya (`- [x]`) saat sebuah pekerjaan selesai.

Terakhir diperbarui: 2026-12-07 · Versi kode: **0.2.0** (dirilis 2026-12-07)

Lihat juga: [README.md](README.md) (pengguna) · [DEVELOPMENT.md](DEVELOPMENT.md) (build, rilis, catatan teknis)

**Keterangan status uji**

| Tanda | Arti |
|---|---|
| ✅ AIMP | Sudah dicoba dan dipastikan jalan di AIMP 5.40 x64 |
| 🧪 Uji | Lolos uji otomatis (Edge headless / folder AIMP tiruan), belum dicoba di AIMP |
| ⬜ | Belum diuji |

---

## Sudah selesai

### Inti plugin

| Fitur | Status |
|---|---|
| Plugin .NET (aimp_dotnet 5.3) termuat di AIMP 5.40 x64 | ✅ AIMP |
| Menu AIMP "Spicy Lyrics" + hotkey Ctrl+Shift+L (lokal, bisa dijadikan global) | ✅ AIMP |
| Jendela WebView2, sinkron posisi lagu 10x per detik, data di `%LOCALAPPDATA%` | ✅ AIMP |
| Kontrol: putar/jeda, prev (kembali ke awal kalau > 3 detik), next, shuffle, repeat, volume | ✅ AIMP |
| Mute memakai mute bawaan AIMP (unmute kembali ke volume semula) | ✅ AIMP |
| ❤ = rating 5 bintang di AIMP | ✅ AIMP |

### Lirik

| Fitur | Status |
|---|---|
| File lirik di folder lagu dengan nama sama (`.elrc`) | ✅ AIMP |
| Pencocokan nama bebas urutan judul–artis (`Judul - Artis.lrc` untuk `Artis - Judul.flac`) | ✅ AIMP |
| Lirik dari tag file | ✅ AIMP |
| lrclib.net + cache; utamakan lirik sinkron, tetap pakai lirik biasa kalau hanya itu yang ada | ✅ AIMP |
| Highlight per kata dari Enhanced LRC / TTML | ✅ AIMP |
| Estimasi per kata untuk lirik per baris (bisa dimatikan di ⚙) | ✅ AIMP |
| Alat lirik per kata dari audio (`tools/align_lyrics.py`, Whisper/stable-ts): 30 lagu diproses | ✅ AIMP |
| File klik-dua-kali untuk alat tersebut (`Pasang-Align-Lyrics.bat`, `Buat-Lirik-Per-Kata.bat`) | ✅ Dijalankan penuh di Python 3.14 + CUDA (hasil `.elrc` sama persis dengan 3.13); `Pasang-Align-Lyrics.bat` dari ZIP rilis juga berhasil lewat klik dua kali |

### Tampilan dan animasi

| Fitur | Status |
|---|---|
| Background bergerak (Kawarp, pengaturan sama dengan Spicy Lyrics) | ✅ AIMP |
| Up Next dengan cover (cover dibaca langsung dari FLAC/MP3) | ✅ AIMP |
| ✕ di Up Next = lewati sekali, tanpa mengubah playlist | ✅ AIMP |
| Tab Playlist dengan filter Album / Folder, cover dimuat bertahap | ✅ AIMP |
| Tukar sisi panel lagu ↔ lirik, dengan animasi | ✅ AIMP |
| Saat ditukar, scrollbar lirik di tepi kiri jendela | ✅ AIMP |
| Ikon layar penuh berganti sesuai status | ✅ AIMP |
| Animasi kata ala Spicy Lyrics (pegas: skala, naik-turun, glow) + per huruf untuk kata panjang | ✅ AIMP |
| Transisi ganti lagu (lirik, judul, cover) | ✅ AIMP |
| Blur baris 1,25 px per jarak + scroll pegas | ✅ AIMP |
| Titik interlude beranimasi; animasi pindah Lirik ↔ Up Next ↔ Playlist | ✅ AIMP |
| Jendela mini (PiP): selalu di atas, bergantian dengan jendela besar | ✅ AIMP (versi pertama) |
| Jendela mini bergaya popup Spicy Lyrics: tanpa bingkai, dock bawah (judul, progress, kontrol muncul saat mouse bergerak) | ✅ AIMP |
| Ukuran awal jendela mini benar-benar 390×379 seperti popup Spicy Lyrics (sebelumnya terkunci di 720×460, batas minimum jendela besar) | 🧪 Uji (form WinForms tiruan + build) |

### Distribusi

| Fitur | Status |
|---|---|
| Installer Inno Setup: cari folder AIMP, tolak AIMP 32-bit, pasang WebView2 / VC++ kalau perlu, uninstaller | ✅ AIMP (wizard, AIMP 5.40); unduh WebView2 / VC++ belum diuji |
| `build-installer.ps1`: build + installer + ZIP alat dalam satu perintah | ✅ (2026-11-30, .NET SDK 10 + Inno Setup 6.7.3) |
| README (pengguna) dan DEVELOPMENT (developer) | — |

### Masalah yang sudah diperbaiki

- Plugin tidak muncul di AIMP: DLL native `WebView2Loader.dll` di folder utama membuat loader
  aimp_dotnet gagal tanpa pesan. Sekarang file itu ada di `native\`.
- Cover Up Next kosong: `GetFileInfoFromFileUri` di AimpSDK 5.3 rusak. Cover sekarang dibaca
  langsung dari file, termasuk file yang sedang dibuka AIMP.
- `.lrc` tidak ditemukan karena nama file `Judul - Artis.lrc` tidak sama dengan `Artis - Judul.flac`.
- Unmute selalu kembali ke 80%.
- ✕ di Up Next mematikan centang lagu di playlist secara permanen.
- lrclib menolak hasil yang hanya punya lirik biasa.
- Jendela tetap tanpa bingkai kalau ditutup saat layar penuh.
- Jendela mini selalu terbuka 720×460: ukurannya diset sebelum batas minimum jendela besar diturunkan.
- Tombol ✕ / ▣ di jendela mini susah ditekan: strip geser di atasnya menutupi tombol (beda lapisan z-index).

---

## Perlu dikerjakan sebelum rilis pertama (v0.1.0)

- [x] Buat repo GitHub: https://github.com/rioBMO/SpicyLyricsAimp
- [x] Pilih lisensi dan tambahkan file `LICENSE` (MIT)
- [x] Samakan nama pembuat: `rioBMO` di plugin dan installer
- [x] Tambahkan keterangan di README bahwa proyek ini tidak berafiliasi dengan Spicy Lyrics
- [x] ~~Pasang .NET SDK 8 di laptop developer (`winget install Microsoft.DotNet.SDK.8`)~~ Tidak perlu: build berhasil dengan .NET SDK 10 yang sudah terpasang (2026-11-30)
- [x] Coba di AIMP semua yang masih bertanda 🧪 atau ⬜ di atas, terutama:
  - [x] animasi baru (kata/huruf, ganti lagu, scroll, interlude) dan scrollbar kiri saat ditukar
  - [x] tombol kontrol, ❤ (rating), mute, dan ✕ di Up Next
  - [x] lirik dari tag, `.lrc` dengan nama `Judul - Artis`, estimasi per kata, dan lrclib (lagu tanpa lirik lokal)
- [x] Coba installer secara biasa (wizard, bukan mode senyap) ke AIMP sungguhan
- [ ] Coba installer di Windows yang belum punya WebView2 / VC++ (misalnya Windows Sandbox), untuk memastikan unduhannya jalan
  (ditunda: laptop developer memakai Windows 11 Home, yang tidak punya Windows Sandbox; perlu VM atau PC lain)
- [x] Tambahkan screenshot ke README (mode demo, `docs/`)
- [x] Jalankan daftar periksa rilis di DEVELOPMENT.md bagian 5, lalu buat GitHub Release `v0.1.0`
  (https://github.com/rioBMO/SpicyLyricsAimp/releases/tag/v0.1.0). Uninstall sudah dicek bersih.
  - [x] Sisa uji setelah pasang ulang: nama/penulis/versi di Pengaturan → Plugins, dan F5

## Sudah diketahui, belum dikerjakan

- [ ] Tombol ❤ di baris Up Next hanya mengubah ikon, belum memberi rating di AIMP
- [ ] Versi masih ditulis di tiga tempat (`.csproj`, `Plugin.cs`, User-Agent); sebaiknya satu sumber
- [ ] Installer belum mengaktifkan plugin di AIMP otomatis (cara aman mengubah `AIMP.ini` belum dipastikan)
- [ ] Installer belum ditandatangani digital, jadi muncul peringatan SmartScreen

## Ide / nanti

- [ ] Dukungan AIMP 32-bit (build x86 + installer memilih otomatis)
- [ ] Alat align mendukung M4A/AAC
- [ ] Animasi per huruf yang mendorong huruf di sebelahnya, seperti mode "Bloom" Spicy Lyrics
- [x] Antarmuka bahasa Inggris: halaman, menu/pesan plugin, installer (hanya Inggris), uninstaller (2026-12-07). Lirik lagu demo tetap seperti semula
- [ ] Cek pembaruan otomatis dari GitHub Releases

## Batasan dari AIMP / SDK (tidak bisa diperbaiki di sisi plugin)

- Saat shuffle aktif, SDK hanya memberi tahu satu lagu berikutnya. Sisa Up Next mengikuti urutan playlist.
- Daftar lagu yang di-✕ hilang saat AIMP ditutup.
- Lagu yang di-✕ hanya dilewati sekali. Kalau sesudahnya menekan Prev, AIMP mundur ke lagu itu dan
  memutarnya, karena playlist AIMP tidak diubah. Sengaja dibiarkan: tombol Prev AIMP, hotkey media, dan
  earphone tidak lewat plugin, jadi perbaikan hanya di jendela lirik akan membuat perilakunya tidak konsisten.

---

## Riwayat

| Tanggal | Perubahan |
|---|---|
| 2026-11-19 | Kode awal dicek dan berhasil di-compile; perbaikan mute, ✕, lrclib; pencocokan `.lrc` fleksibel |
| 2026-11-19 | Plugin berhasil termuat di AIMP (perbaikan `WebView2Loader.dll`) |
| 2026-11-19 | Estimasi per kata + alat lirik per kata dari audio; Kawarp; cover Up Next |
| 2026-11-19 | Tab Playlist (Album/Folder); tukar sisi; ikon layar penuh; animasi ala Spicy Lyrics |
| 2026-11-19 | Installer Inno Setup, file klik-dua-kali alat align, README + DEVELOPMENT |
| 2026-11-23 | Dokumen progress ini; lisensi MIT; nama pembuat diseragamkan menjadi rioBMO; keterangan "bukan proyek resmi" di README |
| 2026-11-23 | Repo GitHub dibuat dan commit pertama di-push |
| 2026-11-30 | Installer 0.1.0 dibuat (.NET SDK 10 + Inno Setup 6.7.3) dan dipasang lewat wizard; semua fitur 🧪/⬜ dicoba di AIMP dan lolos |
| 2026-11-30 | GitHub Release `v0.1.0` diterbitkan (installer + ZIP alat align) |
| 2026-11-30 | Alat align menerima Python 3.14 (sebelumnya 3.10–3.13); diuji penuh dengan PyTorch CUDA |
| 2026-11-30 | ZIP alat align di Release v0.1.0 diganti versi Python 3.14; pemasangan lewat klik dua kali berhasil |
| 2026-12-07 | Jendela mini (PiP) ala Spicy Lyrics: tombol baru di toolbar, jendela kecil selalu di atas |
| 2026-12-07 | Antarmuka plugin dan installer diganti ke bahasa Inggris |
| 2026-12-07 | GitHub Release `v0.2.0` diterbitkan (installer, uninstaller, ZIP alat align) |
