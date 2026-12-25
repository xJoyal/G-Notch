using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// The living scenes behind Standby's clock: lively\scene.html in a window of its own, right under the clock's.
class Backdrop : Form
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    CoreWebView2Controller view; bool gone, santa; public static bool Showing;   // Showing: the sound is listened to for it
    Backdrop() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(5, 5, 7); Bounds = Scr.Px; }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } }   // never active, no Alt+Tab

    static readonly string[] Night = { "lanterns", "aurora", "sea", "city", "train", "space", "forest", "pond", "drive", "earth", "room", "fuji" };
    public static bool Wanted { get { return Settings.Bool("standby.scene", true) && SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline && !Osd.Saver; } }
    // the scene you chose stays; otherwise the one of this hour comes first and others take turns
    internal static string[] Turns(string chosen, string first, int hour) { if (chosen.Length > 0 && chosen != "auto" && chosen != "photo") return new[] { chosen }; return new[] { first }.Concat(hour >= 6 && hour < 18 ? new[] { "sky", "fuji", "pond", "room" } : Night).Distinct().ToArray(); }

    // under: the clock's window. ready: called once the scene is there; never when this PC can't show it, and Standby stays black
    public static Backdrop Open(IntPtr under, string stays, Action ready, bool santa = false) { var b = new Backdrop { santa = santa }; Showing = true; b.Load_(under, stays, ready); return b; }   // stays: only this scene; null: they take turns
    async void Load_(IntPtr under, string stays, Action ready)
    {
        try
        {
            // a folder of its own: the desktop's web engine refuses to be shared (0x8007139F). It closes with Standby. And it must draw although the clock's see-through window covers it
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.DataDir, "webview-scene"), new CoreWebView2EnvironmentOptions(Desk.Flags.Replace("--disable-features=", "--disable-features=CalculateNativeWinOcclusion,"))); if (gone) return;
            var v = await env.CreateCoreWebView2ControllerAsync(Handle); if (gone) { v.Close(); return; }
            view = v; v.DefaultBackgroundColor = BackColor; v.Bounds = new Rectangle(Point.Empty, Size);
            var c = v.CoreWebView2; c.Settings.AreDevToolsEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsStatusBarEnabled = c.Settings.AreHostObjectsAllowed = false;
            string page = new Uri(Path.Combine(Wallpaper.Live, "scene.html")).AbsoluteUri;   // ours only: nothing may take it anywhere else
            c.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(page, StringComparison.OrdinalIgnoreCase)) e.Cancel = true; }; c.NewWindowRequested += (s, e) => e.Handled = true;
            c.ProcessFailed += (s, e) => App.Log("standby scene: " + e.ProcessFailedKind);
            var done = new TaskCompletionSource<bool>(); c.NavigationCompleted += (s, e) => done.TrySetResult(e.IsSuccess);
            c.SetVirtualHostNameToFolderMapping("desk.g-notch", Wallpaper.Live, CoreWebView2HostResourceAccessKind.Allow);   // so a scene may read its picture
            c.Navigate(page + "#" + (stays ?? string.Join(",", Turns(Scene.Chosen, Scene.ByItself(Weather.Code, DateTime.Now), DateTime.Now.Hour))) + (double.IsNaN(Weather.Lat) ? "@" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "@{0:0.0},{1:0.0}", Weather.Lat, Weather.Lon)) + (santa ? "@1" : "@") + "@" + (Beat.Url.Length > 0 ? Beat.Url.Substring("http://127.0.0.1:".Length) : "") + "@" + Weather.Code);
            bool there = await done.Task; if (!there) App.Log("standby scene: the page did not open"); if (!there || gone) return;
            Show(); SetWindowPos(Handle, under, 0, 0, 0, 0, 0x13); v.IsVisible = false; v.IsVisible = true; ready(); if ((stays ?? Scene.Chosen) == "earth") { string js = await Station.Script(); if (js != null && !gone) await c.ExecuteScriptAsync(js); }   // right below the clock, which is above every other window
        }
        catch (Exception e) { App.Log("standby scene: " + e.Message); }
    }
    public void End() { if (gone) return; gone = true; Showing = false; if (view != null) try { view.Close(); } catch (Exception) { } Dispose(); }
}
