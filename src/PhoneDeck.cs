using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// The phone as a board of keys: what is in your Ring, with its icons, and how hard the PC works. Only while the phone may be a remote, and only what is in the
// Ring at that moment can be started: the phone sends its name back, and it is looked up here.
static class PhoneDeck
{
    static readonly string[] keys = { "mute", "lock", "desk" }; static string[] last = new string[0]; static readonly Dictionary<string, byte[]> icons = new Dictionary<string, byte[]>();
    static T On<T>(Func<T> f) { return App.UI.Invoke(f, DispatcherPriority.Background, System.Threading.CancellationToken.None, TimeSpan.FromSeconds(4)); }
    internal static string Key(string item) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(item)), 0, 8).Replace("-", "").ToLowerInvariant(); }
    internal static string Find(string key, IEnumerable<string> items) { return items.FirstOrDefault(i => Http.Same(Key(i), key)); }
    static double Part(string s) { double v; return double.TryParse((s ?? "").TrimEnd('%', ' '), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? Math.Max(0, Math.Min(100, v)) : 0; }

    public static Http.Res State()
    {
        return Http.Res.Of(On(() =>
        {
            Game.Sample(v => last = v); var l = last; var p = System.Windows.Forms.SystemInformation.PowerStatus; bool muted = false; try { muted = Audio.Muted; } catch (Exception) { }
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "keys", Ring.Items.Select(i => new Dictionary<string, object> { { "k", Key(i) }, { "name", Ring.Name(i) } }).ToArray() }, { "cpu", l.Length > 3 ? Part(l[0]) : 0 }, { "gpu", l.Length > 3 ? Part(l[1]) : 0 }, { "ram", l.Length > 3 ? Part(l[3]) : 0 }, { "bat", Shown.HasBattery ? Math.Round(p.BatteryLifePercent * 100) : -1 }, { "charging", p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online }, { "muted", muted } });
        }), "application/json");
    }
    public static Http.Res Icon(string key)
    {
        byte[] b; lock (icons) if (icons.TryGetValue(key ?? "", out b)) return new Http.Res { Body = b, Type = "image/png" };
        b = On(() => { string i = Find(key, Ring.Items); if (i == null) return null; var g = new Grid { Width = 48, Height = 48 }; g.Children.Add(Ring.Look(i, 44)); g.Measure(new Size(48, 48)); g.Arrange(new Rect(0, 0, 48, 48)); g.UpdateLayout(); var r = new RenderTargetBitmap(144, 144, 288, 288, PixelFormats.Pbgra32); r.Render(g); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } });
        if (b == null) return Http.Res.No(404); lock (icons) { if (icons.Count > 40) icons.Clear(); icons[key] = b; } return new Http.Res { Body = b, Type = "image/png" };
    }
    public static Http.Res Press(string what)
    {
        what = (what ?? "").Trim(); if (Array.IndexOf(keys, what) >= 0) { App.UI.BeginInvoke(new Action(() => { if (what == "mute") Audio.Muted = !Audio.Muted; else if (what == "lock") SessionCmd.Lock(); else Native.PressKeys(0x5B, 0x44); })); return new Http.Res(); }
        string i = On(() => Find(what, Ring.Items)); if (i == null) return Http.Res.No(404); App.UI.BeginInvoke(new Action(() => { if (App.Tracing) App.Log("phone key: " + Ring.Name(i)); Ring.Go(i); })); return new Http.Res();
    }
}
