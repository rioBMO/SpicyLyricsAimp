using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using AIMP.SDK;
using AIMP.SDK.MessageDispatcher;
using AIMP.SDK.Player;
using AIMP.SDK.Playlist.Objects;

namespace SpicyLyricsAimp
{
    internal sealed class TrackInfo
    {
        public string Key;          // identitas lagu (path + judul) untuk deteksi ganti lagu
        public string FileName;
        public string Title;
        public string Artist;
        public string Album;
        public double DurationMs;
        public string EmbeddedLyrics;
        public string CoverDataUrl; // data:image/jpeg;base64,...
    }

    internal sealed class PlaylistTrack
    {
        public string Title;
        public string Artist;
        public string Album;
        public string Folder;
        public string FileName;
        public double DurationMs;
    }

    internal sealed class QueueEntry
    {
        public IAimpPlaylistItem Item;
        public string Title;
        public string Artist;
        public double DurationMs;
        public string CoverDataUrl;
    }

    /// <summary>
    /// Semua akses ke AIMP lewat sini. Semua method dipanggil dari thread utama
    /// (timer WinForms / event hook), karena API AIMP tidak thread-safe.
    /// </summary>
    internal sealed class AimpBridge
    {
        private readonly IAimpPlayer _player;
        private readonly Dictionary<string, string> _thumbCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private List<QueueEntry> _lastQueue = new List<QueueEntry>();

        // Lagu yang di-✕ dari Up Next (hanya di memori, playlist tidak diubah).
        // Setiap lagu dilompati sekali, lalu dihapus dari daftar ini.
        private readonly HashSet<string> _skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private SynchronizationContext _ui;

        public readonly MessageHook Hook = new MessageHook();

        /// <summary>Dipicu saat lagu berganti / info lagu berubah.</summary>
        public event Action TrackChanged;
        /// <summary>Dipicu saat play/pause, shuffle, repeat, volume berubah.</summary>
        public event Action StateChanged;

        public AimpBridge(IAimpPlayer player)
        {
            _player = player;
            Hook.Handler = OnCoreMessage;
        }

        public IAimpPlayer Player => _player;

        private void OnCoreMessage(AimpCoreMessageType message, int param1)
        {
            switch (message)
            {
                case AimpCoreMessageType.EventStreamStart:
                case AimpCoreMessageType.EventStreamStartSubtrack:
                    // Lagu yang di-✕ dari Up Next: lompati begitu mulai diputar.
                    // Ditunda lewat Post supaya tidak mengirim perintah dari dalam hook.
                    if (_skipped.Count > 0) _ui?.Post(_ => SkipIfMarked(), null);
                    TrackChanged?.Invoke();
                    break;
                case AimpCoreMessageType.EventPlayingFileInfo:
                    TrackChanged?.Invoke();
                    break;
                case AimpCoreMessageType.EventPlayerState:
                case AimpCoreMessageType.EventPropertyValue:
                    StateChanged?.Invoke();
                    break;
            }
        }

        // ------------------------------------------------------------------ status pemutar

        public bool IsPlaying => _player.ServicePlayer.State == AimpPlayerState.Playing;
        public double PositionMs => _player.ServicePlayer.Position * 1000.0;
        public double DurationMs => _player.ServicePlayer.Duration * 1000.0;

        public float Volume
        {
            get => _player.ServicePlayer.Volume;
            set => _player.ServicePlayer.Volume = Math.Max(0f, Math.Min(1f, value));
        }

        public bool Shuffle
        {
            get => GetBoolProperty(AimpCoreMessageType.PropertyShuffle);
            set => SetBoolProperty(AimpCoreMessageType.PropertyShuffle, value);
        }

        public bool Repeat
        {
            get => GetBoolProperty(AimpCoreMessageType.PropertyRepeat);
            set => SetBoolProperty(AimpCoreMessageType.PropertyRepeat, value);
        }

        /// <summary>Mute bawaan AIMP: volume tetap tersimpan, jadi unmute kembali ke volume semula.</summary>
        public bool Muted
        {
            get => GetBoolProperty(AimpCoreMessageType.PropertyMute);
            set => SetBoolProperty(AimpCoreMessageType.PropertyMute, value);
        }

        /// <summary>"Suka" dipetakan ke rating 5 bintang di AIMP.</summary>
        public bool Liked
        {
            get
            {
                var item = _player.ServicePlayer.CurrentPlaylistItem;
                return item != null && item.Mark >= 5;
            }
            set
            {
                var item = _player.ServicePlayer.CurrentPlaylistItem;
                if (item != null) item.Mark = value ? 5 : 0;
            }
        }

        private bool GetBoolProperty(AimpCoreMessageType property)
        {
            IntPtr mem = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.WriteInt32(mem, 0);
                IntPtr p = mem;
                var r = _player.ServiceMessageDispatcher.Send(property, (int)AimpCoreMessageType.PropertyValueGet, ref p);
                return r.ResultType == ActionResultType.OK && Marshal.ReadInt32(mem) != 0;
            }
            finally { Marshal.FreeHGlobal(mem); }
        }

        private void SetBoolProperty(AimpCoreMessageType property, bool value)
        {
            IntPtr mem = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.WriteInt32(mem, value ? 1 : 0);
                IntPtr p = mem;
                _player.ServiceMessageDispatcher.Send(property, (int)AimpCoreMessageType.PropertyValueSet, ref p);
            }
            finally { Marshal.FreeHGlobal(mem); }
        }

        // ------------------------------------------------------------------ perintah

        public void TogglePlay() => _player.ServiceMessageDispatcher.Send(AimpCoreMessageType.CmdPlayPause);
        public void Next() => _player.ServiceMessageDispatcher.Send(AimpCoreMessageType.CmdNext);

        /// <summary>Seperti Spotify: kalau sudah lewat 3 detik, kembali ke awal lagu dulu.</summary>
        public void Prev()
        {
            if (_player.ServicePlayer.Position > 3) _player.ServicePlayer.Position = 0;
            else _player.ServiceMessageDispatcher.Send(AimpCoreMessageType.CmdPrev);
        }

        public void SeekMs(double ms) => _player.ServicePlayer.Position = Math.Max(0, ms / 1000.0);

        public void PlayQueueIndex(int index)
        {
            if (index < 0 || index >= _lastQueue.Count) return;
            var item = _lastQueue[index].Item;
            _skipped.Remove(ItemKey(item));   // dipilih langsung -> jangan dilompati
            _player.ServicePlayer.Play(item);
        }

        /// <summary>
        /// Tombol ✕ di Up Next: lagu itu disembunyikan dari Up Next dan dilompati sekali
        /// saat gilirannya tiba. Playlist tidak diubah (centang / urutan tetap), dan
        /// daftar ini hilang saat AIMP ditutup.
        /// </summary>
        public void SkipQueueIndex(int index)
        {
            if (index < 0 || index >= _lastQueue.Count) return;
            _ui = SynchronizationContext.Current ?? _ui;   // dipanggil dari thread UI (WebView2)
            _skipped.Add(ItemKey(_lastQueue[index].Item));
        }

        private void SkipIfMarked()
        {
            try
            {
                var cur = _player.ServicePlayer.CurrentPlaylistItem;
                if (cur != null && _skipped.Remove(ItemKey(cur)))
                    Next();
            }
            catch { }
        }

        private static string ItemKey(IAimpPlaylistItem item)
        {
            if (item == null) return "";
            return (item.PlayList?.Id ?? "") + "|" + (item.FileName ?? "") + "|" + (item.DisplayText ?? "");
        }

        // ------------------------------------------------------------------ info lagu

        public TrackInfo GetCurrentTrack()
        {
            using (var fi = _player.ServicePlayer.CurrentFileInfo)
            {
                if (fi == null) return null;
                var t = new TrackInfo
                {
                    FileName = fi.FileName ?? "",
                    Title = fi.Title,
                    Artist = fi.Artist,
                    Album = fi.Album,
                    DurationMs = fi.Duration * 1000.0,
                    EmbeddedLyrics = fi.Lyrics,
                };
                if (string.IsNullOrWhiteSpace(t.Title))
                    t.Title = Path.GetFileNameWithoutExtension(t.FileName);
                if (t.DurationMs <= 0) t.DurationMs = DurationMs;
                t.Key = t.FileName + "|" + t.Title + "|" + t.Artist;

                using (var bmp = fi.AlbumArt)
                    t.CoverDataUrl = bmp != null ? ToDataUrl(bmp, 640) : null;
                if (t.CoverDataUrl == null)
                    t.CoverDataUrl = FolderCover(t.FileName, 640);
                return t;
            }
        }

        // ------------------------------------------------------------------ antrean / Up Next

        /// <summary>Tanda tangan murah untuk mendeteksi perubahan antrean tanpa membaca semua item.</summary>
        public string GetQueueSignature()
        {
            var cur = _player.ServicePlayer.CurrentPlaylistItem;
            if (cur == null) return "";
            var pl = cur.PlayList;
            if (pl == null) return "";
            return pl.Id + "|" + cur.Index + "|" + pl.GetItemCount() + "|" + Shuffle + "|" + Repeat;
        }

        public string GetPlaylistName()
        {
            var cur = _player.ServicePlayer.CurrentPlaylistItem;
            return cur?.PlayList?.Name ?? "";
        }

        /// <summary>
        /// Lagu-lagu berikutnya menurut urutan playlist yang sedang diputar.
        /// Catatan: saat shuffle aktif, urutan asli AIMP tidak bisa dibaca dari SDK,
        /// jadi hanya lagu pertama (GetNextTrack) yang pasti benar.
        /// </summary>
        public List<QueueEntry> GetUpNext(int max)
        {
            var result = new List<QueueEntry>();
            var cur = _player.ServicePlayer.CurrentPlaylistItem;
            if (cur == null) { _lastQueue = result; return result; }
            var pl = cur.PlayList;
            if (pl == null) { _lastQueue = result; return result; }

            var seen = new HashSet<int> { cur.Index };

            // Lagu berikutnya menurut AIMP (memperhitungkan shuffle & antrean manual)
            try
            {
                var next = _player.ServicePlaybackQueue.GetNextTrack();
                if (next.ResultType == ActionResultType.OK && next.Result?.PlaylistItem != null)
                {
                    var it = next.Result.PlaylistItem;
                    if (!_skipped.Contains(ItemKey(it))) result.Add(MakeEntry(it));
                    seen.Add(it.Index);
                }
            }
            catch { /* tidak semua versi AIMP mendukung */ }

            int count = pl.GetItemCount();
            bool repeat = Repeat;
            for (int step = 1; step < count && result.Count < max; step++)
            {
                int idx = cur.Index + step;
                if (idx >= count)
                {
                    if (!repeat) break;
                    idx -= count;
                }
                if (seen.Contains(idx)) continue;
                var r = pl.GetItem(idx);
                if (r.ResultType != ActionResultType.OK || r.Result == null) continue;
                if (!r.Result.PlaybackSwitch) continue;   // lagu yang dimatikan tidak ikut diputar
                if (_skipped.Contains(ItemKey(r.Result))) continue;   // sudah di-✕ dari Up Next
                result.Add(MakeEntry(r.Result));
                seen.Add(idx);
            }

            _lastQueue = result;
            return result;
        }

        // ------------------------------------------------------------------ tab Playlist / Album / Folder

        /// <summary>Semua lagu di playlist yang sedang diputar, urut seperti di AIMP. current = posisi lagu yang diputar.</summary>
        public List<PlaylistTrack> GetPlaylistTracks(out int current)
        {
            var list = new List<PlaylistTrack>();
            current = -1;
            var cur = _player.ServicePlayer.CurrentPlaylistItem;
            var pl = cur?.PlayList;
            if (pl == null) return list;
            current = cur.Index;

            int count = pl.GetItemCount();
            for (int i = 0; i < count; i++)
            {
                var t = new PlaylistTrack();
                var r = pl.GetItem(i);
                var item = r.ResultType == ActionResultType.OK ? r.Result : null;
                if (item != null)
                {
                    var fi = item.FileInfo;
                    if (fi != null)
                    {
                        t.Title = fi.Title;
                        t.Artist = fi.Artist;
                        t.Album = fi.Album;
                        t.DurationMs = fi.Duration * 1000.0;
                    }
                    t.FileName = item.FileName ?? "";
                    if (string.IsNullOrWhiteSpace(t.Title))
                        t.Title = item.DisplayText ?? Path.GetFileNameWithoutExtension(t.FileName);
                    try { t.Folder = Path.GetDirectoryName(t.FileName); } catch { /* bukan path file, mis. URL radio */ }
                }
                list.Add(t);
            }
            return list;
        }

        public void PlayPlaylistIndex(int index)
        {
            var pl = _player.ServicePlayer.CurrentPlaylistItem?.PlayList;
            if (pl == null) return;
            var r = pl.GetItem(index);
            if (r.ResultType != ActionResultType.OK || r.Result == null) return;
            _skipped.Remove(ItemKey(r.Result));   // dipilih langsung -> jangan dilompati
            _player.ServicePlayer.Play(r.Result);
        }

        /// <summary>Thumbnail cover untuk file tertentu (dipakai tab Playlist, dimuat bertahap).</summary>
        public string GetCoverThumb(string fileName) => GetThumb(fileName);

        private QueueEntry MakeEntry(IAimpPlaylistItem item)
        {
            var e = new QueueEntry { Item = item };
            var fi = item.FileInfo;
            if (fi != null)
            {
                e.Title = fi.Title;
                e.Artist = fi.Artist;
                e.DurationMs = fi.Duration * 1000.0;
            }
            if (string.IsNullOrWhiteSpace(e.Title))
                e.Title = item.DisplayText ?? Path.GetFileNameWithoutExtension(item.FileName ?? "");
            e.CoverDataUrl = GetThumb(item.FileName);
            return e;
        }

        private string GetThumb(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            if (_thumbCache.TryGetValue(fileName, out var cached)) return cached;

            // Catatan: ServiceFileInfo.GetFileInfoFromFileUri di AimpSDK 5.3 selalu gagal (wrapper-nya
            // mengirim objek FileInfo null ke AIMP), jadi cover tertanam dibaca langsung dari file.
            string url = EmbeddedCover(fileName, 112);
            if (url == null) url = FolderCover(fileName, 112);

            if (_thumbCache.Count > 400) _thumbCache.Clear();
            _thumbCache[fileName] = url;
            return url;
        }

        // ------------------------------------------------------------------ util gambar

        private static readonly string[] FolderCoverNames = { "cover", "folder", "front", "album", "albumart" };
        private static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".webp" };

        private static string FolderCover(string fileName, int maxSize)
        {
            try
            {
                if (string.IsNullOrEmpty(fileName) || !File.Exists(fileName)) return null;
                var dir = Path.GetDirectoryName(fileName);
                foreach (var n in FolderCoverNames)
                    foreach (var ext in ImageExts)
                    {
                        var p = Path.Combine(dir, n + ext);
                        if (!File.Exists(p) || ext == ".webp") continue;   // GDI+ tidak bisa membaca webp
                        using (var img = Image.FromFile(p))
                            return ToDataUrl(img, maxSize);
                    }
            }
            catch { }
            return null;
        }

        private static string EmbeddedCover(string fileName, int maxSize)
        {
            try
            {
                var data = ReadEmbeddedPicture(fileName);
                if (data == null) return null;
                using (var ms = new MemoryStream(data))
                using (var img = Image.FromStream(ms))
                    return ToDataUrl(img, maxSize);
            }
            catch { return null; }
        }

        /// <summary>Gambar cover dari blok PICTURE (FLAC) atau frame APIC (ID3v2, mis. MP3).</summary>
        private static byte[] ReadEmbeddedPicture(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !File.Exists(fileName)) return null;
            // FileShare.ReadWrite: file bisa sedang dibuka AIMP (lagu yang diputar / dimuat lebih dulu)
            using (var fs = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var br = new BinaryReader(fs))
            {
                var magic = br.ReadBytes(4);
                if (magic.Length < 4) return null;
                if (magic[0] == 'f' && magic[1] == 'L' && magic[2] == 'a' && magic[3] == 'C') return FlacPicture(br);
                if (magic[0] == 'I' && magic[1] == 'D' && magic[2] == '3') return Id3Picture(br, magic[3]);
                return null;
            }
        }

        private static int BE32(BinaryReader br)
        {
            var b = br.ReadBytes(4);
            return (b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3];
        }

        private static byte[] FlacPicture(BinaryReader br)
        {
            byte[] found = null;
            bool last = false;
            while (!last)
            {
                int header = br.ReadByte();
                last = (header & 0x80) != 0;
                int type = header & 0x7F;
                var l = br.ReadBytes(3);
                int len = (l[0] << 16) | (l[1] << 8) | l[2];
                if (type != 6) { br.BaseStream.Seek(len, SeekOrigin.Current); continue; }

                int picType = BE32(br);
                br.BaseStream.Seek(BE32(br), SeekOrigin.Current);      // MIME
                br.BaseStream.Seek(BE32(br), SeekOrigin.Current);      // deskripsi
                br.BaseStream.Seek(16, SeekOrigin.Current);            // lebar, tinggi, depth, warna
                var data = br.ReadBytes(BE32(br));
                if (picType == 3) return data;                         // 3 = front cover
                if (found == null) found = data;
            }
            return found;
        }

        private static byte[] Id3Picture(BinaryReader br, int version)
        {
            if (version < 3) return null;                              // ID3v2.2 (frame "PIC") tidak didukung
            br.ReadBytes(2);                                           // revisi, flags
            var s = br.ReadBytes(4);
            int size = (s[0] << 21) | (s[1] << 14) | (s[2] << 7) | s[3];
            var tag = br.ReadBytes(size);
            byte[] found = null;
            int p = 0;
            while (p + 10 <= tag.Length && tag[p] != 0)
            {
                string id = System.Text.Encoding.ASCII.GetString(tag, p, 4);
                int fsize = version == 4
                    ? (tag[p + 4] << 21) | (tag[p + 5] << 14) | (tag[p + 6] << 7) | tag[p + 7]
                    : (tag[p + 4] << 24) | (tag[p + 5] << 16) | (tag[p + 6] << 8) | tag[p + 7];
                int start = p + 10, end = start + fsize;
                if (fsize <= 0 || end > tag.Length) break;
                if (id == "APIC")
                {
                    int enc = tag[start], i = start + 1;
                    while (i < end && tag[i] != 0) i++;                // MIME (latin1)
                    int picType = i + 1 < end ? tag[i + 1] : 0;
                    i += 2;
                    if (enc == 1 || enc == 2)                          // deskripsi UTF-16: diakhiri 00 00
                    {
                        while (i + 1 < end && !(tag[i] == 0 && tag[i + 1] == 0)) i += 2;
                        i += 2;
                    }
                    else
                    {
                        while (i < end && tag[i] != 0) i++;
                        i += 1;
                    }
                    if (i < end)
                    {
                        var data = new byte[end - i];
                        Array.Copy(tag, i, data, 0, data.Length);
                        if (picType == 3) return data;
                        if (found == null) found = data;
                    }
                }
                p = end;
            }
            return found;
        }

        private static ImageCodecInfo _jpeg;

        internal static string ToDataUrl(Image src, int maxSize)
        {
            double scale = Math.Min(1.0, (double)maxSize / Math.Max(src.Width, src.Height));
            int w = Math.Max(1, (int)Math.Round(src.Width * scale));
            int h = Math.Max(1, (int)Math.Round(src.Height * scale));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, 0, 0, w, h);
                }
                if (_jpeg == null)
                    foreach (var c in ImageCodecInfo.GetImageEncoders())
                        if (c.FormatID == ImageFormat.Jpeg.Guid) _jpeg = c;
                using (var ms = new MemoryStream())
                using (var ps = new EncoderParameters(1))
                {
                    ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                    bmp.Save(ms, _jpeg, ps);
                    return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
                }
            }
        }
    }

    /// <summary>Menerima pesan inti AIMP (ganti lagu, play/pause, dll).</summary>
    internal sealed class MessageHook : IAimpMessageHook
    {
        public Action<AimpCoreMessageType, int> Handler;

        public AimpActionResult CoreMessage(AimpCoreMessageType message, int param1, IntPtr param2)
        {
            try { Handler?.Invoke(message, param1); } catch { }
            return new AimpActionResult(ActionResultType.OK);
        }
    }
}
