using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SpicyLyricsAimp
{
    internal sealed class LyricsResult
    {
        public string Text;
        public string Format;        // "ttml" | "lrc" | "text"
        public string Source;        // "file" | "tag" | "lrclib"
        public bool Instrumental;
    }

    /// <summary>
    /// Urutan pencarian lirik:
    ///   1. File di samping lagu: NamaLagu.ttml / .elrc / .lrc  (timing per kata tetap utuh)
    ///   2. Lirik yang tertanam di tag file (USLT / LYRICS)
    ///   3. lrclib.net (gratis, sinkron per baris) + cache lokal
    /// </summary>
    internal sealed class LyricsProvider
    {
        // lrclib minta klien mengidentifikasi diri (nama, versi, link proyek).
        private const string UserAgent = "SpicyLyricsAimp/0.1 (AIMP plugin; https://github.com/rioBMO/SpicyLyricsAimp)";
        private static readonly HttpClient Http = CreateHttp();
        private static readonly string[] SidecarExts = { ".ttml", ".elrc", ".lrc" };

        private readonly string _cacheDir;
        public bool OnlineEnabled { get; set; } = true;

        public LyricsProvider(string cacheDir)
        {
            _cacheDir = cacheDir;
            try { Directory.CreateDirectory(_cacheDir); } catch { }
        }

        private static HttpClient CreateHttp()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
            return http;
        }

        // ------------------------------------------------------------------ lokal

        public LyricsResult FindLocal(TrackInfo t)
        {
            try
            {
                if (!string.IsNullOrEmpty(t.FileName) && File.Exists(t.FileName))
                {
                    var dir = Path.GetDirectoryName(t.FileName);
                    var baseName = Path.GetFileNameWithoutExtension(t.FileName);
                    var names = new List<string> { baseName };
                    if (!string.IsNullOrWhiteSpace(t.Artist) && !string.IsNullOrWhiteSpace(t.Title))
                        names.Add(SafeName(t.Artist + " - " + t.Title));

                    foreach (var name in names)
                        foreach (var ext in SidecarExts)
                        {
                            var r = ReadSidecar(Path.Combine(dir, name + ext));
                            if (r != null) return r;
                        }

                    // Nama tidak persis sama (mis. "Judul - Artis.lrc" untuk "Artis - Judul.flac")
                    var fuzzy = FindSidecarFuzzy(dir, t);
                    if (fuzzy != null)
                    {
                        var r = ReadSidecar(fuzzy);
                        if (r != null) return r;
                    }
                }
            }
            catch { }

            if (!string.IsNullOrWhiteSpace(t.EmbeddedLyrics))
                return new LyricsResult { Text = t.EmbeddedLyrics, Format = DetectFormat(t.EmbeddedLyrics), Source = "tag" };

            var cached = ReadCache(t);
            return cached;
        }

        private static LyricsResult ReadSidecar(string path)
        {
            if (!File.Exists(path)) return null;
            var text = File.ReadAllText(path, Encoding.UTF8);  // BOM tetap dideteksi otomatis
            if (string.IsNullOrWhiteSpace(text)) return null;
            var isTtml = string.Equals(Path.GetExtension(path), ".ttml", StringComparison.OrdinalIgnoreCase);
            return new LyricsResult { Text = text, Format = isTtml ? "ttml" : DetectFormat(text), Source = "file" };
        }

        /// <summary>
        /// Cari file lirik di folder lagu yang namanya memuat judul + artis dalam urutan apa pun.
        /// Nama file dipecah per " - "; salah satu bagian harus sama dengan judul (huruf besar/kecil,
        /// tanda baca, apostrof, dan teks dalam kurung diabaikan), dan bagian lain harus memuat artis utama.
        /// Contoh: "Out of Touch - Daryl Hall &amp; John Oates.lrc" cocok untuk
        /// "Daryl Hall &amp; John Oates - Out Of Touch (Remastered).flac".
        /// </summary>
        private static string FindSidecarFuzzy(string dir, TrackInfo t)
        {
            // Pasangan (judul, artis): dari tag, lalu dari nama file audio "A - B" (dua arah)
            var pairs = new List<KeyValuePair<string, string>>();
            if (!string.IsNullOrWhiteSpace(t.Title) && !string.IsNullOrWhiteSpace(t.Artist))
                pairs.Add(new KeyValuePair<string, string>(t.Title, t.Artist));
            var audioParts = SplitDash(Path.GetFileNameWithoutExtension(t.FileName));
            if (audioParts.Length == 2)
            {
                pairs.Add(new KeyValuePair<string, string>(audioParts[1], audioParts[0]));
                pairs.Add(new KeyValuePair<string, string>(audioParts[0], audioParts[1]));
            }
            if (pairs.Count == 0) return null;

            string best = null;
            int bestScore = int.MaxValue;
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                int extIdx = Array.FindIndex(SidecarExts, e => string.Equals(e, Path.GetExtension(file), StringComparison.OrdinalIgnoreCase));
                if (extIdx < 0) continue;
                var segs = SplitDash(Path.GetFileNameWithoutExtension(file));

                foreach (var pair in pairs)
                {
                    string titleLoose = Norm(pair.Key, true), titleFull = Norm(pair.Key, false);
                    string artist = Norm(PrimaryArtist(pair.Value), false);
                    if (titleLoose.Length == 0 || artist.Length == 0) continue;

                    for (int i = 0; i < segs.Length; i++)
                    {
                        if (Norm(segs[i], true) != titleLoose) continue;
                        bool artistOk = segs.Where((s, j) => j != i).Any(s => Norm(s, false).Contains(artist));
                        if (!artistOk) continue;
                        // Judul yang sama persis (termasuk teks dalam kurung) diutamakan, lalu .ttml > .elrc > .lrc
                        int score = (Norm(segs[i], false) == titleFull ? 0 : 10) + extIdx;
                        if (score < bestScore) { bestScore = score; best = file; }
                    }
                }
            }
            return best;
        }

        private static string[] SplitDash(string s)
            => (s ?? "").Split(new[] { " - " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();

        /// <summary>Huruf kecil, hanya huruf/angka. loose = buang juga teks dalam (...) / [...].</summary>
        private static string Norm(string s, bool loose)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (loose) s = Regex.Replace(s, @"\([^)]*\)|\[[^\]]*\]", " ");
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>"Jamie Miller, salem ilese" -> "Jamie Miller"; "A feat. B" -> "A".</summary>
        private static string PrimaryArtist(string a)
            => Regex.Split(a ?? "", @"\s*(?:,|;|/|\bfeat\.?|\bft\.?|\bfeaturing\b)\s*", RegexOptions.IgnoreCase)[0];

        private static string DetectFormat(string text)
        {
            var s = text.TrimStart();
            if (s.StartsWith("<?xml") || s.Contains("<tt ") || s.Contains("<tt>")) return "ttml";
            if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^\s*\[\d+:\d+", System.Text.RegularExpressions.RegexOptions.Multiline)) return "lrc";
            return "text";
        }

        // ------------------------------------------------------------------ cache

        private string CachePath(TrackInfo t, string ext)
        {
            var key = SafeName(((t.Artist ?? "") + " - " + (t.Title ?? "")).Trim());
            if (key.Length > 150) key = key.Substring(0, 150);
            return Path.Combine(_cacheDir, key + ext);
        }

        private LyricsResult ReadCache(TrackInfo t)
        {
            try
            {
                var p = CachePath(t, ".lrc");
                if (File.Exists(p))
                {
                    var text = File.ReadAllText(p, Encoding.UTF8);
                    if (text == "[instrumental]") return new LyricsResult { Instrumental = true, Source = "lrclib" };
                    return new LyricsResult { Text = text, Format = DetectFormat(text), Source = "lrclib" };
                }
            }
            catch { }
            return null;
        }

        /// <summary>True kalau lagu ini baru saja dicari online dan tidak ketemu (hindari spam request).</summary>
        private bool RecentlyMissed(TrackInfo t)
        {
            try
            {
                var p = CachePath(t, ".none");
                return File.Exists(p) && DateTime.UtcNow - File.GetLastWriteTimeUtc(p) < TimeSpan.FromDays(3);
            }
            catch { return false; }
        }

        private void WriteCache(TrackInfo t, string ext, string text)
        {
            try { File.WriteAllText(CachePath(t, ext), text, new UTF8Encoding(false)); } catch { }
        }

        // ------------------------------------------------------------------ lrclib.net

        public async Task<LyricsResult> FindOnlineAsync(TrackInfo t)
        {
            if (!OnlineEnabled || string.IsNullOrWhiteSpace(t.Title) || string.IsNullOrWhiteSpace(t.Artist)) return null;
            if (RecentlyMissed(t)) return null;

            try
            {
                int dur = (int)Math.Round(t.DurationMs / 1000.0);
                var url = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(t.Title)
                        + "&artist_name=" + Uri.EscapeDataString(t.Artist)
                        + (string.IsNullOrWhiteSpace(t.Album) ? "" : "&album_name=" + Uri.EscapeDataString(t.Album))
                        + (dur >= 1 && dur <= 3600 ? "&duration=" + dur : "");

                var record = await GetJsonAsync(url).ConfigureAwait(true) as Dictionary<string, object>;

                if (record == null)
                {
                    // Tidak ketemu persis -> cari, lalu pilih yang durasinya paling dekat
                    var search = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(t.Title)
                               + "&artist_name=" + Uri.EscapeDataString(t.Artist);
                    // JavaScriptSerializer mengembalikan array JSON sebagai object[]
                    // Utamakan lirik sinkron; kalau tidak ada, lirik biasa / instrumental tetap dipakai.
                    if (await GetJsonAsync(search).ConfigureAwait(true) is IList list)
                    {
                        record = list.OfType<Dictionary<string, object>>()
                            .Where(r => HasText(r, "syncedLyrics") || HasText(r, "plainLyrics") || IsInstrumental(r))
                            .Where(r => dur <= 0 || Math.Abs(ToDouble(r, "duration") - dur) <= 5)
                            .OrderByDescending(r => HasText(r, "syncedLyrics"))
                            .ThenBy(r => Math.Abs(ToDouble(r, "duration") - dur))
                            .FirstOrDefault();
                    }
                }

                if (record == null) { WriteCache(t, ".none", ""); return null; }

                if (IsInstrumental(record))
                {
                    WriteCache(t, ".lrc", "[instrumental]");
                    return new LyricsResult { Instrumental = true, Source = "lrclib" };
                }

                var synced = record.TryGetValue("syncedLyrics", out var sv) ? sv as string : null;
                var plain = record.TryGetValue("plainLyrics", out var pv) ? pv as string : null;
                var text = !string.IsNullOrWhiteSpace(synced) ? synced : plain;
                if (string.IsNullOrWhiteSpace(text)) { WriteCache(t, ".none", ""); return null; }

                WriteCache(t, ".lrc", text);
                return new LyricsResult { Text = text, Format = DetectFormat(text), Source = "lrclib" };
            }
            catch
            {
                return null;   // offline / timeout / rate limit -> coba lagi lain kali
            }
        }

        private static async Task<object> GetJsonAsync(string url)
        {
            using (var resp = await Http.GetAsync(url).ConfigureAwait(true))
            {
                if (resp.StatusCode == HttpStatusCode.NotFound) return null;
                if (!resp.IsSuccessStatusCode) throw new HttpRequestException(((int)resp.StatusCode).ToString());
                var json = await resp.Content.ReadAsStringAsync().ConfigureAwait(true);
                return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json);
            }
        }

        private static bool HasText(Dictionary<string, object> r, string key)
            => r.TryGetValue(key, out var v) && v is string s && !string.IsNullOrWhiteSpace(s);

        private static bool IsInstrumental(Dictionary<string, object> r)
            => r.TryGetValue("instrumental", out var v) && v is bool b && b;

        private static double ToDouble(Dictionary<string, object> r, string key)
        {
            try { return r.TryGetValue(key, out var v) && v != null ? Convert.ToDouble(v) : 0; }
            catch { return 0; }
        }

        private static string SafeName(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
