using System;
using System.Windows.Input;
using AIMP.SDK;
using AIMP.SDK.Actions.Objects;
using AIMP.SDK.MenuManager;
using AIMP.SDK.MenuManager.Objects;

namespace SpicyLyricsAimp
{
    /// <summary>
    /// Titik masuk plugin. AIMP memuat SpicyLyricsAimp.dll (proxy aimp_dotnet),
    /// lalu proxy itu mencari kelas turunan AimpPlugin yang punya atribut [AimpPlugin].
    /// </summary>
    [AimpPlugin("Spicy Lyrics", "rioBMO", "0.1.0",
        AimpPluginType = AimpPluginType.Addons,
        Description = "Tampilan lirik sinkron per kata ala Spicy Lyrics")]
    public class Plugin : AimpPlugin
    {
        private AimpBridge _bridge;
        private LyricsForm _form;
        private IAimpAction _action;
        private IAimpMenuItem _menuItem;

        public override void Initialize()
        {
            _bridge = new AimpBridge(Player);
            Player.ServiceMessageDispatcher.Hook(_bridge.Hook);

            // Action = perintah yang bisa diberi hotkey di Pengaturan AIMP > Hotkeys
            if (Player.Core.CreateObject<IAimpAction>().Result is IAimpAction action)
            {
                action.Id = "spicylyrics.show";
                action.Name = "Tampilkan / sembunyikan Spicy Lyrics";
                action.GroupName = "Spicy Lyrics";
                action.DefaultLocalHotKey = Player.ServiceActionManager.MakeHotkey(
                    ModifierKeys.Control | ModifierKeys.Shift, 0x4C /* VK_L */);
                action.OnExecute += (s, e) => ToggleForm();
                Player.ServiceActionManager.Register(action);
                _action = action;
            }

            // Item menu di Menu utama AIMP > (bagian fungsi player)
            if (Player.Core.CreateObject<IAimpMenuItem>().Result is IAimpMenuItem item)
            {
                item.Id = "spicylyrics.menu";
                item.Name = "Spicy Lyrics";
                if (_action != null) item.Action = _action;
                else item.OnExecute += (s, e) => ToggleForm();
                Player.ServiceMenuManager.Add(ParentMenuType.PlayerMainFunctions, item);
                _menuItem = item;
            }
        }

        private void ToggleForm()
        {
            try
            {
                if (_form == null || _form.IsDisposed)
                    _form = new LyricsForm(_bridge);

                if (_form.Visible && _form.WindowState != System.Windows.Forms.FormWindowState.Minimized)
                {
                    _form.Hide();
                    return;
                }

                if (_form.WindowState == System.Windows.Forms.FormWindowState.Minimized)
                    _form.WindowState = System.Windows.Forms.FormWindowState.Normal;
                _form.Show();
                _form.Activate();
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show("Spicy Lyrics gagal dibuka:\n" + ex, "Spicy Lyrics");
            }
        }

        public override void Dispose()
        {
            try { Player.ServiceMessageDispatcher.Unhook(_bridge.Hook); } catch { }
            try { if (_menuItem != null) Player.ServiceMenuManager.Delete(_menuItem); } catch { }
            if (_form != null && !_form.IsDisposed)
            {
                _form.AllowRealClose = true;
                _form.Close();
                _form.Dispose();
            }
            _form = null;
        }
    }
}
