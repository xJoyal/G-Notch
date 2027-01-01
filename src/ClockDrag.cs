using System.Collections.Generic;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

// Where the desktop pieces sit and how big they are: the clock (with its date), the music template and the
// word-by-word lyrics. Fractions of the screen plus a size factor, saved in settings, written to layout.js
// for the wallpaper page. Every new song reuses them.
static class DeskLayout
{
    public static readonly string[] Pieces = { "music", "lyric", "clock", "st.bar", "st.cover", "st.list", "st.words", "st.clock", "rm.wall", "st.film", "pl.name", "ca.title", "pl.orb", "ca.world" };   // hit-test order: the music template's box is exact, the lyrics' box is wide and mostly empty, so music wins where they overlap
    // The Stage scene has five pieces of its own: x, y, width, height in hundredths of the screen width. Keep in step with .pl in lively\index.html.
    static readonly Dictionary<string, double[]> OnStage = new Dictionary<string, double[]> {
        { "st.clock", new[] { 7, 6.4, 27, 17 } }, { "st.words", new[] { 7, 27.0, 50, 12 } }, { "st.list", new[] { 70, 7.0, 25, 22 } }, { "st.cover", new[] { 70.6, 33.5, 24.4, 9.6 } }, { "st.bar", new[] { 21, 49.25, 58, 4.4 } }, { "st.film", new double[] { 26, 11, 48, 27 } },
        // Planet and Cascade: the planet, the world behind the words, the song's name
        { "pl.orb", new double[] { 35.6, 7.3, 40, 40 } }, { "pl.name", new double[] { 5.2, 34.5, 50, 15 } }, { "ca.world", new double[] { 43, 26, 44, 30 } }, { "ca.title", new double[] { 5.2, 5, 30, 9 } },
        // the words on the wall of the Record room
        { "rm.wall", new double[] { 8, 7, 42, 9.0 } } };
    static double Low(string p) { return p == "st.bar" && Settings.Bool("dock.on", true) && Settings.Num("dock.side", 0) == 0 ? 4 : 0; }   // above a dock at the bottom
    static readonly double[] DefX = { 0.05, 0.5, 0.5 }, DefY = { 0.40, 0.70, 0.205 };

    // Base box of each music template in vw (hundredths of the screen width), before the size factor.
    // Keep in step with STAGE in lively\scene-view.js.
    public static Size MusicBase(string tpl)
    {
        switch (tpl)
        {
            case "orbit": return new Size(22, 31);
            case "vinyl": return new Size(44, 20);
            case "cassette": return new Size(44, 21);
            case "dots": return new Size(38, 17);
            case "edge": return new Size(26, 8);
            case "half": return new Size(50, 32);   // the part of the record you can see
            case "cascade": return new Size(70, 30);
            default: return new Size(0, 0);
        }
    }

    // Box of each clock template, in units of the clock's size (centred on x, top at y). Keep in step with the page's ck- styles.
    static Size ClockBase(string style)
    {
        switch (style)
        {
            case "flip": return new Size(2.2, 1.3);
            case "analog": return new Size(1.7, 1.95);
            case "stack": return new Size(1.45, 1.75);
            case "words": return new Size(1.9, 1.2);
            case "ring": return new Size(1.75, 1.75);
            case "neon": return new Size(2.7, 1.2);
            default: return new Size(2.7, 1.15);   // month
        }
    }

    static double Aspect { get { var b = Scr.Px; return (double)b.Width / b.Height; } }
    static int Index(string piece) { return Array.IndexOf(Pieces, piece); }
    // The two whole-scene music templates keep a place of their own, so trying one never moves your other template.
    // So do the words in each view of the Record room.
    static string View { get { string v = Stage.Letters ? "wide" : Settings.Get("rm.view.look", "wide"); return v == "close" || v == "top" ? v : ""; } }
    static string Key(string p) { if (p == "rm.wall" && View.Length > 0) return p + "." + View; return p == "music" && Scene.OwnWords ? Settings.Get("music.tpl", "off") : p; }
    static double DefaultX(string p) { if (p == "rm.wall" && View.Length > 0) return View == "close" ? .3 : .49; return OnStage.ContainsKey(p) ? OnStage[p][0] / 100 : p == "music" && Scene.OwnWords ? (Key(p) == "half" ? 0.25 : 0.15) : DefX[Index(p)]; }
    static double DefaultY(string p) { if (p == "rm.wall" && View.Length > 0) return (View == "close" ? .045 : .03) * Aspect; if (p == "rm.wall" && !Stage.Letters && Settings.Get("rm.place.look", "") == "winter") return .118 * Aspect;   // below the string of lights
        return OnStage.ContainsKey(p) ? (OnStage[p][1] - Low(p)) / 100 * Aspect : p == "music" && Scene.OwnWords ? (Key(p) == "half" ? 0.42 : 0.40) : DefY[Index(p)]; }
    public static double X(string p) { return Live(p, 0, Settings.Num(Key(p) + ".x", DefaultX(p))); }
    public static double Y(string p) { return Live(p, 1, Settings.Num(Key(p) + ".y", DefaultY(p))); }
    public static double S(string p) { return Live(p, 2, Settings.Num(Key(p) + ".s", 1)); }

    // Is the piece on the desktop right now (so it can be grabbed)?
    public static bool Shown(string p) { return Used(p) && (p == "clock" || p.StartsWith("rm.") || Media.HasSession); }

    // Is the piece turned on at all (the layout editor shows it even before a song plays)?
    public static bool Used(string p)
    {
        if (Stage.Letters && (p == "music" || p[0] == 'r' && p != "rm.wall")) return false;   // one whole picture: only the words can be moved
        if (p.StartsWith("pl.") || p.StartsWith("ca.")) return Settings.Get("music.tpl", "off") == (p[0] == 'p' ? "planet" : "cascade") && (p == "pl.orb" || (p == "ca.world" ? Settings.Bool("music.worlds", true) : Option("name.on") > 0));
        if (OnStage.ContainsKey(p)) return (p[0] == 'r' ? Stage.Room : Stage.On) && !StageMenu.Hidden(p) && (p != "st.film" || StageMenu.Framed);
        if (p == "clock") return !Stage.Shown && Settings.Bool("clock.on", true);   // Stage brings its own
        if (p == "music") return Settings.Get("music.tpl", "off") != "off" && Settings.Get("music.tpl", "off") != "planet" && !Stage.On && !Stage.Room;   // Stage and Record room fill the screen: nothing to place
        string sty = Settings.Get("music.style", "off");
        return sty != "off" && sty != "clock" && !Scene.OwnWords;   // "clock line" lyrics ride under the clock
    }

    // The piece's box in screen pixels.
    public static Rect Box(string p, double W, double H)
    {
        double x = X(p) * W, y = Y(p) * H, s = S(p);
        if (p == "clock")
        {
            string ck = Settings.Get("clock.style", "glass");
            if (ck == "glass" || Array.IndexOf(Scene.Clocks, ck) < 0) return ClockRect(X(p), Y(p), s, W, H);
            var c = ClockBase(ck); double em = 0.125 * W * s;
            return new Rect(x - c.Width * em / 2, y, c.Width * em, c.Height * em);
        }
        if (p == "music") { var b = MusicBase(Settings.Get("music.tpl", "off")); if (Settings.Get("music.tpl", "off") == "cascade") return new Rect(x + .17 * W * s, y, .36 * W * s, b.Height / 100 * W * s);   // where its words are, so the world beside them can be grabbed
            return new Rect(x, y, b.Width / 100 * W * s, b.Height / 100 * W * s); }
        if (OnStage.ContainsKey(p)) return new Rect(x, y, OnStage[p][2] / 100 * W * s, OnStage[p][3] / 100 * W * s);
        double lw = 0.64 * W * s, lh = 0.09 * W * s;   // lyric: centred on x, top at y
        return new Rect(x - lw / 2, y, lw, lh);
    }

    // the page draws the digits W x 0.125 x s tall with their top at y; the date sits above them
    public static Rect ClockRect(double fx, double fy, double s, double W, double H)
    {
        double x = fx * W, y = fy * H, size = W * 0.125 * s;
        return new Rect(x - size * 1.15, y - H * 0.075 * s, size * 2.3, H * 0.075 * s + size * 0.9);
    }

    public static string Hit(double px, double py, double W, double H)
    {
        foreach (var p in Pieces) if (Shown(p) && Box(p, W, H).Contains(px, py)) return p;
        return null;
    }

    static bool Big(string p) { return p == "pl.orb" || p == "ca.world"; }   // may stand half outside of the screen
    static double[] Clamp(double x, double y, double s, bool big = false) { double low = big ? -.35 : 0; return new[] { Math.Round(Math.Min(0.97, Math.Max(low, x)), 4), Math.Round(Math.Min(0.95, Math.Max(low, y)), 4), Math.Round(Math.Min(2.5, Math.Max(0.5, s)), 3) }; }

    public static void Set(string p, double x, double y, double s)
    {
        var v = Clamp(x, y, s, Big(p));
        Settings.Set(Key(p) + ".x", v[0], Key(p) + ".y", v[1], Key(p) + ".s", v[2]);
        Write();
    }

    // While you move or resize a piece, the page is told its newest place directly (no file) and it is saved once, when
    // you let go. A file per mouse step queued up faster than it was read: the piece trailed for seconds after the mouse.
    static readonly Dictionary<string, double[]> moving = new Dictionary<string, double[]>();
    public static bool Moving { get { lock (moving) return moving.Count > 0; } }   // the mouse hook thread reads positions too
    public static void Preview(string p, double x, double y, double s) { lock (moving) moving[Key(p)] = Clamp(x, y, s, Big(p)); Desk.Latest("layout", "window.germuPlace&&germuPlace(" + Js() + ")"); }
    public static volatile string Held;   // the piece being dragged on the desktop: the page draws a dashed line around it
    public static void Commit(string p)
    {
        double[] v;
        string key = Key(p); lock (moving) { if (!moving.TryGetValue(key, out v)) { moving.Clear(); return; } moving.Clear(); }
        Set(p, v[0], v[1], v[2]);
    }
    static double Live(string p, int i, double saved) { double[] v; lock (moving) return moving.TryGetValue(Key(p), out v) ? v[i] : saved; }

    // What can be adjusted on Planet, Cascade and the glow, as the page knows it: name, how it comes, least, most
    internal static readonly Dictionary<string, double[]> Options = new Dictionary<string, double[]> {
        { "planet.speed", new[] { 1, .2, 2.5 } }, { "planet.force", new[] { 1, 0, 2.0 } }, { "planet.light", new[] { 1, .3, 1.8 } }, { "planet.burst", new double[] { 1, 0, 1 } }, { "planet.shapes", new double[] { 1, 0, 1 } }, { "planet.moons", new double[] { 1, 0, 1 } }, { "planet.flight", new double[] { 1, 0, 1 } },
        { "cascade.speed", new[] { 1, 0, 3.0 } }, { "cascade.force", new[] { 1, 0, 1.6 } }, { "cascade.light", new[] { 1, .15, 1 } }, { "cascade.back", new double[] { 1, 0, 1 } }, { "cascade.words", new double[] { 1, 0, 1 } }, { "cascade.dance", new double[] { 1, 0, 1 } }, { "cascade.rain", new double[] { 1, 0, 1 } },
        { "name.on", new double[] { 1, 0, 1 } }, { "name.tune", new double[] { 0, 0, 1 } }, { "glow.wide", new[] { 1, .4, 2.5 } }, { "glow.speed", new[] { 1, .2, 2.5 } }, { "music.glow.power", new[] { 1, .2, 1 } } };
    static readonly Dictionary<string, double> trying = new Dictionary<string, double>();   // a slider that is held: shown, not saved
    public static double Option(string key) { var o = Options[key]; double v; lock (trying) if (!trying.TryGetValue(key, out v)) v = Settings.Num(key, o[0]); return double.IsNaN(v) ? o[0] : Math.Max(o[1], Math.Min(o[2], v)); }
    public static void Try(string key, double v) { lock (trying) trying[key] = v; Desk.Latest("layout", "window.germuPlace&&germuPlace(" + Js() + ")"); }
    public static void Keep(string key, double v) { lock (trying) trying.Remove(key); Settings.Set(key, v); Write(); }
    // a template as it came: its pieces, its options, the song's name
    public static void Fresh(string tpl) { foreach (var p in Pieces) if (p.StartsWith(tpl == "planet" ? "pl." : "ca.")) Reset(p); if (tpl == "cascade") Reset("music"); Settings.Set("name.on", "", Options.Keys.Where(k => k.StartsWith(tpl + ".") || k == "name.tune").SelectMany(k => new object[] { k, "" }).ToArray()); Write(); }

    public static void Reset(string p) { Set(p, DefaultX(p), DefaultY(p), 1); }
    public static void Reset() { foreach (var p in Pieces) if (Used(p)) Set(p, DefaultX(p), DefaultY(p), 1); }

    static string Js()
    {
        var c = CultureInfo.InvariantCulture; string h = Held;
        var scr = Scr.Px; var b = h == null ? new Rect() : Box(h, scr.Width, scr.Height);
        Func<string, string> js = p => string.Format(c, "{{ x: {0}, y: {1}, s: {2} }}", X(p), Y(p), S(p));
        return "{ music: " + js("music") + ", lyric: " + js("lyric") + ", clock: " + js("clock") + ", stage: { " + string.Join(", ", OnStage.Keys.Select(q => q.Substring(3) + ": " + js(q))) + " }, set: { " + string.Join(", ", Options.Keys.Select(k => "\"" + k + "\": " + Option(k).ToString(c))) + " }, looks: " + StageMenu.Js() + ", editing: " + (LayoutEditor.IsOpen || Moving ? "true" : "false")
            + (h == null ? "" : string.Format(c, ", held: [{0:0.####}, {1:0.####}, {2:0.####}, {3:0.####}]", b.X / scr.Width, b.Y / scr.Height, b.Width / scr.Width, b.Height / scr.Height)) + " }";
    }

    // The file is what the page reads when it starts; a page that is already open is told directly.
    public static void Write()
    {
        string js = Js();
        try { File.WriteAllText(System.IO.Path.Combine(Wallpaper.Live, "layout.js"), "window.GERMU_LAYOUT = " + js + ";"); }
        catch (IOException) { }   // the page is reading it; the next change writes again
        Desk.Latest("layout", "window.germuPlace&&germuPlace(" + js + ")");
    }
}

// Hold a desktop piece and drag it; Ctrl + scroll over it to resize. The page is behind the icons and gets no mouse,
// so Germu watches the mouse (on its own thread, so a busy Germu window never delays the mouse; the hook itself only
// reads numbers). While you drag, the piece follows the mouse (with a dashed outline) and it is saved when you let go.
static class ClockDrag
{
    delegate IntPtr Proc(int n, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint msg; public IntPtr w, l; public uint time; public POINT pt; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);

    const int WH_MOUSE_LL = 14, WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_MOUSEWHEEL = 0x20A, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;
    static readonly Proc proc = Hook;   // kept alive: the hook calls it for as long as Germu runs
    static bool rightHeld; static bool down, live, desk, turning; static POINT start; static string piece, button; static double x0, y0;

    public static void Start()
    {
        DeskLayout.Write(); AltDrag.Start();
        var t = new Thread(() =>
        {
            Native.Named("desk-drag"); if (SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0) == IntPtr.Zero) { App.Log("desktop drag hook failed"); return; }
            MSG m; while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
        }) { IsBackground = true, Name = "desk-drag" };
        t.Start();
    }

    static string Class(IntPtr h) { var sb = new StringBuilder(64); GetClassName(h, sb, 64); return sb.ToString(); }
    static bool IsDesktop(string c) { return c == "WorkerW" || c == "Progman"; }

    // Asked at the press itself. (It used to wait for the desktop to become the active window: with the settings window
    // busy, Windows had not switched yet and the drag was given up.)
    static bool DesktopUnder(POINT p) { return IsDesktop(Class(GetAncestor(WindowFromPoint(p), 2))); }

    static IntPtr Hook(int n, IntPtr w, IntPtr l)
    {
        Untouched.Heard(); if (n >= 0 && Settings.Enabled)
        {
            int msg = (int)w; if (msg == WM_LBUTTONDOWN) { Expander.Forget(); Pointer.Down(); } if (Pulse.On) Pulse.Mouse(msg, l); if (msg != WM_MOUSEMOVE && Paws.Live) Paws.Mouse(msg, msg == WM_MOUSEWHEEL ? (short)(Marshal.ReadInt32(l, 8) >> 16) : 0); if (msg == WM_MOUSEMOVE && !down && !desk && !Corners.On && !Shake.On && !Ring.Shaky && !AltDrag.On) return CallNextHookEx(IntPtr.Zero, n, w, l);   // hundreds a second: nobody wants them now
            var m = (MSLL)Marshal.PtrToStructure(l, typeof(MSLL));
            var p = m.pt; if (Scr.Mixed) { var o = Scr.Ours(p.X, p.Y); p.X = o.X; p.Y = o.Y; }   // the hook speaks in real pixels; everything of ours but AltDrag in the ones Windows shows us
            var b = Scr.Px; Corners.Mouse(msg, p.X, p.Y, b); RecordShow.Mouse(msg, p.X, p.Y); Shake.Mouse(msg, p.X, p.Y, m.time); Ring.Mouse(msg, p.X, p.Y, m.time); if (!down && !LayoutEditor.IsOpen && Season.Mouse(msg, p.X, p.Y, () => DesktopUnder(p), msg == WM_MOUSEWHEEL ? (short)(m.data >> 16) : 0)) return (IntPtr)1; if (AltDrag.On && AltDrag.Mouse(msg, m.pt.X, m.pt.Y)) return (IntPtr)1;
            if (msg == WM_RBUTTONDOWN && !down && m.extra != (IntPtr)(long)StageMenu.Ours.ToUInt64() && Stage.Pieces && !LayoutEditor.IsOpen && DesktopUnder(p)) { rightHeld = true; return (IntPtr)1; }
            if (msg == WM_RBUTTONUP && rightHeld) { rightHeld = false; int rx = p.X, ry = p.Y; App.UI.BeginInvoke(new Action(() => StageMenu.Clicked(rx, ry))); return (IntPtr)1; }
            if (msg == WM_LBUTTONDOWN && !LayoutEditor.IsOpen)
            {
                button = Stage.Hit((double)(p.X - b.X) / b.Width, (double)(p.Y - b.Y) / b.Height); if (button != null && !DesktopUnder(p)) button = null;
                piece = DeskLayout.Hit(p.X - b.X, p.Y - b.Y, b.Width, b.Height); if (piece != null && !DesktopUnder(p)) piece = null;
                down = piece != null; live = false; start = p; desk = (DeskClick.On || Scene.Answers) && piece == null && button == null && DesktopUnder(p);
                if (down) { x0 = DeskLayout.X(piece); y0 = DeskLayout.Y(piece); }
            }
            else if (msg == WM_MOUSEMOVE && desk && !down && !turning) { int hx = p.X - start.X, hy = p.Y - start.Y; if (hx * hx + hy * hy > 36 && Scene.Turns) { turning = true; double tx = (double)(start.X - b.X) / b.Width, ty = (double)(start.Y - b.Y) / b.Height; App.UI.BeginInvoke(new Action(() => Scene.Grab(tx, ty))); } }
            else if (msg == WM_LBUTTONUP && turning) { turning = desk = false; App.UI.BeginInvoke(new Action(Scene.LetGo)); }
            else if (msg == WM_MOUSEWHEEL && (GetAsyncKeyState(0x11) & 0x8000) == 0 && !LayoutEditor.IsOpen && Scene.Turns && DesktopUnder(p)) { int clicks = (short)(m.data >> 16); App.UI.BeginInvoke(new Action(() => Scene.Near(clicks / 120.0))); }
            else if (msg == WM_LBUTTONUP && desk && !down) { desk = false; int ux = p.X - start.X, uy = p.Y - start.Y; if (ux * ux + uy * uy < 20) { double tx = (double)(p.X - b.X) / b.Width, ty = (double)(p.Y - b.Y) / b.Height; App.UI.BeginInvoke(new Action(() => { Scene.Tap(tx, ty); if (DeskClick.On) DeskClick.Clicked(); })); } }
            else if (msg == WM_MOUSEMOVE && down)
            {
                int dx = p.X - start.X, dy = p.Y - start.Y;
                if (!live && dx * dx + dy * dy > 36) { live = true; button = null; DeskLayout.Held = piece; }   // a click is not a drag
                if (live) DeskLayout.Preview(piece, x0 + (double)dx / b.Width, y0 + (double)dy / b.Height, DeskLayout.S(piece));   // the piece itself follows the mouse, straight from here: a busy Germu window can't hold it up
            }
            else if (msg == WM_LBUTTONUP && button != null)
            {
                down = false;
                string id = button; button = null; double fx = (double)(p.X - b.X) / b.Width;
                if (Stage.Hit(fx, (double)(p.Y - b.Y) / b.Height) == id) App.UI.BeginInvoke(new Action(() => Stage.Click(id, fx)));
            }
            else if (msg == WM_LBUTTONUP && down)
            {
                down = false; if (!live && (piece.StartsWith("pl.") || piece.StartsWith("ca."))) { double tx = (double)(p.X - b.X) / b.Width, ty = (double)(p.Y - b.Y) / b.Height; App.UI.BeginInvoke(new Action(() => { Scene.Tap(tx, ty); if (DeskClick.On) DeskClick.Clicked(); })); }   // a click goes on being a click
                if (live) { string pc = piece; double fx = x0 + (double)(p.X - start.X) / b.Width, fy = y0 + (double)(p.Y - start.Y) / b.Height; App.UI.BeginInvoke(new Action(() => Drop(pc, fx, fy))); }
            }
            else if (msg == WM_MOUSEWHEEL && (GetAsyncKeyState(0x11) & 0x8000) != 0 && !LayoutEditor.IsOpen && DesktopUnder(p))
            {
                string pc = DeskLayout.Hit(p.X - b.X, p.Y - b.Y, b.Width, b.Height);
                if (pc != null)
                {
                    int delta = (short)(m.data >> 16);
                    if ((GetAsyncKeyState(0x10) & 0x8000) != 0 && (pc == "lyric" || pc == "st.words" || pc == "rm.wall" || pc == "music" && Scene.OwnWords || pc == "clock" && Settings.Get("music.style", "off") == "clock")) { App.UI.BeginInvoke(new Action(() => Lyrics.Nudge(Math.Sign(delta)))); return (IntPtr)1; }   // with Shift: the time of the words, not their size
                    App.UI.BeginInvoke(new Action(() => Resize(pc, delta > 0 ? 1.08 : 1 / 1.08)));
                    return (IntPtr)1;   // handled: otherwise Windows would also resize the desktop icons
                }
            }
        }
        return CallNextHookEx(IntPtr.Zero, n, w, l);
    }

    internal static void Bench(Action<string, int, Action> time)
    {
        IntPtr at = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(MSLL))); Marshal.StructureToPtr(new MSLL { pt = new POINT { X = 700, Y = 400 } }, at, false); time("mouse move", 200000, () => Hook(0, (IntPtr)WM_MOUSEMOVE, at)); Marshal.FreeHGlobal(at);
    }

    static void Drop(string p, double fx, double fy)
    {
        DeskLayout.Held = null;
        DeskLayout.Preview(p, fx, fy, DeskLayout.S(p)); DeskLayout.Commit(p);
    }

    // Ctrl + scroll: each notch shows at once; saved 0.6 s after the last one
    static readonly DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
    static string resized;
    static void Resize(string p, double f)
    {
        DeskLayout.Held = p;
        if (resized != null && resized != p) DeskLayout.Commit(resized);
        resized = p;
        DeskLayout.Preview(p, DeskLayout.X(p), DeskLayout.Y(p), DeskLayout.S(p) * f);
        settle.Stop(); settle.Tick -= Settle; settle.Tick += Settle; settle.Start();
    }
    static void Settle(object s, EventArgs e) { settle.Stop(); DeskLayout.Held = null; if (resized != null) DeskLayout.Commit(resized); resized = null; }
}
