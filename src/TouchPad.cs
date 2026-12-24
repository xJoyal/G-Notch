using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Hold one key and the touchpad is a control pad: its edges turn volume and brightness and move through a film, four buttons lie along the top,
// and a drawn circle does what you chose. Let go, and it is a touchpad again. The fingers are only read while the key is down, and the cursor stands still meanwhile.
static class PadControl
{
    // ---- what it does ----
    public static readonly string[] Slides = { "volume", "brightness", "scrub", "" }, SlideNames = { "Volume", "Brightness", "Move through the video", "Nothing" };
    public static readonly int[] Keys = { 0xA3, 0xA1 }; public static readonly string[] KeyNames = { "Right Ctrl", "Right Shift" };
    static MyKeys.Panel A(string id, string g, string n, Action a) { return new MyKeys.Panel { Id = id, Glyph = g, Name = n, Open = a }; }
    static readonly MyKeys.Panel[] own = { A("", "\uE711", "Nothing", () => { }), A("shot", "\uE722", "Screenshot", () => System.Diagnostics.Process.Start("ms-screenclip:")), A("dark", "\uE708", "Dark mode", () => DarkMode.On = !DarkMode.On), A("mute", "\uE74F", "Mute", () => { Audio.Muted = !Audio.Muted; Osd.Show(Audio.Muted ? "\uE74F" : "\uE767", Audio.Muted ? "Muted" : "Sound on", Audio.Muted ? 0 : Audio.Volume); }), A("play", "\uE768", "Play or pause", Media.PlayPause), A("next", "\uE893", "Next song", Media.Next), A("lock", "\uE72E", "Lock the PC", SessionCmd.Lock) };
    public static IEnumerable<MyKeys.Panel> Acts { get { return own.Concat(MyKeys.Panels); } }
    public static MyKeys.Panel Act(string id) { return Acts.FirstOrDefault(a => a.Id == id) ?? own[0]; }
    public static string Slide(string edge) { string s = Settings.Get("pad." + edge, edge == "left" ? "brightness" : edge == "right" ? "volume" : "scrub"); return Slides.Contains(s) ? s : ""; }
    public static string[] Top { get { var p = Settings.Get("pad.top", "shot,dark,play,mute").Split(','); return Enumerable.Range(0, 4).Select(i => i < p.Length ? Act(p[i]).Id : "").ToArray(); } }
    public static string Circle { get { return Act(Settings.Get("pad.circle", "standby")).Id; } }

    public static string Tick { get { return Act(Settings.Get("pad.tick", "play")).Id; } }

    // ---- where a finger is, and what it means. All from 0 to 1: x to the right, y down ----
    internal const double Side = .13, Rim = .19;
    internal static string Zone(double x, double y) { return y < Rim && x > .04 && x < .96 ? "top" : x < Side ? "left" : x > 1 - Side ? "right" : y > 1 - Rim ? "bottom" : "middle"; }
    // a drawn circle: it goes round once, comes back to its start and is about as wide as high
    internal static bool Round(IList<Point> p)
    {
        if (p.Count < 12) return false; double x0 = p.Min(q => q.X), x1 = p.Max(q => q.X), y0 = p.Min(q => q.Y), y1 = p.Max(q => q.Y), w = x1 - x0, h = y1 - y0; if (Math.Min(w, h) < .10 || w / h > 2.2 || h / w > 2.2 || (p[0] - p[p.Count - 1]).Length > .45 * Math.Max(w, h)) return false;
        var c = new Point((x0 + x1) / 2, (y0 + y1) / 2); double turn = 0, was = Math.Atan2(p[0].Y - c.Y, p[0].X - c.X); foreach (var q in p.Skip(1)) { double a = Math.Atan2(q.Y - c.Y, q.X - c.X), d = a - was; while (d > Math.PI) d -= 2 * Math.PI; while (d < -Math.PI) d += 2 * Math.PI; turn += d; was = a; } return Math.Abs(turn) > 5.0 && Math.Abs(turn) < 8.5;
    }

    // a drawn tick: down to the right, then up again further than it came, in one go
    internal static bool Ticked(IList<Point> p)
    {
        if (p.Count < 8 || Round(p)) return false; int low = 0; for (int i = 1; i < p.Count; i++) if (p[i].Y > p[low].Y) low = i; var a = p[0]; var z = p[p.Count - 1]; var m = p[low]; if (low < p.Count * .1 || low > p.Count * .85) return false;
        return m.Y - a.Y > .08 && m.Y - z.Y > .16 && m.Y - z.Y > (m.Y - a.Y) * .9 && m.X > a.X + .02 && z.X > m.X + .06 && p.Skip(low).Zip(p.Skip(low + 1), (q, r) => r.Y - q.Y).All(d => d < .03);
    }

    // ---- the key ----
    static volatile bool on, held; static volatile int key = 0xA3; static bool there;
    public static bool Can { get { return there; } }
    public static void Start() { there = Fingers.Found; Sync(); Settings.Changed += Sync; }
    static void Sync() { on = there && Settings.Enabled && Settings.Bool("pad.on", false); int k = (int)Settings.Num("pad.key", 0xA3); key = Keys.Contains(k) ? k : 0xA3; if (!on && held) { held = false; End(); } }
    // from the keyboard hook, for every key: nothing is held back
    public static void Key(int vk, bool press)
    {
        if (!on) return; if (vk == key) { if (press == held) return; held = press; App.UI.BeginInvoke(new Action(press ? (Action)Begin : End)); } else if (press && held && vk != 0xE8) { held = false; App.UI.BeginInvoke(new Action(End)); }   // another key with it: an ordinary shortcut
    }

    static Fingers fingers; static PadGlow glow; static string zone; static Point first, last; static DateTime down; static double start, moved; static readonly List<Point> path = new List<Point>(); static TimeSpan song; static DateTime sent; static double bright = -1; static int asked; static bool lit;
    static void Begin() { if (fingers != null || Native.ForegroundIsFullscreen() && !Settings.Bool("pad.games", false)) return; zone = null; bright = -1; try { fingers = new Fingers(Touch, Lift); } catch (Exception e) { App.Log("touchpad: " + e.Message); return; } Still(true); glow = new PadGlow(fingers.Shape); glow.Show(); }
    static void End() { Still(false); if (fingers != null) { if (zone != null) Lift(); fingers.Dispose(); fingers = null; } if (glow != null) { glow.Go(); glow = null; } }

    static void Touch(double x, double y)
    {
        var p = new Point(x, y); if (zone == null) { zone = Zone(x, y); first = p; down = DateTime.UtcNow; moved = 0; path.Clear(); string s = Of(zone); if (s == "volume") start = Audio.Volume; else if (s == "brightness") { start = bright >= 0 ? bright : .5; if (bright < 0) { int my = ++asked; System.Threading.Tasks.Task.Run(() => { double b = Brightness.Get() / 100.0; App.UI.BeginInvoke(new Action(() => { if (my == asked && b >= 0) { bright = start = b; first = last; } })); }); } } else if (s == "scrub") { song = Media.LivePosition(); lit = Media.HasSession; if (!lit) Osd.Show("\uE783", "Nothing is playing", -1); } }
        last = p; moved = Math.Max(moved, (p - first).Length); if (zone == "middle" && path.Count < 600) path.Add(p); Slide_(p); if (glow != null) glow.At(zone, p, path);
    }
    static string Of(string z) { return z == "left" || z == "right" || z == "bottom" ? Slide(z) : null; }
    static void Slide_(Point p)
    {
        string s = Of(zone); if (string.IsNullOrEmpty(s) || moved < .02) return; bool flat = zone == "bottom"; double by = flat ? (p.X - first.X) / .8 : (first.Y - p.Y) / .75, to = Math.Max(0, Math.Min(1, start + by));
        if (s == "volume") { if (Audio.Muted && by > 0) Audio.Muted = false; Audio.Volume = to; Osd.Show("\uE767", "Volume", to); }
        else if (s == "brightness") { if (bright < 0) return; bright = to; Osd.Show("\uE706", "Brightness", to); if ((DateTime.UtcNow - sent).TotalMilliseconds > 60) { sent = DateTime.UtcNow; int v = (int)Math.Round(to * 100); System.Threading.Tasks.Task.Run(() => Brightness.Set(v)); } }
        else if (s == "scrub" && lit) { var at = song + TimeSpan.FromSeconds(by * 90); if (at < TimeSpan.Zero) at = TimeSpan.Zero; if (Media.Duration > TimeSpan.Zero && at > Media.Duration) at = Media.Duration; double part = Media.Duration > TimeSpan.Zero ? at.TotalSeconds / Media.Duration.TotalSeconds : -1; Osd.Show("\uE916", (by < 0 ? "\u2212" : "+") + Math.Abs(by * 90).ToString("0") + " s", part); if ((DateTime.UtcNow - sent).TotalMilliseconds > 180) { sent = DateTime.UtcNow; Media.Seek(at); } }
    }
    static void Lift()
    {
        string z = zone, s = Of(zone); zone = null; if (glow != null) glow.At(null, last, null); if (z == null) return;
        if (s == "brightness" && bright >= 0 && moved >= .02) { int v = (int)Math.Round(bright * 100); System.Threading.Tasks.Task.Run(() => Brightness.Set(v)); } if (s == "scrub" && lit && moved >= .02) Media.Seek(song + TimeSpan.FromSeconds((last.X - first.X) / .8 * 90));
        if (z == "top" && moved < .09 && (DateTime.UtcNow - down).TotalSeconds < .8) { int i = Math.Max(0, Math.Min(3, (int)((first.X - .04) / .92 * 4))); if (glow != null) glow.Press(i); Run(Top[i]); }
        else if (z == "middle" && Round(path)) { if (glow != null) glow.Press(4); Run(Circle); }
        else if (z == "middle" && Ticked(path)) { if (glow != null) glow.Press(5); Run(Tick); }
    }
    static void Run(string id) { try { Act(id).Open(); } catch (Exception e) { App.Log("touchpad " + id + ": " + e.Message); } }
    internal static void Try(string what) { var n = what.Split(' '); if (n[0] == "begin") { zone = null; glow = new PadGlow(1.62); glow.Show(); bright = -1; } else if (n[0] == "end") End(); else if (n[0] == "up") Lift(); else Touch(double.Parse(n[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(n[1], System.Globalization.CultureInfo.InvariantCulture)); }   // for tests, without a finger

    // ---- the settings: a picture of the touchpad, click a part of it to choose what it does ----
    public static void Card(StackPanel p)
    {
        p.Children.Add(global::Set.Head("Touchpad control")); var c = global::Set.Card(p); if (!there && (there = Fingers.Found)) Sync();   // one that was plugged in since
        if (!there) { global::Set.Row(c, "Needs a precision touchpad", "This PC has none that Windows can read finger by finger.", null); return; }
        global::Set.SwitchRow(c, "Hold a key and use the touchpad's edges", "Slide along an edge for volume, brightness or the video, tap the buttons along the top, or draw a circle or a tick. Let go of the key and it is an ordinary touchpad again.", "pad.on", Settings.Bool("pad.on", false));
        global::Set.Row(c, "The key to hold", "It still works in shortcuts with other keys.", global::Set.Choice(KeyNames, Math.Max(0, Array.IndexOf(Keys, (int)Settings.Num("pad.key", 0xA3))), i => Settings.Set("pad.key", Keys[i].ToString())));
        global::Set.Row(c, "What each part does", "Click a part of the touchpad to change it.", null); var pic = new PadPicture { Width = 420, Height = 262, Margin = new Thickness(16, 2, 16, 18), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center }; c.Children.Add(pic);
        pic.MouseMove += (s, e) => { var q = e.GetPosition(pic); pic.Finger = new Point(q.X / pic.ActualWidth, q.Y / pic.ActualHeight); pic.Zone = Zone(pic.Finger.X, pic.Finger.Y); pic.InvalidateVisual(); }; pic.MouseLeave += (s, e) => { pic.Zone = null; pic.InvalidateVisual(); };
        pic.MouseLeftButtonUp += (s, e) =>
        {
            string part = pic.Hit(e.GetPosition(pic)); double z = Scr.K; var at = System.Windows.Forms.Control.MousePosition; bool edge = part == "left" || part == "right" || part == "bottom"; var m = new PopMenu(at.X / z, at.Y / z + 6) { Down = true }.Header(edge ? "The " + part + " edge" : part == "middle" ? "Drawing a circle" : part == "tick" ? "Drawing a tick" : "Button " + (part[3] - '0' + 1)); Action<string, string> put = (k, v) => { Settings.Set(k, v); pic.InvalidateVisual(); };
            if (edge) for (int i = 0; i < Slides.Length; i++) { string v = Slides[i]; m.Item(v == Slide(part) ? "\uE73E" : v == "" ? "\uE711" : PadPicture.Glyph(v), SlideNames[i], () => put("pad." + part, v)); }
            else { string now = part == "middle" ? Circle : part == "tick" ? Tick : Top[part[3] - '0']; foreach (var a in Acts) { string v = a.Id; m.Item(v == now ? "\uE73E" : a.Glyph, a.Name, () => { if (part == "middle") put("pad.circle", v); else if (part == "tick") put("pad.tick", v); else { var t = Top; t[part[3] - '0'] = v; put("pad.top", string.Join(",", t)); } }); } } m.Show();
        };
    }

    // ---- the cursor stands still while the key is down ----
    delegate IntPtr Proc(int n, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    static IntPtr hook; static readonly Proc proc = (n, w, l) => n >= 0 && (Marshal.ReadInt32(l, 12) & 1) == 0 && held ? (IntPtr)1 : CallNextHookEx(IntPtr.Zero, n, w, l);   // what programs send themselves passes
    static void Still(bool yes) { if (yes && hook == IntPtr.Zero) hook = SetWindowsHookEx(14, proc, GetModuleHandle(null), 0); else if (!yes && hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }
}

// The fingers on a precision touchpad, as Windows hands them out (raw input). Only the first finger counts here.
class Fingers : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct LIST { public IntPtr Device; public uint Type; } [StructLayout(LayoutKind.Sequential)] struct WANT { public ushort Page, Usage; public uint Flags; public IntPtr Window; }
    [DllImport("user32.dll")] static extern uint GetRawInputDeviceList([Out] LIST[] l, ref uint n, uint size); [DllImport("user32.dll")] static extern uint GetRawInputDeviceInfo(IntPtr h, uint what, IntPtr p, ref uint size); [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint what, IntPtr p, ref uint size, uint head); [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(WANT[] d, uint n, uint size);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pre, IntPtr caps); [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, IntPtr caps, ref ushort n, IntPtr pre); [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort col, ushort usage, out uint v, IntPtr pre, IntPtr report, uint len); [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort col, [Out] ushort[] l, ref uint n, IntPtr pre, IntPtr report, uint len);
    static readonly Dictionary<IntPtr, Pad> known = new Dictionary<IntPtr, Pad>();
    class Pad { public IntPtr Pre; public ushort Col; public double X0, X1, Y0, Y1, Wide = 1.62; }
    static Pad Of(IntPtr device)
    {
        Pad had; if (known.TryGetValue(device, out had)) return had; Pad pad = null; uint size = 0; GetRawInputDeviceInfo(device, 0x20000005, IntPtr.Zero, ref size); if (size > 0)
        {
            var pre = Marshal.AllocHGlobal((int)size); GetRawInputDeviceInfo(device, 0x20000005, pre, ref size); var caps = Marshal.AllocHGlobal(128); HidP_GetCaps(pre, caps); bool yes = Marshal.ReadInt16(caps, 0) == 5 && Marshal.ReadInt16(caps, 2) == 0x0D; ushort n = (ushort)Marshal.ReadInt16(caps, 48); Marshal.FreeHGlobal(caps);
            if (yes && n > 0) { var v = Marshal.AllocHGlobal(n * 72); if (HidP_GetValueCaps(0, v, ref n, pre) == 0x110000) { double px = 0, py = 0; for (int i = 0; i < n; i++) { int o = i * 72; short page = Marshal.ReadInt16(v, o), usage = Marshal.ReadInt16(v, o + 56); if (page != 1 || usage != 0x30 && usage != 0x31) continue; ushort col = (ushort)Marshal.ReadInt16(v, o + 6); if (pad == null) pad = new Pad { Pre = pre, Col = col }; if (col != pad.Col) continue; double a = Marshal.ReadInt32(v, o + 40), b = Marshal.ReadInt32(v, o + 44), ph = Marshal.ReadInt32(v, o + 52) - Marshal.ReadInt32(v, o + 48); if (usage == 0x30) { pad.X0 = a; pad.X1 = b; px = ph; } else { pad.Y0 = a; pad.Y1 = b; py = ph; } } if (pad != null && px > 0 && py > 0) pad.Wide = Math.Max(1, Math.Min(2.4, px / py)); if (pad != null && (pad.X1 <= pad.X0 || pad.Y1 <= pad.Y0)) pad = null; } Marshal.FreeHGlobal(v); }
            if (pad == null) Marshal.FreeHGlobal(pre);
        }
        return known[device] = pad;
    }
    static Pad First { get { uint n = 0, s = (uint)Marshal.SizeOf(typeof(LIST)); GetRawInputDeviceList(null, ref n, s); var l = new LIST[n]; if (n == 0 || GetRawInputDeviceList(l, ref n, s) == uint.MaxValue) return null; return l.Where(d => d.Type == 2).Select(d => Of(d.Device)).FirstOrDefault(p => p != null); } }
    public static bool Found { get { try { return First != null; } catch (Exception e) { App.Log("touchpad: " + e.Message); return false; } } }

    readonly HwndSource src; readonly Action<double, double> touch; readonly Action lift; public readonly double Shape; int id = -1;
    public Fingers(Action<double, double> touch, Action lift)
    {
        this.touch = touch; this.lift = lift; var p = First; if (p == null) throw new InvalidOperationException("no precision touchpad"); Shape = p.Wide; src = new HwndSource(new HwndSourceParameters("G-Notch touchpad") { Width = 0, Height = 0, WindowStyle = 0 }); src.AddHook(Heard);
        if (!RegisterRawInputDevices(new[] { new WANT { Page = 0x0D, Usage = 5, Flags = 0x100, Window = src.Handle } }, 1, (uint)Marshal.SizeOf(typeof(WANT)))) { src.Dispose(); throw new System.ComponentModel.Win32Exception(); }
    }
    IntPtr Heard(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg != 0xFF) return IntPtr.Zero; uint head = (uint)(8 + 2 * IntPtr.Size), size = 0; GetRawInputData(l, 0x10000003, IntPtr.Zero, ref size, head); if (size == 0) return IntPtr.Zero; var b = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(l, 0x10000003, b, ref size, head) != size || Marshal.ReadInt32(b) != 2) return IntPtr.Zero; var pad = Of(Marshal.ReadIntPtr(b, 8)); if (pad == null) return IntPtr.Zero; int one = Marshal.ReadInt32(b, (int)head), many = Marshal.ReadInt32(b, (int)head + 4);
            for (int i = 0; i < many; i++)
            {
                var r = new IntPtr(b.ToInt64() + head + 8 + i * one); uint x, y, who; if (HidP_GetUsageValue(0, 1, pad.Col, 0x30, out x, pad.Pre, r, (uint)one) != 0x110000 || HidP_GetUsageValue(0, 1, pad.Col, 0x31, out y, pad.Pre, r, (uint)one) != 0x110000) continue; HidP_GetUsageValue(0, 0x0D, pad.Col, 0x51, out who, pad.Pre, r, (uint)one);
                var u = new ushort[8]; uint n = 8; bool tip = HidP_GetUsages(0, 0x0D, pad.Col, u, ref n, pad.Pre, r, (uint)one) == 0x110000 && u.Take((int)n).Contains((ushort)0x42); if (id < 0 && tip) id = (int)who; if ((int)who != id) continue;
                if (tip) touch((x - pad.X0) / (pad.X1 - pad.X0), (y - pad.Y0) / (pad.Y1 - pad.Y0)); else { id = -1; lift(); }
            }
        }
        finally { Marshal.FreeHGlobal(b); } return IntPtr.Zero;
    }
    public void Dispose() { RegisterRawInputDevices(new[] { new WANT { Page = 0x0D, Usage = 5, Flags = 1, Window = IntPtr.Zero } }, 1, (uint)Marshal.SizeOf(typeof(WANT))); src.Dispose(); }
}

// The touchpad drawn in light: which edge does what, and where your finger is. On the screen while the key is down, and in the settings to choose from.
class PadPicture : FrameworkElement
{
    public static readonly Color Teal = Color.FromRgb(0x2B, 0xE8, 0xC8), Gold = Color.FromRgb(0xFF, 0xD0, 0x3A), Fire = Color.FromRgb(0xFF, 0x7A, 0x38), Green = Color.FromRgb(0x4A, 0xE8, 0x6E), Ice = Color.FromRgb(0xC8, 0xD8, 0xFF);
    public string Zone; public Point Finger; public List<Point> Path_ = new List<Point>(); public double[] Flash = new double[6]; public double Sweep = 1;
    static Pen P(Color c, double a, double w) { return new Pen(Mat.S(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
    static void Lit(DrawingContext g, Rect r, Color c, double hot, string glyph, string name, double part)
    {
        for (int i = 4; i > 0; i--) g.DrawRoundedRectangle(null, P(c, (.05 + .07 * hot) * part, i * 4.5), r, 9, 9); g.DrawRoundedRectangle(Mat.S(Color.FromArgb((byte)((28 + 120 * hot) * part), c.R, c.G, c.B)), P(c, (.62 + .38 * hot) * part, 1.6), r, 9, 9);
        if (glyph.Length > 0) Text(g, glyph, 15, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), Color.FromArgb((byte)(235 * part), 255, 255, 255), true);
    }
    static void Text(DrawingContext g, string s, double size, Point at, Color c, bool icon) { var t = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(icon ? "Segoe Fluent Icons, Segoe MDL2 Assets" : "Segoe UI Variable, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, Mat.S(c), 1); g.DrawText(t, new Point(at.X - t.Width / 2, at.Y - t.Height / 2)); }
    public static string Glyph(string slide) { return slide == "volume" ? "\uE767" : slide == "brightness" ? "\uE706" : slide == "scrub" ? "\uE916" : ""; }
    // which part lies under a point of the picture: left, right, bottom, middle, or top0 to top3
    public string Hit(Point p) { string z = PadControl.Zone(p.X / ActualWidth, p.Y / ActualHeight); return z == "top" ? "top" + Math.Max(0, Math.Min(3, (int)((p.X / ActualWidth - .04) / .92 * 4))) : z == "middle" && p.X > ActualWidth / 2 ? "tick" : z; }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight, s = Math.Max(0, Math.Min(1, Sweep)), sw = w * PadControl.Side, rh = h * PadControl.Rim, m = 7; if (w < 40) return; var all = new Rect(0, 0, w, h);
        g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(236, 20, 22, 28), Color.FromArgb(236, 9, 10, 14), 90), P(Colors.White, .20, 1), all, 20, 20); Func<string, double> hot = z => Zone == z ? 1 : 0; double k = s;
        string l = PadControl.Slide("left"), r = PadControl.Slide("right"), b = PadControl.Slide("bottom"); double y0 = rh + m * 1.4, yh = h - rh - m * 2.4;
        Lit(g, new Rect(m, y0, sw - m * 1.6, yh), Gold, hot("left"), Glyph(l), "", l.Length > 0 ? k : .25 * k); Lit(g, new Rect(w - sw + m * .6, y0, sw - m * 1.6, yh), Teal, hot("right"), Glyph(r), "", r.Length > 0 ? k : .25 * k); Lit(g, new Rect(sw + m * .4, h - rh + m * .4, w - 2 * sw - m * .8, rh - m * 1.4), Green, hot("bottom"), Glyph(b), "", b.Length > 0 ? k : .25 * k);
        var top = PadControl.Top; double cw = (w * .92) / 4; for (int i = 0; i < 4; i++) { var a = PadControl.Act(top[i]); bool here = Zone == "top" && (int)Math.Max(0, Math.Min(3, (Finger.X - .04) / .92 * 4)) == i; Lit(g, new Rect(w * .04 + cw * i + 3, m, cw - 6, rh - m), Fire, Math.Max(here ? .8 : 0, Flash[i]), top[i].Length > 0 ? a.Glyph : "", "", top[i].Length > 0 ? k : .25 * k); }
        var c = PadControl.Act(PadControl.Circle); double cx = w * .36, cy = (rh + h - rh) / 2 + 2, cr = Math.Min(w, h) * .155; if (Path_.Count < 2) { var ring = new EllipseGeometry(new Point(cx, cy), cr, cr); g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb((byte)(110 * k + 120 * Flash[4]), Ice.R, Ice.G, Ice.B)), 1.8) { DashStyle = new DashStyle(new double[] { 2.2, 2.6 }, 0) }, ring); if (Flash[4] > 0) for (int i = 4; i > 0; i--) g.DrawGeometry(null, P(Ice, .12 * Flash[4], i * 5), ring); if (c.Id.Length > 0) Text(g, c.Glyph, 16, new Point(cx, cy), Color.FromArgb((byte)(200 * k), 255, 255, 255), true); var v = PadControl.Act(PadControl.Tick); double tx = w * .64; var mark = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M{0:0.#},{1:0.#} L{2:0.#},{3:0.#} L{4:0.#},{5:0.#}", tx - cr * .95, cy + cr * .1, tx - cr * .35, cy + cr * .8, tx + cr * .95, cy - cr * .8)); g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb((byte)(110 * k + 120 * Flash[5]), Ice.R, Ice.G, Ice.B)), 1.8) { DashStyle = new DashStyle(new double[] { 2.2, 2.6 }, 0), LineJoin = PenLineJoin.Round }, mark); if (Flash[5] > 0) for (int i = 4; i > 0; i--) g.DrawGeometry(null, P(Ice, .12 * Flash[5], i * 5), mark); if (v.Id.Length > 0) Text(g, v.Glyph, 16, new Point(tx + cr * .55, cy + cr * .55), Color.FromArgb((byte)(200 * k), 255, 255, 255), true); }
        if (Zone == null) return; var f = new Point(Finger.X * w, Finger.Y * h); if (Zone == "middle" && Path_.Count > 1) { var geo = new StreamGeometry(); using (var o = geo.Open()) { o.BeginFigure(new Point(Path_[0].X * w, Path_[0].Y * h), false, false); o.PolyLineTo(Path_.Skip(1).Select(q => new Point(q.X * w, q.Y * h)).ToList(), true, true); } g.DrawGeometry(null, P(Ice, .10, 16), geo); g.DrawGeometry(null, P(Ice, .22, 9), geo); g.DrawGeometry(null, P(Colors.White, .95, 3.2), geo); }
        g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(210, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, f, 19, 19);
    }
}

class PadGlow : Window
{
    readonly PadPicture pic = new PadPicture(); readonly SpringRun run; double seen, v; bool gone; int calm;
    public PadGlow(double wide)
    {
        UI.Overlay(this, true); Title = "Touchpad"; IsHitTestVisible = false; pic.Width = 400; pic.Height = 400 / wide; pic.Margin = new Thickness(40); pic.RenderTransformOrigin = new Point(.5, 1); pic.RenderTransform = new ScaleTransform(1, 1); Content = pic; Width = 480; Height = pic.Height + 80; Left = Scr.Mid - Width / 2; Top = Scr.B - Height - 26; SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        run = new SpringRun(dt => { double to = gone ? 0 : 1; v += ((to - seen) * 260 - v * 24) * dt; seen += v * dt; for (int i = 0; i < 6; i++) pic.Flash[i] = Math.Max(0, pic.Flash[i] - dt * 2.2); pic.Sweep = seen; Put(); bool on = Math.Abs(to - seen) + Math.Abs(v) * .02 > .004 || pic.Flash.Any(q => q > 0); if (gone && seen < .03) { Close(); return false; } return on; }); if (Motions.Any) { Put(); Loaded += (s, e) => run.Go(); } else { seen = 1; Put(); } Closed += (s, e) => run.Stop();
    }
    void Put() { double o = Math.Max(0, Math.Min(1, seen)); pic.Opacity = o; var z = (ScaleTransform)pic.RenderTransform; z.ScaleX = z.ScaleY = .82 + .18 * seen; pic.InvalidateVisual(); }
    public void At(string zone, Point p, List<Point> path) { pic.Zone = zone; pic.Finger = p; pic.Path_ = path == null ? new List<Point>() : path; int t = Environment.TickCount; if (zone == null || t - calm > 14) { calm = t; pic.InvalidateVisual(); } }
    public void Press(int i) { pic.Flash[i] = 1; if (Motions.Any) run.Go(); }
    public void Go() { if (gone) return; gone = true; if (Motions.Any) run.Go(); else Close(); }
}
