using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// The season on your screen: snow that settles on your windows, blossom, rain, fireflies, leaves, hearts and festival lamps, each in its time of the year by itself. Clicks go through it. It rests in full screen, on a low battery and when nobody is there.
partial class Season : Window
{
    public static readonly string[] Names = { "Snow", "Petals", "Rain", "Fireflies", "Leaves", "Hearts", "Lamps" }; public static readonly int[] Looks = { 0x2744, 0x1F338, 0x1F327, 0x2728, 0x1F342, 0x1F497, 0x1FA94 };
    public static string Mode { get { return Settings.Get("season.mode", "Automatic"); } } public static int Much { get { return (int)Settings.Num("season.much", 1, 0, 2); } }
    static readonly DateTime[] diwali = { new DateTime(2026, 11, 8), new DateTime(2027, 10, 29), new DateTime(2028, 10, 17), new DateTime(2029, 11, 5), new DateTime(2030, 10, 26) };
    // which one it is time for; -1 for none
    internal static int Of(DateTime d) { if (diwali.Any(x => Math.Abs((d.Date - x).TotalDays) <= 3)) return 6; if (d.Month == 2 && d.Day >= 7 && d.Day <= 14) return 5; int m = d.Month; return m == 12 || m <= 2 ? 0 : m <= 4 ? 1 : m == 5 ? 3 : m <= 8 ? 2 : 4; }
    internal static bool Diwali(DateTime d) { return diwali.Contains(d.Date); }
    internal static bool Festive(DateTime d) { return d.Month == 12 && d.Day >= 10 || d.Month == 1 && d.Day <= 6; }
    internal static int Pick(string mode, DateTime d) { return mode == "Automatic" ? LightMode.On ? -1 : Of(d) : Array.IndexOf(Names, mode); }

    static Season open; internal static bool Going { get { return open != null && open.IsVisible; } } internal static bool Snowing { get { return open != null && open.kind == 0 && open.IsVisible; } } static DispatcherTimer look;
    public static void Start() { Settings.Changed += Set_; look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; look.Tick += (s, e) => Set_(); look.Start(); }
    static void Set_()
    {
        int k = !Settings.Enabled || App.Shooting || !Motions.Any ? -1 : Pick(Mode, DateTime.Now); var ps = System.Windows.Forms.SystemInformation.PowerStatus; if (k >= 0 && (Native.ForegroundIsFullscreen() || Native.IdleSeconds() > 600 && !App.Tracing || ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline && ps.BatteryLifePercent < .25)) k = -1;
        if (open != null && open.kind != k) { open.Out(); return; } if (k >= 0 && open == null) { open = new Season(k); open.Closed += (s, e) => open = null; open.Show(); }
    }

    readonly int kind; readonly World world; readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) }; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); double was, scan, drawn; bool going; Flurry flurry;
    Season(int kind)
    {
        this.kind = kind; UI.Overlay(this, true); Title = "Season"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; IsHitTestVisible = false; Content = world = new World(kind, Scr.W, Scr.H, Much, Festive(DateTime.Now)); Opacity = 0; SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        beat.Tick += (s, e) => { double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.1, now - was); was = now; if (now >= scan) { scan = now + .25; world.Tops(Find()); Behind(); } beat.Interval = TimeSpan.FromMilliseconds(world.Lively ? 15 : LightMode.Saving ? 55 : 30);   /* Windows ticks every 15.6 ms: 30 comes after two of them, 33 or 40 only after three */ var p = System.Windows.Forms.Control.MousePosition; world.Much = Much; world.Step(dt, new Point(p.X / Scr.K - Left, p.Y / Scr.K - Top)); if (flurry != null) { flurry.Seen = Opacity; flurry.Begin(); world.Fall(flurry, Scr.K); flurry.End(); } if (now - drawn >= world.Every || Opacity < 1 && !going) { drawn = now; world.InvalidateVisual(); } }; Loaded += (s, e) => { try { flurry = new Flurry(Scr.Px); flurry.Show(); } catch (Exception x) { App.Log("season: " + x.Message); } UI.Animate(this, OpacityProperty, 1, 900); beat.Start(); }; Closed += (s, e) => { beat.Stop(); grabs = new Grab[0]; world.TreeDone(); if (flurry != null) flurry.Dispose(); };
    }
    void Out() { if (going) return; going = true; var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(500)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }

    // ---- the upper edges of your windows, and which parts of them you can see ----
    internal class Top_ { public IntPtr H; public double L, R, Y; public bool Low; public List<double[]> Seen = new List<double[]>(); }
    delegate bool Each(IntPtr h, IntPtr l); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr l); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags); static IntPtr lowest;   // the backmost of our own windows that stand above all others
    void Behind() { if (lowest == IntPtr.Zero) return; IntPtr me = new WindowInteropHelper(this).Handle; if (flurry == null) { SetWindowPos(me, lowest, 0, 0, 0, 0, 0x13); return; } if (GetWindow(flurry.Handle, 2) == me && Above(flurry.Handle)) return; SetWindowPos(flurry.Handle, lowest, 0, 0, 0, 0, 0x13); SetWindowPos(me, flurry.Handle, 0, 0, 0, 0, 0x13); }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint how);
    static bool Above(IntPtr h) { for (int i = 0; i < 400 && h != IntPtr.Zero; i++) if ((h = GetWindow(h, 3)) == lowest) return true; return false; }   // is the lowest of ours over it?
    static List<Top_> Find()
    {
        lowest = IntPtr.Zero; uint own = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; var skip = new List<IntPtr>(); if (open != null) { skip.Add(new WindowInteropHelper(open).Handle); if (open.flurry != null) skip.Add(open.flurry.Handle); }
        var all = new List<Tuple<IntPtr, Rect>>(); double k = Scr.K; EnumWindows((h, l) => { uint pid; if (Native.IsWindowVisible(h) && (GetWindowLong(h, -20) & 8) != 0) { Native.GetWindowThreadProcessId(h, out pid); if (pid == own && !skip.Contains(h)) lowest = h; } if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true; int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true; int ex = GetWindowLong(h, -20); if ((ex & 0x20) != 0 || (ex & 0x80) != 0) return true; var r = Shield.Seen(h); if (r.Width < 160 || r.Height < 90) return true; var b = new System.Text.StringBuilder(64); Native.GetClassName(h, b, 64); string c = b.ToString(); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return true; all.Add(Tuple.Create(h, new Rect(r.X / k - Scr.L, r.Y / k - Scr.T, r.Width / k, r.Height / k))); return all.Count < 14; }, IntPtr.Zero); var bar = DockBar.Seen(); bool full = !bar.IsEmpty && bar.Width > Scr.W * .9; var tops = Edges(all, Scr.W, full ? bar.Y - Scr.T + 1 : Scr.H); if (!full && !bar.IsEmpty && bar.Y > Scr.T + Scr.H * .6) { double l = bar.X - Scr.L + 12, rr = bar.Right - Scr.L - 12; tops.Insert(tops.Count - 1, new Top_ { H = new IntPtr(-7), L = l, R = rr, Y = bar.Y - Scr.T + 1.5, Seen = { new[] { l, rr } } }); } return tops;
    }
    // all: from the front to the back
    internal static List<Top_> Edges(List<Tuple<IntPtr, Rect>> all, double w, double h)
    {
        var o = new List<Top_>(); for (int i = 0; i < all.Count && o.Count < 6; i++) { var r = all[i].Item2; if (r.Top > h - 30 || r.Bottom < 60) continue; bool low = r.Top < 26; double y = low ? Math.Max(0, r.Top) + 6 : r.Top; var parts = new List<double[]> { new[] { Math.Max(0, r.Left), Math.Min(w, r.Right) } }; for (int j = 0; j < i; j++) { var q = all[j].Item2; if (q.Top > r.Top || q.Bottom < r.Top) continue; parts = parts.SelectMany(p => new[] { new[] { p[0], Math.Min(p[1], q.Left) }, new[] { Math.Max(p[0], q.Right), p[1] } }).Where(p => p[1] - p[0] > 24).ToList(); } if (parts.Count > 0) o.Add(new Top_ { H = all[i].Item1, L = r.Left, R = r.Right, Y = y, Low = low, Seen = parts }); }
        o.Add(new Top_ { H = IntPtr.Zero, L = 0, R = w, Y = h, Seen = { new[] { 0, w } } }); return o;
    }

    public static IEnumerable<Orders.Order> Say(string q) { foreach (var o in SayFestive(q)) yield return o; if (Regex.IsMatch(q, "^(snow ?)?(plough|plow)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE9CA", Text = "Send the snow plough", Kind = "It clears the bottom of your screen", Act = Plough }; if (Regex.IsMatch(q, "^(seasons?|seasonal( effects?)?|winter|snow on windows|let it snow for good)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE9CA", Text = Mode == "Off" ? "Seasonal effects on" : "Seasonal effects off", Kind = "Snow, petals, rain, leaves and more, by the calendar", Act = () => Settings.Set("season.mode", Mode == "Off" ? "Automatic" : "Off") }; }

    // ---- the small world: what falls, where it lies, and who stands on it ----
    internal partial class World : FrameworkElement
    {
        const double Cell = 6; class Bit { public double X, Y, U, V, S, P, A, W, Age; public int K; public bool Loose, Heavy, Caught; }
        class Lies { public double X, A, S; public int K; }
        class Shelf_ { public Top_ T; public double[] Heap; public readonly List<Lies> On = new List<Lies>(); }
        readonly int kind; readonly double w; double h; readonly bool festive; public int Much; readonly List<Bit> all = new List<Bit>(); readonly Dictionary<IntPtr, Shelf_> shelves = new Dictionary<IntPtr, Shelf_>(); readonly Random r = Seed == 0 ? new Random() : new Random(Seed); internal static int Seed; double t, owed; Point hand;
        public World(int kind, double w, double h, int much, bool festive) { this.kind = kind; this.w = w; this.h = h; Much = much; this.festive = festive; int n = Many; for (int i = 0; i < n; i++) all.Add(New(r.NextDouble() * h)); }
        int Many { get { int[] n = { 78, 40, 120, 26, 30, 26, 34 }; return (int)(n[kind] * (Much == 0 ? .5 : Much == 2 ? 1.8 : 1)); } }
        public int Count { get { return all.Count; } } internal double Lying(IntPtr hw) { Shelf_ s; return shelves.TryGetValue(hw, out s) ? s.Heap.Sum() : 0; } public double Deep(IntPtr hw) { Shelf_ s; return shelves.TryGetValue(hw, out s) ? kind == 0 ? s.Heap.Max() : s.On.Count : 0; }
        Bit New(double y)
        {
            var b = new Bit { X = r.NextDouble() * (w + 160) - 80, Y = y, P = r.NextDouble() * 6.28, A = r.NextDouble() * 360, W = (r.NextDouble() - .5) * 90, K = r.Next(4) };
            if (kind == 0) { double far = r.NextDouble(); b.S = far < .62 ? 1 + r.NextDouble() * .9 : far < .94 ? 2 + r.NextDouble() * 1.4 : 7 + r.NextDouble() * 3; b.V = far < .94 ? 22 + b.S * 15 : 92 + b.S * 5; } else if (kind == 2) { b.S = 10 + r.NextDouble() * 12; b.V = 620 + b.S * 16; b.U = -46; } else if (kind == 3) { b.S = 1.6 + r.NextDouble() * 1.8; b.Y = h * (.25 + .7 * r.NextDouble()); } else if (kind == 6) { b.S = 1.2 + r.NextDouble() * 1.8; b.V = -(16 + r.NextDouble() * 34); if (y < 0) b.Y = h + 6; } else { b.S = kind == 4 ? 7 + r.NextDouble() * 5 : 5 + r.NextDouble() * 4; b.V = 30 + b.S * 4.2; } return b;
        }
        public void Tops(List<Top_> now)
        {
            h = now[now.Count - 1].Y;   // the ground: the bottom of the screen, or the top of a dock that fills it
            foreach (var g in shelves.Keys.Where(k => !now.Any(n => n.H == k)).ToList()) { Shed(shelves[g]); shelves.Remove(g); }
            foreach (var n in now) { Shelf_ s; if (shelves.TryGetValue(n.H, out s)) { if (Math.Abs(s.T.Y - n.Y) < 1.5 && Math.Abs(s.T.L - n.L) < 1.5 && Math.Abs(s.T.R - n.R) < 1.5) { s.T = n; continue; } if (Math.Abs(s.T.Y - n.Y) + Math.Abs(s.T.L - n.L) > 24) foreach (var q in toys) if (q.On == n.H && n.H != IntPtr.Zero && !q.Held) { q.Air = true; q.U = (r.NextDouble() - .5) * 140; q.V = -120; q.W = q.U; q.On = IntPtr.Zero; } Shed(s); } shelves[n.H] = new Shelf_ { T = n, Heap = new double[Math.Max(4, (int)Math.Ceiling((n.R - n.L) / Cell) + 1)] }; }
        }
        // the window moved: what lay on it comes down
        void Shed(Shelf_ s)
        {
            if (s.T.H == IntPtr.Zero) return; int loose = 0; for (int i = 0; i < s.Heap.Length && loose < 110; i += loose > 50 ? 3 : 2) if (s.Heap[i] > 1.4 && Seen(s.T, s.T.L + i * Cell)) { loose++; all.Add(new Bit { X = s.T.L + i * Cell, Y = s.T.Y - s.Heap[i] * .5, S = 1.8 + r.NextDouble() * Math.Min(5, s.Heap[i] * .45), V = 20 + r.NextDouble() * 60, U = (r.NextDouble() - .5) * 90, P = r.NextDouble() * 6, Loose = true, Heavy = true }); }
            foreach (var l in s.On.Take(40)) all.Add(new Bit { X = s.T.L + l.X, Y = s.T.Y - 3, S = l.S, A = l.A, K = l.K, V = 40, U = (r.NextDouble() - .5) * 70, P = r.NextDouble() * 6, W = (r.NextDouble() - .5) * 220, Loose = true });
        }
        static bool Seen(Top_ t, double x) { foreach (var p in t.Seen) if (x >= p[0] && x <= p[1]) return true; return false; }
        const double Full = 6;   // how high it lies at most: a thin layer
        static void Drop(Shelf_ s, double x, double size, double most) { int i = (int)((x - s.T.L) / Cell); for (int d = -2; d <= 2; d++) { int k = i + d; if (k < 0 || k >= s.Heap.Length) continue; double room = Math.Max(0, 1 - s.Heap[k] / most), end = Math.Min(1, Math.Min(k, s.Heap.Length - 1 - k) / 3.0 + .15); s.Heap[k] += size * (d == 0 ? .5 : Math.Abs(d) == 1 ? .32 : .14) * room * end; } }
        public void Step(double dt, Point at)
        {
            t += dt; hand = at; int want = Many; for (int i = all.Count - 1; i >= 0; i--)
            {
                var b = all[i]; b.Age += dt; double y0 = b.Y; double dx = b.X - at.X, dy = b.Y - at.Y, d = Math.Sqrt(dx * dx + dy * dy); if (kind != 2 && !held && d < 96 && d > 1) { double push = (1 - d / 96) * 780 * dt; b.U += dx / d * push; if (kind == 3) b.V += dy / d * push; }
                if (kind == 3) { b.U += (Math.Sin(t * .7 + b.P * 3) * 34 - b.U) * dt * 1.4; b.V += (Math.Cos(t * .9 + b.P * 5) * 26 - b.V) * dt * 1.4; b.X = (b.X + b.U * dt + w + 40) % (w + 80) - 40 + 0; if (b.X < -40) b.X += w + 80; b.Y = Math.Max(30, Math.Min(h - 12, b.Y + b.V * dt)); continue; }
                if (kind != 2) b.U *= Math.Pow(.16, dt); double sway = kind == 0 ? Math.Sin(b.Age * .9 + b.P) * 16 : kind == 2 ? 0 : kind == 6 ? Math.Sin(b.Age * 1.3 + b.P) * 10 : Math.Sin(b.Age * 1.5 + b.P) * 40; b.X += (b.U + sway) * dt; if (b.Heavy) { b.V += (260 - b.V) * dt * 2.6; } b.Y += b.V * dt * (kind == 0 || kind == 2 || kind == 6 ? 1 : 1 + .35 * Math.Cos(b.Age * 3 + b.P)); b.A += b.W * dt * (1 + .6 * Math.Sin(b.Age * 2 + b.P));
                if (kind == 6) { if (b.Y < h * .35 || b.Age > 14) all[i] = New(-1); continue; } bool gone = b.Y > h + 30 || b.X < -120 || b.X > w + 120;
                if (!gone && !b.Caught && b.Age > .25) foreach (var s in shelves.Values) { double x = b.X; if (x < s.T.L || x > s.T.R || y0 > s.T.Y + 2 || !Seen(s.T, x)) continue; double top = s.T.Y - (kind == 0 ? s.Heap[Math.Min(s.Heap.Length - 1, (int)((x - s.T.L) / Cell))] : 2); if (b.Y < top) continue; if (kind == 0) Drop(s, x, b.S * (b.Loose ? 2.6 : 1.7), s.T.H == IntPtr.Zero ? Full * 1.3 : Full); else if (kind == 2) { if (r.Next(3) == 0) splashes.Add(new Bit { X = x, Y = s.T.Y, S = 2 + r.NextDouble() * 3 }); } else { if (s.On.Count > (s.T.R - s.T.L) / 26) s.On.RemoveAt(r.Next(s.On.Count)); s.On.Add(new Lies { X = x - s.T.L, A = b.A, S = b.S, K = b.K }); } gone = true; break; }
                if (gone) { if (b.Loose || all.Count > want) all.RemoveAt(i); else all[i] = New(-14); }
            }
            owed += dt; if (all.Count < want && owed > .05) { owed = 0; all.Add(New(-14)); } for (int i = splashes.Count - 1; i >= 0; i--) { splashes[i].Age += dt; if (splashes[i].Age > .28) splashes.RemoveAt(i); }
            // snow slides a little until it lies smooth; and now and then somebody builds a snowman
            if (kind == 0) foreach (var s in shelves.Values) { var a = s.Heap; double left = a[0]; for (int i = 1; i < a.Length - 1; i++) { double mid = a[i]; a[i] += ((left + a[i + 1]) * .5 - mid) * Math.Min(.5, dt * .7); left = mid; } for (int i = 0; i < a.Length; i++) { double most = (s.T.H == IntPtr.Zero ? Full * 1.5 : s.T.Low ? 6 : Full) * (.5 + .16 * Math.Sin(i * .21 + s.T.L) + .1 * Math.Sin(i * .067)), end = Math.Min(1, (Math.Min(i, a.Length - 1 - i) + .6) / 4.0); if (a[i] < most * end) a[i] += dt * (s.T.H == IntPtr.Zero ? .22 : .5) * end; if (s.T.Low && a[i] > 6) a[i] = 6; } } if (Lights) Rope(Math.Min(dt, .034)); if (kind == 0) { Drive(dt); Feast(dt); Play_(dt); } else Play2(dt);
        }
        readonly List<Bit> splashes = new List<Bit>();

        // ---- drawing ----
        static Brush S(uint c) { return UI.B(c); } static Geometry G(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        static readonly Brush snow = S(0xFFF7FBFF), dim = S(0x9CF4F9FF), under = S(0x26304870), blue = Mat.Down(Color.FromRgb(255, 255, 255), Color.FromRgb(214, 230, 250)); static readonly Brush[] pinks = { S(0xF0FFC2D6), S(0xF0FFD9E6), S(0xF0FFAFC9), S(0xF0FFE9F0) }, golds = { S(0xF2E8833A), S(0xF2D9552B), S(0xF2F0B13C), S(0xF2A9512A) }, reds = { S(0xF0FF5C8A), S(0xF0FF8FB0), S(0xF0FF3D6E), S(0xF0FFB3CB) }; static readonly Pen drop = P(0x66BFD9FF, 1.3), wet = P(0x99DCEBFF, 1), vein = P(0x60502010, .9);
        static Pen P(uint c, double w) { var p = new Pen(S(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        static readonly Geometry petal = G("M0 -1 C.7 -.7 .8 .3 0 1 C-.8 .3 -.7 -.7 0 -1 Z"), leaf = G("M0 -1.1 L.25 -.55 L.75 -.6 L.55 -.1 L.95 .25 L.35 .4 L.12 .8 L0 1.2 L-.12 .8 L-.35 .4 L-.95 .25 L-.55 -.1 L-.75 -.6 L-.25 -.55 Z"), heart = G("M0 .9 C-1.5 -.2 -.8 -1.2 0 -.5 C.8 -1.2 1.5 -.2 0 .9 Z");
        void Thing(DrawingContext g, double x, double y, double a, double s, int k, double flat) { g.PushTransform(new MatrixTransform(1, 0, 0, 1, x, y)); g.PushTransform(new RotateTransform(a)); g.PushTransform(new ScaleTransform(s * flat, s)); g.DrawGeometry((kind == 1 ? pinks : kind == 4 ? golds : reds)[k], null, kind == 1 ? petal : kind == 4 ? leaf : heart); g.Pop(); g.Pop(); g.Pop(); }
        protected override void OnRender(DrawingContext g)
        {
            foreach (var s in shelves.Values)
            {
                if (kind != 0) foreach (var l in s.On) { double x = s.T.L + l.X; if (Seen(s.T, x)) Thing(g, x, s.T.Y - l.S * .32, l.A, l.S, l.K, kind == 4 ? .9 : .85); }
               
            }
        }
        // what falls, as ready-made pictures: each is drawn once and then only copied
        readonly Dictionary<int, Flurry.Sprite> made = new Dictionary<int, Flurry.Sprite>(); Flurry.Sprite Of(int key, double half, double k, Action<DrawingContext> draw) { Flurry.Sprite s; if (!made.TryGetValue(key, out s)) { if (kept > 7000000) { made.Clear(); kept = 0; } made[key] = s = Flurry.Make(half, k, draw); kept += s.W * s.H; } return s; } long kept;   // pixels
        bool Lights { get { return festive && kind == 0 && shelves.Count > 0 && !Native.IsZoomed(Native.GetForegroundWindow()); } }
        int lightBeat; public void Fall(Flurry f, double k)
        {
            var sw = App.Tracing ? System.Diagnostics.Stopwatch.StartNew() : null; if (Lights && rx != null) f.Strip(Lively || Media.Playing || t < lit0 + 8 || lightBeat++ % 3 == 0, () => Lights_(f, k)); Lap(sw, 1); if (kind == 0) Ground(f, k); Lap(sw, 0); if (kind == 6) for (int i = 0; i < 11; i++) { int part = (int)(((t * 2.1 + i * .37) % 1) * 24); f.Put(Of(-9000 - part, 60, k, g => Lamp(g, part / 24.0 * 6.2832)), w * (i + .5) / 11 * k, (h - 7) * k, 1); }
            foreach (var b in all)
            {
                double x = b.X * k, y = b.Y * k; if (kind == 0 && b.S > 6 && !b.Loose) { int z = (int)b.S; f.Put(Of(-700 - z, z * 1.5 + 2, k, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x78, 255, 255, 255), Color.FromArgb(0, 235, 245, 255)), null, new Point(), z * 1.5, z * 1.5)), x, y, 1); }   // close to the eye: large and soft
                else if (kind == 0) { int z = (int)Math.Round(b.S * 2.5), sx = (int)((x - Math.Floor(x)) * 3), sy = (int)((y - Math.Floor(y)) * 3); double q = z / 2.5; f.Put(Of(z * 9 + sx * 3 + sy, q + 2, k, g => { g.PushTransform(new TranslateTransform((sx / 3.0 - .33) / k, (sy / 3.0 - .33) / k)); g.DrawEllipse(under, null, new Point(0, .7), q + .7, q + .7); g.DrawEllipse(q > 2.6 ? snow : dim, null, new Point(), q, q); g.Pop(); }), Math.Floor(x) + .5, Math.Floor(y) + .5, 1); }
                else if (kind == 2) { int z = (int)(b.S / 4); double l = z * 4 + 2; f.Put(Of(z, l / 2 + 3, k, g => g.DrawLine(drop, new Point(-.5, l / 2), new Point(.5, -l / 2))), x, y - l / 2 * k, 1); }
                else if (kind == 3) { int z = (int)(b.S * 2); double glow = .5 + .5 * Math.Sin(t * 1.6 + b.P * 4), q = z / 2.0; f.Put(Of(z, q * 6 + 2, k, g => { foreach (var c in new[] { new[] { 7, .10 }, new[] { 4, .2 }, new[] { 1.5, .95 } }) g.DrawEllipse(Mat.S(Color.FromArgb((byte)(255 * c[1]), 0xE9, 0xFF, 0x8A)), null, new Point(), q * c[0] * .8, q * c[0] * .8); }), x, y, glow * glow); }
                else if (kind == 6) { int z = (int)(b.S * 3); double q = z / 3.0, a = Math.Min(1, b.Age) * Math.Max(0, Math.Min(1, (b.Y - h * .35) / (h * .3))) * (.6 + .4 * Math.Sin(b.Age * 6 + b.P)); f.Put(Of(z, q * 3 + 2, k, g => { g.DrawEllipse(Mat.S(Color.FromArgb(60, 0xFF, 0xB0, 0x40)), null, new Point(), q * 3, q * 3); g.DrawEllipse(Mat.S(Color.FromArgb(240, 0xFF, 0xDC, 0x8A)), null, new Point(), q, q); }), x, y, a); }
                else { int turn = (int)Math.Round(((b.A % 360) + 360) % 360 / 12) % 30, flat = (int)Math.Round(5 * Math.Abs(Math.Cos(b.Age * 1.7 + b.P))), z = (int)Math.Round(b.S / 1.5); double q = z * 1.5; f.Put(Of(((z * 6 + flat) * 30 + turn) * 4 + b.K, q * 1.3 + 2, k, g => Thing(g, 0, 0, turn * 12, q, b.K, .35 + .13 * flat)), x, y, 1); }
            }
            foreach (var b in splashes) { int u = Math.Min(6, (int)(b.Age / .04)); double v = u / 7.0; f.Put(Of(-1 - u, 16, k, g => { foreach (int q in new[] { -1, 1 }) g.DrawLine(wet, new Point(q * 3.4 * v * 2, 6 - 6 * Math.Sin(v * 3.14)), new Point(q * 3.4 * (v * 2 + .7), 5 - 6 * Math.Sin(v * 3.14))); }), b.X * k, (b.Y - 6) * k, 1 - v); }
            Lap(sw, 2); if (kind == 0) { Festive_(f, k); Lap(sw, 3); Truck_(f, k); Toys_(f, k); } else Hands_(f, k); Lap(sw, 4); if (sw != null && ++laps == 200) { App.Log("season ms a picture: ground, lights, flakes, ice and tree, toys = " + string.Join(" / ", lap.Select(q => (q / 200).ToString("0.00")))); laps = 0; Array.Clear(lap, 0, 5); }
        }
        readonly double[] lap = new double[5]; int laps; void Lap(System.Diagnostics.Stopwatch sw, int i) { if (sw == null) return; lap[i] += sw.Elapsed.TotalMilliseconds; sw.Restart(); }
        // how often what lies there has to be drawn again
        public double Every { get { return kind == 0 ? 1e9 : .4; } }
        // the snowman, his feet at 0, 0; w: how far his arm and scarf have waved, 0 to 1
        static void Snowman_(DrawingContext g, double w, bool king = false)
        {
            double t = w * 6.2832; var rim = P(0x338098C0, 1);
            var twig = P(0xFF7A5232, 1.8); g.DrawLine(twig, new Point(-9, -27), new Point(-21, -35)); g.DrawLine(twig, new Point(-17, -32), new Point(-20, -29)); g.DrawLine(twig, new Point(9, -27), new Point(21, -36 + 3 * Math.Sin(t * 2))); g.DrawEllipse(blue, rim, new Point(0, -10), 14, 12); g.DrawEllipse(blue, rim, new Point(0, -28), 10.5, 9.5); g.DrawEllipse(blue, rim, new Point(0, -43), 8, 7.6);
            var k = Theme.Accent; if (Math.Max(k.R, Math.Max(k.G, k.B)) - Math.Min(k.R, Math.Min(k.G, k.B)) < 40) k = Color.FromRgb(0xE2, 0x3B, 0x4B); var scarf = new Pen(Mat.S(k), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; g.DrawLine(scarf, new Point(-7.4, -36), new Point(7.4, -36)); g.DrawLine(scarf, new Point(5, -35), new Point(7.5, -26 + Math.Sin(t))); foreach (int q in new[] { -1, 1 }) g.DrawEllipse(S(0xFF1C2230), null, new Point(q * 2.9, -44.6), 1.15, 1.3); g.DrawGeometry(S(0xFFFF8A2B), null, G("M0 -43.4 L7 -41.6 L0 -41.2 Z")); foreach (double q in new[] { -31.0, -26 }) g.DrawEllipse(S(0xFF1C2230), null, new Point(0, q), 1.1, 1.1); if (king) { g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xE9, 0x9A), Color.FromRgb(0xE0, 0x98, 0x1E), 90), P(0xFFB8740F, .7), G("M-7.4 -49 L-8.6 -59 L-4.2 -54.6 L0 -61 L4.2 -54.6 L8.6 -59 L7.4 -49 Z")); g.DrawEllipse(Mat.S(k), null, new Point(0, -51.8), 1.4, 1.4); return; } g.DrawLine(P(0xFF1C2230, 2.2), new Point(-8, -50), new Point(8, -50)); g.DrawRoundedRectangle(S(0xFF1C2230), null, new Rect(-5, -60, 10, 10), 1.4, 1.4); g.DrawLine(P((uint)(0xFF000000 | k.R << 16 | k.G << 8 | k.B), 2), new Point(-4.4, -52.4), new Point(4.4, -52.4));
        }
        static void Lamp(DrawingContext g, double t) { const double x = 0, y = 0; const int i = 0; double f = 1 + .12 * Math.Sin(t * 3 + i) + .08 * Math.Sin(t * 5 + i); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x70, 0xFF, 0xA8, 0x30), Color.FromArgb(0, 0xFF, 0xA8, 0x30)), null, new Point(x, y - 14), 46 * f, 40 * f); g.DrawGeometry(S(0xFFB5562A), P(0xFFE89A4A, 1.4), Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M{0} {1} Q{2} {3} {4} {1} Q{2} {5} {0} {1} Z", x - 16, y - 6, x, y + 12, x + 16, y - 3))); g.PushTransform(new MatrixTransform(1, 0, .06 * Math.Sin(t + i), f, x, y - 6)); g.DrawGeometry(S(0xFFFFB028), null, G("M0 -17 C5 -9 5 0 0 0 C-5 0 -5 -9 0 -17 Z")); g.DrawGeometry(S(0xFFFFF0B8), null, G("M0 -10 C2.6 -5 2.6 -.6 0 -.6 C-2.6 -.6 -2.6 -5 0 -10 Z")); g.Pop(); }
    }
}
