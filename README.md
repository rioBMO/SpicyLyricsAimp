# Spicy Lyrics for AIMP

Plugin untuk pemutar musik [AIMP](https://www.aimp.ru/) yang menampilkan lirik sinkron dengan
tampilan ala Spicy Lyrics: kata menyala satu per satu, background bergerak dari cover lagu,
titik interlude, daftar Up Next, dan daftar lagu di playlist yang sedang diputar.

![Jendela lirik: kata menyala satu per satu](docs/screenshot-lirik.png)

![Panel Up Next dengan cover lagu](docs/screenshot-upnext.png)

<sub>Tangkapan layar memakai mode demo bawaan (lirik, judul, dan cover contoh).</sub>

> **Bukan proyek resmi.** Plugin ini tidak berafiliasi dengan, dan tidak didukung oleh,
> [Spicy Lyrics](https://github.com/Spikerko/spicy-lyrics) maupun pembuatnya, dan juga bukan
> plugin resmi AIMP. Nama "Spicy Lyrics" dipakai hanya untuk menunjukkan gaya tampilan yang
> menjadi inspirasinya.

> Untuk yang ingin mengubah kode atau membuat installer sendiri, baca [DEVELOPMENT.md](DEVELOPMENT.md).

---

## Kebutuhan

| Kebutuhan | Keterangan |
|---|---|
| Windows 10 atau 11, 64-bit | |
| AIMP 5.x **64-bit** | Cek di AIMP → Menu → *About*. AIMP 32-bit tidak didukung. |
| Microsoft Edge WebView2 Runtime | Sudah ada di Windows 11. Kalau belum ada, **dipasang otomatis** oleh installer. |
| Microsoft Visual C++ Runtime | **Dipasang otomatis** oleh installer kalau belum ada. |
| .NET Framework 4.8 | Sudah ada di Windows 10 versi 1903 ke atas dan Windows 11. |
| Internet | Hanya untuk mencari lirik di lrclib.net, dan untuk installer kalau perlu memasang WebView2/VC++. |

## Cara memasang

1. Unduh **`SpicyLyricsAimp-Setup-<versi>.exe`** dari halaman
   [Releases](https://github.com/rioBMO/SpicyLyricsAimp/releases).
2. **Tutup AIMP** kalau sedang terbuka.
3. Klik dua kali file setup tersebut.
   - Kalau muncul **"Windows protected your PC"**, klik **More info → Run anyway**. Peringatan ini
     muncul karena installer belum ditandatangani secara digital, bukan karena berbahaya.
   - Klik **Yes** saat Windows meminta izin administrator. Plugin dipasang di folder AIMP
     (`C:\Program Files\AIMP`), yang memang butuh izin itu.
4. Ikuti langkah di layar. Folder AIMP dicari otomatis. Kalau AIMP-mu dipasang di tempat lain,
   pilih foldernya (yang berisi `AIMP.exe`).
5. Di halaman terakhir, centang **Buka AIMP sekarang**, lalu klik **Finish**.
6. Di AIMP, pastikan plugin aktif: **Menu → Pengaturan (Preferences) → Plugins**, lalu centang
   **Spicy Lyrics**. Kalau AIMP meminta restart, restart dulu.

Untuk memperbarui ke versi baru, jalankan saja installer versi barunya dengan cara yang sama.

## Cara memakai

Buka jendela lirik lewat **Menu AIMP → Spicy Lyrics**, atau tekan **Ctrl+Shift+L** saat jendela
AIMP aktif. Hotkey bisa diubah di Pengaturan AIMP → *Hotkeys* → grup "Spicy Lyrics". Di sana
hotkey juga bisa dijadikan global, supaya bisa dipakai dari aplikasi lain.

Putar lagu di AIMP seperti biasa. Judul, cover, dan lirik di jendela ini ikut berganti otomatis.

### Kontrol

| Kontrol | Fungsi |
|---|---|
| Klik baris lirik | Lompat ke bagian lagu itu |
| Spasi / ← → | Putar-jeda / mundur-maju 5 detik |
| Tombol di bawah kiri | Putar-jeda, sebelumnya, berikutnya, acak, ulangi, volume, ❤ |
| ❤ | Memberi rating 5 bintang di AIMP (klik lagi untuk menghapus) |
| Q, atau tombol daftar | Buka/tutup panel **Up Next** |
| Tab **Up Next** | Lagu-lagu berikutnya. Klik lagu untuk memutarnya. **✕** melewati lagu itu sekali tanpa mengubah playlist. |
| Tab **Playlist** | Semua lagu di playlist yang sedang diputar. Pilih **Album** atau **Folder** untuk hanya melihat lagu dari album/folder yang sama. |
| ⇄ (toolbar atas) | Tukar sisi: panel lagu di kanan, lirik di kiri |
| F, atau ⛶ | Layar penuh |
| ⧉ | Salin lirik |
| ⚙ | Pengaturan (lihat di bawah) |
| ▣ (jendela mini) | Ganti ke jendela mini yang selalu di atas, seperti popup Spicy Lyrics: lirik di atas, judul dan progress bar di bawah. Gerakkan mouse untuk memunculkan kontrol putar dan tombol ✕ / ▣ (kembali ke jendela besar). Geser jendela dari bagian atasnya, ubah ukuran dari tepinya. |
| ✕ (toolbar atas) | Tutup jendela lirik (buka lagi lewat menu/hotkey) |

### Pengaturan (⚙)

| Pengaturan | Fungsi |
|---|---|
| Lyrics offset | Menggeser waktu lirik. Angka positif membuat lirik muncul lebih cepat. |
| Lyrics size | Memperbesar atau memperkecil lirik |
| Blur inactive lines | Mematikan blur kalau laptop terasa berat |
| Estimate word timing | Menyalakan lirik per kata walaupun liriknya hanya sinkron per baris (lihat di bawah) |

Pengaturan tersimpan otomatis.

## Dari mana liriknya?

Lirik dicari dengan urutan berikut:

1. **File lirik di folder lagu**: `.ttml`, `.elrc`, atau `.lrc`.
   - Namanya boleh sama dengan nama file lagu (`Judul Lagu.lrc`), atau berisi judul dan artis
     dalam urutan apa pun (`Artis - Judul.lrc` maupun `Judul - Artis.lrc`).
   - Huruf besar/kecil, tanda baca, dan teks dalam kurung seperti `(Remastered)` diabaikan.
2. **Lirik di dalam tag file lagu**, yang bisa diisi lewat Tag Editor AIMP.
3. **[lrclib.net](https://lrclib.net)** (internet, gratis). Hasilnya disimpan supaya tidak perlu
   diunduh ulang.

Kalau ketiganya tidak ada, jendela lirik menampilkan "No lyrics available".

## Lirik per kata

Supaya kata menyala satu per satu, lirik perlu tahu **kapan setiap kata dinyanyikan**. File
`.lrc` biasa dan lirik dari lrclib hanya punya waktu per baris. Ada tiga kemungkinan:

| Sumber lirik | Hasil |
|---|---|
| `.ttml` atau Enhanced LRC (`.elrc` / `.lrc` dengan waktu per kata) | Per kata, **tepat** |
| `.lrc` biasa / tag / lrclib, dengan *Estimate word timing* aktif (bawaan) | Per kata, **perkiraan**. Kadang tidak pas dengan suara penyanyi. |
| Sama seperti di atas, dengan estimasi dimatikan | Satu baris menyala sekaligus |

### Alat lirik per kata (opsional, untuk pengguna lanjutan)

Alat ini mengubah lirik per baris yang sudah kamu punya menjadi lirik per kata yang **tepat**,
dengan mendengarkan lagunya memakai AI (Whisper). Hasilnya file `NamaLagu.elrc` di samping
file lagu, yang otomatis dipakai plugin. File lagu dan `.lrc` tidak diubah.

**Kebutuhan:** ruang kosong sekitar 6 GB, internet saat memasang (unduhan sekitar 3 GB), dan
sebaiknya kartu grafis NVIDIA (sekitar 5–20 detik per lagu; tanpa NVIDIA tetap bisa, tapi jauh lebih
lambat). Format lagu: FLAC, MP3, WAV, OGG, OPUS.

**Langkah** (tanpa mengetik perintah apa pun):

1. Unduh **`SpicyLyricsAimp-AlignTools-<versi>.zip`** dari halaman
   [Releases](https://github.com/rioBMO/SpicyLyricsAimp/releases), lalu ekstrak ke folder mana
   saja, misalnya `Documents\SpicyLyricsAlign`.
2. Klik dua kali **`Pasang-Align-Lyrics.bat`**. Cukup sekali.
   Kalau Python belum ada, halaman unduhannya dibuka otomatis: pasang **Python 3.14**, centang
   **"Add python.exe to PATH"**, lalu klik dua kali file itu lagi.
3. Klik dua kali **`Buat-Lirik-Per-Kata.bat`**, lalu pilih folder musik. Subfoldernya ikut
   diproses. Bisa juga dengan menyeret folder atau file lagu ke file `.bat` ini.
4. Di AIMP, ganti lagu atau tekan **F5** di jendela lirik.

Lagu yang sudah punya `.elrc` dilewati, jadi langkah 3 aman diulang setelah menambah lagu. Kalau
hasil sebuah lagu terasa meleset, hapus file `.elrc`-nya, dan plugin kembali memakai perkiraan.

## Menghapus plugin

**Pengaturan Windows → Apps → Installed apps → "Spicy Lyrics for AIMP" → Uninstall.**
AIMP sebaiknya ditutup dulu.

Cache lirik dan pengaturan tampilan tidak ikut terhapus. Kalau ingin menghapusnya juga, hapus
folder `%LOCALAPPDATA%\SpicyLyricsAimp`.

## Privasi

Plugin hanya terhubung ke internet untuk mencari lirik di lrclib.net, yaitu kalau lirik tidak
ditemukan di folder lagu maupun di tag. Yang dikirim hanya judul, artis, album, dan durasi
lagu. Hasilnya disimpan di `%LOCALAPPDATA%\SpicyLyricsAimp\lyrics-cache\`.

## Kalau ada masalah

| Masalah | Coba ini |
|---|---|
| "Spicy Lyrics" tidak ada di daftar Plugins AIMP | Pastikan AIMP-nya 64-bit, lalu restart AIMP. Kalau masih tidak ada, jalankan installer lagi. |
| Menu "Spicy Lyrics" tidak muncul | Plugin belum dicentang di Pengaturan → Plugins, atau AIMP belum direstart. |
| Ctrl+Shift+L tidak bereaksi | Hotkey ini hanya bekerja saat jendela utama AIMP aktif. Jadikan global di Pengaturan → Hotkeys. |
| Jendela lirik kosong atau ada pesan WebView2 | Pasang [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) ("Evergreen Bootstrapper"), lalu buka lagi. |
| Lirik tidak ditemukan padahal ada file `.lrc` | Pastikan file `.lrc` ada di folder yang sama dengan lagunya, dan namanya berisi judul + artis. |
| Lirik terlalu cepat atau telat | Atur **Offset** di ⚙. |
| Terasa berat atau patah-patah | Matikan **Blur inactive lines** di ⚙. |

## Batasan

- Saat **shuffle** aktif, AIMP hanya memberi tahu satu lagu berikutnya dengan pasti. Sisa daftar
  Up Next mengikuti urutan playlist.
- Lirik dari lrclib hanya sinkron per baris. Untuk per kata yang tepat, pakai alat lirik per kata.
- Hanya untuk AIMP 64-bit.

## Lisensi

Spicy Lyrics for AIMP dirilis dengan lisensi [MIT](LICENSE) © 2026 rioBMO.

### Lisensi pihak ketiga

- [aimp_dotnet](https://github.com/martin211/aimp_dotnet) (AimpSDK): MIT
- Microsoft Edge WebView2 SDK: lisensi Microsoft
- [Kawarp](https://github.com/better-lyrics/kawarp) (`web/vendor/kawarp.js`, background bergerak): MIT, © Better Lyrics
- Alat lirik per kata memakai [stable-ts](https://github.com/jianfch/stable-ts) dan
  [Whisper](https://github.com/openai/whisper) (MIT), serta PyTorch (BSD)
- Tampilan terinspirasi dari [Spicy Lyrics](https://github.com/Spikerko/spicy-lyrics) (AGPL-3.0).
  Kodenya ditulis sendiri. Tidak ada kode Spicy Lyrics yang disalin, hanya nilai-nilai pengaturan
  animasinya yang dicocokkan.
