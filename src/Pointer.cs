using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// The mouse cursor in the style of the notch. The pictures come finished (effects/cursors: 48 of a quiet loop, 24 of a click); they are made
// into Windows' own moving cursors here, in your size and colour, and Windows plays them itself: nothing lags, and nothing of ours runs for it.
static class Pointer
{
    [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size, Flags; public IntPtr Cursor; public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref INFO i);
    [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr mod, IntPtr id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadImage(IntPtr mod, string file, uint kind, int w, int h, uint flags);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetSystemCursor(IntPtr cursor, uint id);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what, uint a, IntPtr b, uint how);

    internal const int Cell = 96, Idle = 48, Click = 24, Across = 12; const uint ARROW = 32512, BEAM = 32513, WAIT = 32514, HAND = 32649, STARTING = 32650;
    static readonly string[] shapes = { "arrow", "hand", "beam", "ns", "we", "nwse", "nesw", "move", "no" }; static readonly uint[] ids = { ARROW, HAND, BEAM, 32645, 32644, 32642, 32643, 32646, 32648 }; const int Pressing = 3;   // the first three answer a click, the others only move
    static readonly double[][] tips = { new[] { .320, .247 }, new[] { .490, .237 }, new[] { .5, .5 } }; static double[] Tip(int n) { return tips[Math.Min(n, 2)]; }   // where each one points, as a part of its picture
    static readonly object gate = new object(); static readonly Timer back = new Timer(x => Quiet()), again = new Timer(x => Fit(true)); static string made; static volatile bool live, clicks; static int clicked = -1;

    public static bool On { get { return Settings.Enabled && Settings.Bool("cursor.match", false); } }
    static string Look { get { string t = Settings.Get("notch.theme", ""); return Array.IndexOf(Notch.Styles, Notch.Style) >= 0 ? Notch.Style : Costume.Now != null && Array.TrueForAll(shapes, x => File.Exists(Sheet(Theme_ + t, x))) ? Theme_ + t : "classic"; } } const string Theme_ = "theme ";   // a limited-time theme brings its own, or points with Classic's
    static string Sheet(string look, string shape) { return look.StartsWith(Theme_) ? Path.Combine(Costume.Dir, look.Substring(Theme_.Length), "cursor" + shape + ".png") : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "effects", "cursors", look + "-" + shape + ".png"); }
    static string Ours(string shape, string what) { return Path.Combine(Settings.DataDir, "cursors", shape + "-" + what + ".ani"); }
    // as large as Windows' own at your size (Settings > Accessibility), with room around it for what a click does
    static int Size() { object b = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Cursors", "CursorBaseSize", 32); using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Fitting(b is int ? (int)b : 32, g.DpiX / 96); }
    internal static int Fitting(int windows, double scale) { return (int)Math.Min(240, Math.Round(Math.Max(32, windows) * scale * 1.35)); }

    public static void Start()
    {
        if (Soak.On) return; Settings.Changed += () => Fit(false); Fit(false);
        // Windows puts its own back when its colours, its mouse settings or the screen change
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => { if (live) again.Change(1500, -1); }; Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => { if (live) again.Change(1500, -1); };
    }
    public static void Quit() { lock (gate) { if (live) Windows(); live = clicks = false; made = null; } }
    static void Windows() { SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); }   // SPI_SETCURSORS: all as in Windows' settings

    // a dark accent colour would be a dark cursor on a dark window: the same colour, as light as it gets, and with some white if that is still dark
    internal static string Seen(string ink)
    {
        var c = ColorTranslator.FromHtml(ink); Func<double, double, double, double> light = (r, g, b) => (.299 * r + .587 * g + .114 * b) / 255; if (light(c.R, c.G, c.B) >= .4) return ink; double k = 255.0 / Math.Max(1, (int)Math.Max(c.R, Math.Max(c.G, c.B))), x = c.R * k, y = c.G * k, z = c.B * k;
        if (x + y + z == 0) return "#FFFFFF"; double l = light(x, y, z), w = l >= .4 ? 0 : (.4 - l) / (1 - l); Func<double, string> two = v => ((int)Math.Round(v + (255 - v) * w)).ToString("X2"); return "#" + two(x) + two(y) + two(z);
    }

    // asked at every change of a setting: does something only when the cursor would look different
    internal static void Fit(bool force)
    {
        if (!On && !live) return;
        ThreadPool.QueueUserWorkItem(x => { lock (gate) try
        {
            string look = Look, ink = Seen(Theme.DeskInk()); bool calm = LightMode.Low, still = LightMode.On;   // read in here: two changes in a row may come in the other order
            if (!On) { if (live) Windows(); live = clicks = false; made = null; return; }
            int size = Size(); string want = look + ink + size + calm + still; if (want == made && !force) return;
            if (want != made) for (int i = 0; i < shapes.Length; i++) Make(look, i, ink, size, calm, still);
            made = want; live = true; clicks = !still; clicked = -1; for (int i = 0; i < shapes.Length; i++) Put(shapes[i], "idle", ids[i], size);
            if (!still) { Put("arrow", "wait", WAIT, size); Put("arrow", "wait", STARTING, size); }
        }
        catch (Exception e) { App.Log("cursor: " + e.Message); if (live) Windows(); live = clicks = false; made = null; } });
    }
    static void Put(string shape, string what, uint id, int size)
    {
        var h = LoadImage(IntPtr.Zero, Ours(shape, what), 2, size, size, 0x10); if (h == IntPtr.Zero) throw new IOException("Windows did not take " + shape + "-" + what + ", error " + Marshal.GetLastWin32Error());
        if (!SetSystemCursor(h, id)) { DestroyCursor(h); throw new IOException("not set, error " + Marshal.GetLastWin32Error()); }   // once set, the handle is Windows'
    }

    // from the mouse hook: only says so, the work is done elsewhere
    public static void Down() { if (clicks) ThreadPool.QueueUserWorkItem(x => Pressed()); }
    static void Pressed()
    {
        lock (gate) try
        {
            if (!clicks) return; var i = new INFO(); i.Size = Marshal.SizeOf(i); if (!GetCursorInfo(ref i) || i.Flags != 1) return;
            int n = Array.FindIndex(ids, id => LoadCursor(IntPtr.Zero, (IntPtr)id) == i.Cursor); if (n < 0 || n >= Pressing) return; if (clicked >= 0 && clicked != n) Put(shapes[clicked], "idle", ids[clicked], Size());
            clicked = n; Put(shapes[n], "click", ids[n], Size()); back.Change(Click * 1000 / 30, -1);
        }
        catch (Exception e) { App.Log("cursor: " + e.Message); clicks = false; }
    }
    static void Quiet() { lock (gate) try { if (live && clicked >= 0) Put(shapes[clicked], "idle", ids[clicked], Size()); clicked = -1; } catch (Exception e) { App.Log("cursor: " + e.Message); } }

    static void Make(string look, int n, string ink, int size, bool calm, bool still)
    {
        Directory.CreateDirectory(Path.Combine(Settings.DataDir, "cursors")); string s = shapes[n];
        using (var sheet = new Bitmap(Sheet(look, s)))
        {
            Func<int, byte[]> one = f => Frame(sheet, f, ink, size, Tip(n));
            File.WriteAllBytes(Ours(s, "idle"), Ani(n < Pressing ? Frames(0, Idle, still ? Idle : calm ? 2 : 1) : Frames(0, Idle / 2, still ? Idle : 1), one, calm || n >= Pressing ? 6 : 3)); if (still || n >= Pressing) return;   // 20 pictures a second, 10 on battery
            var click = Frames(Idle, Click, 1); File.WriteAllBytes(Ours(s, "click"), Ani(click, one, 2)); if (n == 0) File.WriteAllBytes(Ours(s, "wait"), Ani(click, one, calm ? 5 : 3));
        }
    }
    static List<int> Frames(int from, int count, int step) { var l = new List<int>(); for (int i = 0; i < count; i += step) l.Add(from + i); return l; }

    // one picture of the sheet: white times your colour, its dark edge stays dark
    static Bitmap Cut(Bitmap sheet, int f, string ink, int size)
    {
        var c = ColorTranslator.FromHtml(ink); var tint = new ColorMatrix { Matrix00 = c.R / 255f, Matrix11 = c.G / 255f, Matrix22 = c.B / 255f }; var b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var one = sheet.Clone(new Rectangle(f % Across * Cell, f / Across * Cell, Cell, Cell), PixelFormat.Format32bppArgb))   // by itself: from the sheet its neighbours leak in at the edge
        using (var at = new ImageAttributes()) using (var g = Graphics.FromImage(b))
        {
            at.SetColorMatrix(tint); at.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(one, new Rectangle(0, 0, size, size), 0, 0, Cell, Cell, GraphicsUnit.Pixel, at);
        }
        return b;
    }
    // and as a Windows cursor
    internal static byte[] Frame(Bitmap sheet, int f, string ink, int size, double[] tip)
    {
        using (var b = Cut(sheet, f, ink, size))
        {
            var d = b.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var px = new byte[size * size * 4]; for (int y = 0; y < size; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, (size - 1 - y) * size * 4, size * 4); b.UnlockBits(d);
            int mask = (size + 31) / 32 * 4 * size; var m = new MemoryStream(); var w = new BinaryWriter(m);
            w.Write((short)0); w.Write((short)2); w.Write((short)1); w.Write((byte)size); w.Write((byte)size); w.Write((short)0); w.Write((short)(tip[0] * size)); w.Write((short)(tip[1] * size)); w.Write(40 + px.Length + mask); w.Write(22);
            w.Write(40); w.Write(size); w.Write(size * 2); w.Write((short)1); w.Write((short)32); w.Write(new byte[24]); w.Write(px); w.Write(new byte[mask]); return m.ToArray();
        }
    }
    // Windows' file for a moving cursor; rate: how many sixtieths of a second each picture stays
    internal static byte[] Ani(List<int> frames, Func<int, byte[]> one, int rate)
    {
        var all = new MemoryStream(); var a = new BinaryWriter(all); foreach (int f in frames) { var c = one(f); a.Write(0x6E6F6369); a.Write(c.Length); a.Write(c); if (c.Length % 2 == 1) a.Write((byte)0); }   // "icon"
        var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(0x46464952); w.Write(4 + 44 + 12 + (int)all.Length); w.Write(0x4E4F4341);   // "RIFF", "ACON"
        w.Write(0x68696E61); w.Write(36); foreach (int v in new[] { 36, frames.Count, frames.Count, 0, 0, 0, 0, rate, 1 }) w.Write(v);   // "anih"
        w.Write(0x5453494C); w.Write(4 + (int)all.Length); w.Write(0x6D617266); w.Write(all.ToArray()); return m.ToArray();   // "LIST", "fram"
    }

    // every style, shape and a few moments of it, as Windows draws them (marker only-cursors)
    internal static void Picture(string file)
    {
        int size = Fitting(32, 1.25), z = size + 12; var fs = new[] { 0, 24, Idle + 2, Idle + 4, Idle + 8 }; int across = Pressing * 5 + shapes.Length - Pressing; var inks = new[] { "#FFFFFF", "#FF8040", "#4DB8FF" };
        using (var b = new Bitmap(z * across, z * Notch.Styles.Length)) { using (var g = Graphics.FromImage(b)) for (int r = 0; r < Notch.Styles.Length; r++) for (int c = 0; c < across; c++)
        {
            int n = c < Pressing * 5 ? c / 5 : c - Pressing * 4, k = c < Pressing * 5 ? c % 5 : 0; string p = Sheet(Notch.Styles[r], shapes[n]); var on = c % 2 == 0 ? Color.FromArgb(34, 40, 56) : Color.FromArgb(240, 241, 244); int x = c * z, y = r * z; using (var br = new SolidBrush(on)) g.FillRectangle(br, x, y, z, z); if (!File.Exists(p)) continue;
            File.WriteAllBytes(file + ".ani", Ani(new List<int> { fs[k] }, f => { using (var sheet = new Bitmap(p)) return Frame(sheet, f, inks[r % 3], size, Tip(n)); }, 3)); var h = LoadImage(IntPtr.Zero, file + ".ani", 2, size, size, 0x10); using (var d = Drawn(h, 0, size, on)) g.DrawImageUnscaled(d, x + 6, y + 6); DestroyCursor(h);
        } b.Save(file); } File.Delete(file + ".ani");
    }
    // the one you would get, in its settings row: still, moving while the mouse is on it, and a click shows the click
    internal static System.Windows.FrameworkElement Shown()
    {
        var i = new System.Windows.Controls.Image { Width = 52, Height = 52, Margin = new System.Windows.Thickness(0, -8, 14, -8) }; var b = new System.Windows.Controls.Border { Background = System.Windows.Media.Brushes.Transparent, Child = i }; Bitmap sheet = null; int f = 0; string ink = Seen(Theme.DeskInk());
        Action<int> put = n => { using (var one = Cut(sheet, n, ink, Cell)) { var d = one.LockBits(new Rectangle(0, 0, Cell, Cell), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var s = System.Windows.Media.Imaging.BitmapSource.Create(Cell, Cell, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, d.Scan0, d.Stride * Cell, d.Stride); one.UnlockBits(d); s.Freeze(); i.Source = s; } };
        Action<Action> with = a => { try { if (sheet == null) sheet = new Bitmap(Sheet(Look, "arrow")); a(); } catch (Exception e) { App.Log("cursor picture: " + e.Message); } }; with(() => put(0));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; Action stop = () => { t.Stop(); if (sheet != null) sheet.Dispose(); sheet = null; }; stop();
        t.Tick += (s, e) => with(() => { f = f + 1 == Idle || f + 1 >= Idle + Click ? 0 : f + 1; if (f == 0 && !b.IsMouseOver) { put(0); stop(); } else put(f); });
        b.MouseEnter += (s, e) => { if (!t.IsEnabled) { f = 0; t.Start(); } }; b.MouseLeftButtonDown += (s, e) => { f = Idle; t.Start(); }; b.Unloaded += (s, e) => stop(); return b;
    }

    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    // not through Graphics.GetHdc: soft edges come out hard there
    static Bitmap Drawn(IntPtr h, int step, int size, Color on)
    {
        using (var b = new Bitmap(size, size)) { var bits = b.GetHbitmap(on); var dc = CreateCompatibleDC(IntPtr.Zero); var old = SelectObject(dc, bits); DrawIconEx(dc, 0, 0, h, size, size, step, IntPtr.Zero, 3); SelectObject(dc, old); DeleteDC(dc); var r = Image.FromHbitmap(bits); DeleteObject(bits); return r; }
    }
    [DllImport("user32.dll")] static extern IntPtr GetCursorFrameInfo(IntPtr h, IntPtr name, int step, out int rate, out int steps); [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr h, int w, int t, int step, IntPtr brush, int flags);
    // made, read by Windows and drawn, but never put in place of yours
    internal static void Test(Action<string, bool> check)
    {
        bool all = true, seen = true, moves = true; string file = Path.Combine(Path.GetTempPath(), "germu-cursor.ani"); int size = Fitting(32, 1.25);
        foreach (string look in Notch.Styles) for (int n = 0; n < shapes.Length; n++)
        {
            string p = Sheet(look, shapes[n]); if (!File.Exists(p)) { all = false; continue; } using (var sheet = new Bitmap(p))
            {
                if (sheet.Width != Cell * Across || sheet.Height != Cell * (n < Pressing ? Idle + Click : Idle / 2) / Across) { all = false; continue; }
                File.WriteAllBytes(file, Ani(new List<int> { 0, 12, n < Pressing ? Idle + 4 : 18 }, f => Frame(sheet, f, "#FF8040", size, Tip(n)), 3)); var h = LoadImage(IntPtr.Zero, file, 2, size, size, 0x10); int rate, steps = 0; if (h != IntPtr.Zero) GetCursorFrameInfo(h, IntPtr.Zero, 0, out rate, out steps); if (steps != 3) { all = false; continue; }
                var drawn = new int[2]; for (int k = 0; k < 2; k++) using (var b = Drawn(h, k * 2, size, Color.Gray)) { int hash = 0, differ = 0; for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { var q = b.GetPixel(x, y); hash = hash * 31 + q.ToArgb(); if (Math.Abs(q.R - 128) + Math.Abs(q.B - 128) > 60) differ++; } drawn[k] = hash; if (differ < 25) seen = false; }
                if (n < Pressing && drawn[0] == drawn[1]) moves = false; DestroyCursor(h);
            }
        }
        try { File.Delete(file); } catch (IOException) { }
        check("cursors: one of each shape for every style, and Windows reads them", all); check("cursors: to be seen on grey, and a click looks different", seen && moves);
        check("cursors: the one in the settings is drawn", ((System.Windows.Controls.Image)((System.Windows.Controls.Border)Shown()).Child).Source != null);
        check("cursors: a dark accent colour is seen", Seen("#191919") == "#FFFFFF" && Seen("#000000") == "#FFFFFF" && Seen("#FF8040") == "#FF8040" && Seen("#001A66") == "#2F64FF");
        check("cursors: as large as Windows' own", Fitting(32, 1) == 43 && Fitting(32, 1.25) == 54 && Fitting(256, 2) == 240);
    }
}
