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
    static readonly string[] keys = { "mute", "lock", "desk" }; static string[] last = new string[0]; static int asked; static readonly Dictionary<string, byte[]> icons = new Dictionary<string, byte[]>();
    static T On<T>(Func<T> f) { return App.UI.Invoke(f, DispatcherPriority.Background, System.Threading.CancellationToken.None, TimeSpan.FromSeconds(4)); }
    internal static string Key(string item) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(item)), 0, 8).Replace("-", "").ToLowerInvariant(); }
    internal static string Find(string key, IEnumerable<string> items) { return items.FirstOrDefault(i => Http.Same(Key(i), key)); }
    static double Part(string s) { double v; return double.TryParse((s ?? "").TrimEnd('%', ' '), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? Math.Max(0, Math.Min(100, v)) : 0; }

    // the screen's brightness, asked at most every ten seconds: Windows takes its time to answer
    static int bright = -1; static DateTime brightAt; static int Bright() { if (DateTime.UtcNow - brightAt > TimeSpan.FromSeconds(10)) { brightAt = DateTime.UtcNow; bright = Brightness.Get(); } return bright; }
    // "vol 0.4", "bright 0.7": how much, 0 to 1; the screen never goes quite dark. null: not such a one
    internal static double? Slide(string s, string what) { double v; return s.StartsWith(what + " ") && double.TryParse(s.Substring(what.Length + 1), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out v) && v <= 1 ? Math.Max(what == "bright" ? .05 : 0, v) : (double?)null; }
    // "timer 25": 1 to 180 minutes; 0: "timer off" and "timer hold"; -1: not about the timer
    internal static int Minutes(string s) { int n; return s == "timer off" || s == "timer hold" ? 0 : s.StartsWith("timer ") && int.TryParse(s.Substring(6), System.Globalization.NumberStyles.None, null, out n) && n >= 1 && n <= 180 ? n : -1; }
    public static Http.Res State()
    {
        double vol = 0; try { vol = Audio.Volume; } catch (Exception) { } int light = Bright();
        return Http.Res.Of(On(() =>
        {
            if (asked == 0) { asked = 1; Game.Sample(v => { last = v; asked = 2; }); } else Game.Sample(v => { last = v; asked = 3; }); var l = last; bool sure = asked > 2; var p = System.Windows.Forms.SystemInformation.PowerStatus; bool muted = false; try { muted = Audio.Muted; } catch (Exception) { }
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "keys", Ring.Items.Select(i => new Dictionary<string, object> { { "k", Key(i) }, { "name", Ring.Name(i) } }).ToArray() }, { "cpu", sure ? Part(l[0]) : (object)null }, { "gpu", sure ? Part(l[1]) : (object)null }, { "ram", l.Length > 3 ? Part(l[3]) : (object)null }, { "bat", Shown.HasBattery ? Math.Round(p.BatteryLifePercent * 100) : -1 }, { "charging", p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online }, { "muted", muted }, { "timer", FocusTimer.Active && FocusTimer.Mode != FocusTimer.Kind.Stopwatch ? Math.Round(FocusTimer.Left.TotalSeconds) : -1 }, { "whole", FocusTimer.Total.TotalSeconds }, { "ticks", FocusTimer.Running }, { "vol", vol }, { "bright", light < 0 ? -1 : light / 100.0 } });
        }), "application/json");
    }
    // the song's lines as they are sung, and where it is just now. had: the phone has these lines already
    internal static string Song(string title, string artist, int lines, double shift) { return Key(title + "\n" + artist + "\n" + lines + "\n" + shift.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
    public static Http.Res Words(string had)
    {
        return Http.Res.Of(On(() =>
        {
            var l = Lyrics.Lines ?? new List<Tuple<TimeSpan, string>>(); string k = Song(Media.Title, Media.Artist, l.Count, Lyrics.Shift); var d = new Dictionary<string, object> { { "k", k }, { "pos", Media.LivePosition().TotalSeconds }, { "playing", Media.HasSession && Media.Playing }, { "title", Media.Title }, { "artist", Media.Artist }, { "dur", Media.Duration.TotalSeconds } };
            if (had != k) d["lines"] = l.Take(500).Select(x => new object[] { Math.Round(x.Item1.TotalSeconds, 2), x.Item2 }).ToArray(); return new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.Serialize(d);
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
        int min = Minutes(what); if (min >= 0) { App.UI.BeginInvoke(new Action(() => { if (min > 0) FocusTimer.StartTimer(min); else if (!FocusTimer.Active) return; else if (what == "timer off") FocusTimer.Reset(); else if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); })); return new Http.Res(); }
        double? v = Slide(what, "vol"), b = Slide(what, "bright"); if (v.HasValue) { App.UI.BeginInvoke(new Action(() => { Audio.Volume = v.Value; if (Audio.Muted && v.Value > 0) Audio.Muted = false; })); return new Http.Res(); }
        if (b.HasValue) { bright = (int)Math.Round(b.Value * 100); brightAt = DateTime.UtcNow; int to = bright; System.Threading.Tasks.Task.Run(() => Brightness.Set(to)); return new Http.Res(); }
        string i = On(() => Find(what, Ring.Items)); if (i == null) return Http.Res.No(404); App.UI.BeginInvoke(new Action(() => { if (App.Tracing) App.Log("phone key: " + Ring.Name(i)); Ring.Go(i); })); return new Http.Res();
    }
}
