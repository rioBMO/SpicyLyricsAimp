using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SpicyLyricsAimp
{
    /// <summary>
    /// Jendela berisi WebView2 yang menampilkan web\index.html.
    /// Plugin -> halaman : PostWebMessageAsJson({type: ...})
    /// Halaman -> plugin : chrome.webview.postMessage({cmd: ...})
    /// </summary>
    internal sealed class LyricsForm : Form
    {
        private const string HostName = "spicylyrics.aimp";
        private const int QueueSize = 15;

        private readonly AimpBridge _aimp;
        private readonly LyricsProvider _lyrics;
        private readonly WebView2 _web;
        private readonly Timer _timer;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private readonly string _pluginDir;
        private readonly string _dataDir;
        private readonly bool _mini;

        private bool _initStarted, _pageReady;
        private bool _trackDirty = true, _stateDirty = true, _queueDirty = true;
        private string _trackKey, _queueSig;
        private int _lyricsRequest;
        private DateTime _nextQueueCheck;

        private FormBorderStyle _savedBorder;
        private Rectangle _savedBounds;
        private FormWindowState _savedState;
        private bool _fullscreen;

        /// <summary>Saat false, tombol close hanya menyembunyikan jendela.</summary>
        public bool AllowRealClose { get; set; }

        /// <summary>Tombol pop-out (PiP) di halaman ditekan: Plugin menukar jendela besar dengan jendela mini.</summary>
        public event Action PopoutRequested;

        /// <param name="mini">Jendela mini ala Picture-in-Picture: kecil, selalu di atas, hanya lirik.</param>
        public LyricsForm(AimpBridge aimp, bool mini = false)
        {
            _aimp = aimp;
            _mini = mini;
            _pluginDir = Path.GetDirectoryName(typeof(LyricsForm).Assembly.Location);
            _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpicyLyricsAimp");
            _lyrics = new LyricsProvider(Path.Combine(_dataDir, "lyrics-cache"));

            Text = "Spicy Lyrics";
            BackColor = Color.FromArgb(16, 16, 24);
            ClientSize = new Size(1280, 760);
            MinimumSize = new Size(720, 460);
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            if (mini)
            {
                // Tanpa bingkai seperti popup Spicy Lyrics: halaman sendiri yang menyediakan
                // area geser (strip atas) dan tepi pengubah ukuran, lihat perintah "drag"/"resize".
                Text = "Spicy Lyrics (Mini)";
                FormBorderStyle = FormBorderStyle.None;
                // MinimumSize harus diturunkan dulu: selama batas 720x460 jendela besar masih berlaku,
                // ClientSize yang lebih kecil dinaikkan otomatis ke 720x460.
                MinimumSize = new Size(260, 180);
                ClientSize = new Size(390, 379);   // ukuran awal popup Spicy Lyrics
                TopMost = true;
                ShowInTaskbar = false;
                var area = Screen.PrimaryScreen.WorkingArea;   // pojok kanan bawah
                StartPosition = FormStartPosition.Manual;
                Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);
            }

            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
            Controls.Add(_web);

            _timer = new Timer { Interval = 100 };
            _timer.Tick += OnTick;

            _aimp.TrackChanged += OnTrackChanged;
            _aimp.StateChanged += OnStateChanged;
        }

        private void OnTrackChanged() { _trackDirty = true; _queueDirty = true; _stateDirty = true; }
        private void OnStateChanged() { _stateDirty = true; }

        // ------------------------------------------------------------------ jendela

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;

        /// <summary>Kode hit-test Windows untuk {cmd:"resize", edge:...} dari halaman mini.</summary>
        private static readonly Dictionary<string, int> ResizeEdges = new Dictionary<string, int>
        {
            ["w"] = 10, ["e"] = 11, ["n"] = 12, ["nw"] = 13, ["ne"] = 14, ["s"] = 15, ["sw"] = 16, ["se"] = 17,
        };

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (_mini) cp.ClassStyle |= 0x20000;   // CS_DROPSHADOW: bayangan untuk jendela tanpa bingkai
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;   // title bar gelap (Windows 10 20H1+ / Windows 11)
            try { DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); } catch { }
            if (_mini)
            {
                int round = 2;   // DWMWCP_ROUND: sudut membulat di Windows 11 (diabaikan di Windows 10)
                try { DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch { }
            }
        }

        /// <summary>
        /// Mulai geser/ubah ukuran jendela tanpa bingkai, seolah pengguna menekan title bar atau tepi
        /// jendela (hitTest = HTCAPTION atau HTLEFT dst.). Dipanggil saat tombol mouse masih ditekan.
        /// </summary>
        private void BeginNonClientDrag(int hitTest)
        {
            if (!_mini) return;
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)hitTest, IntPtr.Zero);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_initStarted) return;
            _initStarted = true;
            await InitWebViewAsync();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) { _trackDirty = _stateDirty = _queueDirty = true; _queueSig = null; _timer.Start(); }
            else
            {
                _timer.Stop();
                // Ditutup saat layar penuh (tombol X jendela atau ✕ di halaman): keluar dari layar penuh
                // di jendela dan di halaman, supaya saat dibuka lagi tombol layar penuh tidak salah status.
                if (_fullscreen)
                {
                    SetFullscreen(false);
                    try { _web.CoreWebView2?.ExecuteScriptAsync("document.fullscreenElement && document.exitFullscreen()"); } catch { }
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowRealClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;   // sembunyikan saja supaya WebView tidak perlu dimuat ulang
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _aimp.TrackChanged -= OnTrackChanged;
                _aimp.StateChanged -= OnStateChanged;
                _timer.Dispose();
                _web.Dispose();
            }
            base.Dispose(disposing);
        }

        private void SetFullscreen(bool on)
        {
            if (on == _fullscreen) return;
            _fullscreen = on;
            if (on)
            {
                _savedBorder = FormBorderStyle;
                _savedState = WindowState;
                _savedBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                FormBorderStyle = _savedBorder;
                Bounds = _savedBounds;
                WindowState = _savedState;
            }
        }

        // ------------------------------------------------------------------ WebView2

        private async Task InitWebViewAsync()
        {
            try
            {
                // WebView2Loader.dll (native) ada di subfolder native\, bukan di folder utama plugin,
                // karena loader AIMP .NET gagal kalau menemukan DLL non-.NET di folder utama.
                try { CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(_pluginDir, "native")); } catch { /* sudah di-set / tidak perlu */ }

                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(_dataDir, "WebView2"));
                await _web.EnsureCoreWebView2Async(env);

                var core = _web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.AreDevToolsEnabled = true;   // F12 untuk debug tampilan
                core.SetVirtualHostNameToFolderMapping(HostName, Path.Combine(_pluginDir, "web"), CoreWebView2HostResourceAccessKind.Allow);
                core.WebMessageReceived += OnWebMessage;
                core.ContainsFullScreenElementChanged += (s, e) => SetFullscreen(core.ContainsFullScreenElement);
                core.Navigate("https://" + HostName + "/index.html" + (_mini ? "?mini=1" : ""));
            }
            catch (WebView2RuntimeNotFoundException)
            {
                ShowError("Microsoft Edge WebView2 Runtime is not installed.\n\nDownload the \"Evergreen Bootstrapper\" from:\nhttps://developer.microsoft.com/microsoft-edge/webview2/");
            }
            catch (Exception ex)
            {
                ShowError("Failed to load WebView2:\n" + ex.Message);
            }
        }

        private void ShowError(string msg)
        {
            Controls.Clear();
            Controls.Add(new Label
            {
                Text = msg,
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12f),
                TextAlign = ContentAlignment.MiddleCenter,
            });
        }

        private void Post(object message)
        {
            try { _web.CoreWebView2?.PostWebMessageAsJson(_json.Serialize(message)); }
            catch { /* WebView sedang ditutup */ }
        }

        // ------------------------------------------------------------------ perintah dari halaman

        private void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> msg;
            try { msg = _json.DeserializeObject(e.WebMessageAsJson) as Dictionary<string, object>; }
            catch { return; }
            if (msg == null || !(msg.TryGetValue("cmd", out var c) && c is string cmd)) return;

            try
            {
                switch (cmd)
                {
                    case "ready":
                        _pageReady = true;
                        _trackKey = null; _queueSig = null;
                        _trackDirty = _stateDirty = _queueDirty = true;
                        _timer.Start();
                        break;
                    case "toggle": _aimp.TogglePlay(); break;
                    case "next": _aimp.Next(); break;
                    case "prev": _aimp.Prev(); break;
                    case "seek": _aimp.SeekMs(Num(msg, "ms")); SendPosition(); break;
                    case "volume":
                        _aimp.Volume = (float)Num(msg, "value");
                        if (_aimp.Muted) _aimp.Muted = false;   // geser volume = unmute, seperti Spotify
                        _stateDirty = true;
                        break;
                    case "mute": _aimp.Muted = !_aimp.Muted; _stateDirty = true; break;
                    case "like": _aimp.Liked = !_aimp.Liked; _stateDirty = true; break;
                    case "shuffle": _aimp.Shuffle = !_aimp.Shuffle; _stateDirty = _queueDirty = true; break;
                    case "repeat": _aimp.Repeat = !_aimp.Repeat; _stateDirty = _queueDirty = true; break;
                    case "playIndex": _aimp.PlayQueueIndex((int)Num(msg, "index")); break;
                    case "removeIndex": _aimp.SkipQueueIndex((int)Num(msg, "index")); _queueSig = null; _queueDirty = true; break;
                    case "getPlaylist": SendPlaylist(); break;
                    case "playTrack": _aimp.PlayPlaylistIndex((int)Num(msg, "index")); break;
                    case "covers": SendCovers(msg); break;
                    case "close": Hide(); break;
                    case "popout": PopoutRequested?.Invoke(); break;
                    case "drag": BeginNonClientDrag(2 /* HTCAPTION */); break;
                    case "resize":
                        if (msg.TryGetValue("edge", out var edge) && edge is string s && ResizeEdges.TryGetValue(s, out int ht))
                            BeginNonClientDrag(ht);
                        break;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("SpicyLyrics cmd error: " + ex);
            }
        }

        private static double Num(Dictionary<string, object> m, string key)
        {
            try { return m.TryGetValue(key, out var v) && v != null ? Convert.ToDouble(v) : 0; }
            catch { return 0; }
        }

        // ------------------------------------------------------------------ loop sinkronisasi (thread utama)

        private void OnTick(object sender, EventArgs e)
        {
            if (!_pageReady || !Visible) return;
            try
            {
                if (_trackDirty) { _trackDirty = false; SendTrack(); }
                if (_stateDirty) { _stateDirty = false; SendState(); }
                SendPosition();

                if (_queueDirty || DateTime.UtcNow >= _nextQueueCheck)
                {
                    _nextQueueCheck = DateTime.UtcNow.AddSeconds(2);
                    var sig = _aimp.GetQueueSignature();
                    if (_queueDirty || sig != _queueSig)
                    {
                        _queueDirty = false;
                        _queueSig = sig;
                        SendQueue();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("SpicyLyrics tick error: " + ex);
            }
        }

        private void SendPosition()
        {
            Post(new { type = "position", ms = _aimp.PositionMs, playing = _aimp.IsPlaying, duration = _aimp.DurationMs });
        }

        private void SendState()
        {
            Post(new { type = "state", liked = _aimp.Liked, shuffle = _aimp.Shuffle, repeat = _aimp.Repeat, volume = _aimp.Volume, muted = _aimp.Muted });
        }

        private void SendQueue()
        {
            var items = _aimp.GetUpNext(QueueSize).Select(q => new
            {
                title = q.Title ?? "",
                artist = q.Artist ?? "",
                duration = q.DurationMs,
                cover = q.CoverDataUrl,
            }).ToList();
            Post(new { type = "queue", source = _aimp.GetPlaylistName(), items });
        }

        /// <summary>Tab Playlist: semua lagu di playlist yang diputar. Cover tidak ikut (dimuat bertahap lewat "covers").</summary>
        private void SendPlaylist()
        {
            var tracks = _aimp.GetPlaylistTracks(out int current);
            var items = tracks.Select(t => new
            {
                title = t.Title ?? "",
                artist = t.Artist ?? "",
                album = t.Album ?? "",
                folder = t.Folder ?? "",
                file = t.FileName ?? "",
                duration = t.DurationMs,
            }).ToList();
            Post(new { type = "playlist", source = _aimp.GetPlaylistName(), current, items });
        }

        /// <summary>Halaman meminta cover untuk baris yang sedang terlihat: {cmd:"covers", files:[...]}.</summary>
        private void SendCovers(Dictionary<string, object> msg)
        {
            if (!msg.TryGetValue("files", out var v) || !(v is System.Collections.IEnumerable files)) return;
            var items = files.OfType<string>().Distinct().Take(40)
                .Select(f => new { file = f, cover = _aimp.GetCoverThumb(f) })
                .ToList();
            Post(new { type = "covers", items });
        }

        private void SendTrack()
        {
            var t = _aimp.GetCurrentTrack();
            if (t == null)
            {
                _trackKey = null;
                Post(new { type = "track", title = "No song playing", artist = "", album = "", cover = (string)null, duration = 0 });
                Post(new { type = "lyrics", text = "", format = "text" });
                return;
            }

            Post(new { type = "track", title = t.Title ?? "", artist = t.Artist ?? "", album = t.Album ?? "", cover = t.CoverDataUrl, duration = t.DurationMs });

            // EventPlayingFileInfo juga muncul saat tag diperbarui -> jangan muat ulang lirik kalau lagunya sama
            if (t.Key == _trackKey) return;
            _trackKey = t.Key;
            _ = LoadLyricsAsync(t);
        }

        private async Task LoadLyricsAsync(TrackInfo t)
        {
            int request = ++_lyricsRequest;

            var local = _lyrics.FindLocal(t);
            if (local != null) { PostLyrics(local); return; }

            Post(new { type = "lyrics", loading = true });
            var online = await _lyrics.FindOnlineAsync(t);   // lanjut di thread UI (WinForms SynchronizationContext)
            if (request != _lyricsRequest) return;           // lagu sudah ganti lagi

            if (online != null) PostLyrics(online);
            else Post(new { type = "lyrics", text = "", format = "text" });
        }

        private void PostLyrics(LyricsResult r)
        {
            if (r.Instrumental) Post(new { type = "lyrics", instrumental = true, source = r.Source });
            else Post(new { type = "lyrics", text = r.Text, format = r.Format, source = r.Source });
        }
    }
}
