using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// The season, each in its time of the year by itself: snow that settles on your windows, drawn here; and petals, rain, fireflies, leaves, hearts and festival lamps on the desktop, behind every window, which the desktop page draws (lively\season.js). Clicks go through it. It rests in full screen, on a low battery and when nobody is there.
partial class Season : Window
{
    public static readonly string[] Names = { "Snow", "Petals", "Rain", "Fireflies", "Leaves", "Hearts", "Lamps", "Fireworks" }; public static readonly int[] Looks = { 0x2744, 0x1F338, 0x1F327, 0x2728, 0x1F342, 0x1F497, 0x1FA94, 0x1F386 };
    public static string Mode { get { return Settings.Get("season.mode", "Automatic"); } } public static int Much { get { return (int)Settings.Num("season.much", 1, 0, 2); } }
    static readonly DateTime[] diwali = { new DateTime(2026, 11, 8), new DateTime(2027, 10, 29), new DateTime(2028, 10, 17), new DateTime(2029, 11, 5), new DateTime(2030, 10, 26) };
    // which one it is time for; -1 for none
    internal static int Of(DateTime d) { if (diwali.Any(x => Math.Abs((d.Date - x).TotalDays) <= 3)) return 6; if (d.Month == 2 && d.Day >= 7 && d.Day <= 14) return 5; int m = d.Month; return m == 12 || m <= 2 ? 0 : m <= 4 ? 1 : m == 5 ? 3 : m <= 8 ? 2 : 4; }
    internal static bool Eve(DateTime d) { return d.Month == 12 && d.Day == 31 && d.Hour >= 20 || d.Month == 1 && d.Day == 1 && d.Hour < 2; }
    internal static bool Diwali(DateTime d) { return diwali.Contains(d.Date); }
    internal static bool Festive(DateTime d) { return d.Month == 12 && d.Day >= 10 || d.Month == 1 && d.Day <= 6; }
    // what really falls where you are: snow, rain, or nothing
    internal static int Falls(int code) { return Scene.Rains(code) ? 2 : code >= 71 && code <= 77 || code == 85 || code == 86 ? 0 : -1; }
    internal static int Pick(string mode, DateTime d) { return mode == "Weather" ? Falls(Weather.Code) : mode == "Automatic" ? LightMode.On ? -1 : Of(d) : Array.IndexOf(Names, mode); }

    static Season open; internal static bool Snowing { get { return open != null && open.IsVisible; } }
    static string shown = ""; internal static string OnDesk { get { return shown; } }   // what the desktop page shows of it, or nothing
    static DispatcherTimer look;
    public static void Start() { Settings.Changed += Set_; look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; look.Tick += (s, e) => Set_(); look.Start(); }
    // its windows anew, about three seconds later: after the graphics driver was reset they may have lost their picture
    internal static void Renew() { if (open != null) open.Close(); }
    static void Set_()
    {
        int k = !Settings.Enabled || App.Shooting || !Motions.Any ? -1 : Pick(Mode, DateTime.Now); var ps = System.Windows.Forms.SystemInformation.PowerStatus; if (k >= 0 && (Native.ForegroundIsFullscreen() || Native.IdleSeconds() > 600 && !App.Tracing || LightMode.Sparing && ps.BatteryLifePercent < .25)) k = -1;
        string page = k > 0 ? Names[k] : k == 0 && Mode == "Automatic" && Fireworks.Wanted && Eve(DateTime.Now) && Scene.World != "city" ? "Fireworks" : "";   // on the last night of the year fireworks behind the windows, with the snow; the living city has its own
        if (page != shown) { shown = page; Scene.Paced(); }
        if (open != null && k != 0) { open.Out(); return; } if (k == 0 && open == null) { open = new Season(); open.Closed += (s, e) => open = null; open.Show(); }
    }

    internal const double Dot = 1;   // this window only keeps time; Flurry draws. It must never cover the screen again: it lies over all your windows, and one that has lost its picture, after a graphics driver was reset, turns black
    readonly World world; readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) }; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); double was, scan, drawn; bool going; Flurry flurry;
    Season()
    {
        UI.Overlay(this, true); Title = "Season"; Left = Scr.L; Top = Scr.T; Width = Height = Dot; IsHitTestVisible = false; Content = world = new World(Scr.W, Scr.H, Much, Festive(DateTime.Now)); Opacity = 0; SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        beat.Tick += (s, e) => { double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.1, now - was); was = now; if (now >= scan) { scan = now + .25; world.Tops(Find()); Behind(); } beat.Interval = TimeSpan.FromMilliseconds(Gap(world.Lively, LightMode.Saving, Native.IdleSeconds() > 60));   /* Windows ticks every 15.6 ms: 30 comes after two of them, 33 or 40 only after three */ var p = System.Windows.Forms.Control.MousePosition; world.Much = Much; world.Step(dt, new Point(p.X / Scr.K - Left, p.Y / Scr.K - Top)); if (flurry != null) { flurry.Seen = Opacity; flurry.Begin(); world.Fall(flurry, Scr.K); flurry.End(); } if (now - drawn >= world.Every || Opacity < 1 && !going) { drawn = now; world.InvalidateVisual(); } }; Loaded += (s, e) => { try { flurry = new Flurry(Scr.Px); flurry.Show(); } catch (Exception x) { App.Log("season: " + x.Message); } UI.Animate(this, OpacityProperty, 1, 900); beat.Start(); }; Closed += (s, e) => { beat.Stop(); grabs = new Grab[0]; world.TreeDone(); if (flurry != null) flurry.Dispose(); };
    }
    internal static int Gap(bool lively, bool saving, bool away) { return away ? 55 : lively ? saving ? 30 : 15 : saving ? 55 : 30; }   // away: nobody has touched the PC for a minute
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

    internal static string After(string mode, DateTime d) { int i = Array.IndexOf(Names, mode); return Names[((i < 0 ? Of(d) : i) + 1) % Names.Length]; }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var one = Regex.Match(q, "^seasons? (" + string.Join("|", Names) + "|automatic|weather|off|next)$", RegexOptions.IgnoreCase); if (one.Success) { string n = string.Equals(one.Groups[1].Value, "next", StringComparison.OrdinalIgnoreCase) ? After(Mode, DateTime.Now) : Names.Concat(new[] { "Automatic", "Weather", "Off" }).First(x => string.Equals(x, one.Groups[1].Value, StringComparison.OrdinalIgnoreCase)); int i = Array.IndexOf(Names, n); yield return new Orders.Order { Emoji = i < 0 ? 0x1F4C5 : Looks[i], Text = n == "Off" ? "Seasonal effects off" : n == "Automatic" ? "The season of the calendar" : n == "Weather" ? "The season of your weather" : "Season: " + n.ToLowerInvariant(), Kind = n == "Weather" ? "Rain or snow when it falls where you are, otherwise nothing" : i > 0 ? "On your desktop, behind the windows" : i == 0 ? "On your windows" : "Seasonal effects", Act = () => Settings.Set("season.mode", n) }; }
        foreach (var o in SayFestive(q)) yield return o; if (Regex.IsMatch(q, "^(snow ?)?(plough|plow)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE9CA", Text = "Send the snow plough", Kind = "It clears the bottom of your screen", Act = Plough }; if (Regex.IsMatch(q, "^(seasons?|seasonal( effects?)?|winter|snow on windows|let it snow for good)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE9CA", Text = Mode == "Off" ? "Seasonal effects on" : "Seasonal effects off", Kind = "Snow, petals, rain, leaves and more, by the calendar", Act = () => Settings.Set("season.mode", Mode == "Off" ? "Automatic" : "Off") };
    }

    // ---- the small world: what falls, where it lies, and who stands on it ----
    internal partial class World : FrameworkElement
    {
        const double Cell = 6; class Bit { public double X, Y, U, V, S, P, A, W, Age; public bool Loose, Heavy; }
        class Shelf_ { public Top_ T; public double[] Heap; }
        readonly double w; double h; readonly bool festive; public int Much; readonly List<Bit> all = new List<Bit>(); readonly Dictionary<IntPtr, Shelf_> shelves = new Dictionary<IntPtr, Shelf_>(); readonly Random r = Seed == 0 ? new Random() : new Random(Seed); internal static int Seed; double t, owed; Point hand;
        public World(double w, double h, int much, bool festive) { this.w = w; this.h = h; Much = much; this.festive = festive; int n = Many; for (int i = 0; i < n; i++) all.Add(New(r.NextDouble() * h)); }
        int Many { get { return (int)(78 * (Much == 0 ? .5 : Much == 2 ? 1.8 : 1)); } }
        public int Count { get { return all.Count; } } internal double Lying(IntPtr hw) { Shelf_ s; return shelves.TryGetValue(hw, out s) ? s.Heap.Sum() : 0; } public double Deep(IntPtr hw) { Shelf_ s; return shelves.TryGetValue(hw, out s) ? s.Heap.Max() : 0; }
        Bit New(double y)
        {
            var b = new Bit { X = r.NextDouble() * (w + 160) - 80, Y = y, P = r.NextDouble() * 6.28, A = r.NextDouble() * 360, W = (r.NextDouble() - .5) * 90 };
            double far = r.NextDouble(); b.S = far < .62 ? 1 + r.NextDouble() * .9 : far < .94 ? 2 + r.NextDouble() * 1.4 : 7 + r.NextDouble() * 3; b.V = far < .94 ? 22 + b.S * 15 : 92 + b.S * 5; return b;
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
        }
        static bool Seen(Top_ t, double x) { foreach (var p in t.Seen) if (x >= p[0] && x <= p[1]) return true; return false; }
        const double Full = 6;   // how high it lies at most: a thin layer
        static void Drop(Shelf_ s, double x, double size, double most) { int i = (int)((x - s.T.L) / Cell); for (int d = -2; d <= 2; d++) { int k = i + d; if (k < 0 || k >= s.Heap.Length) continue; double room = Math.Max(0, 1 - s.Heap[k] / most), end = Math.Min(1, Math.Min(k, s.Heap.Length - 1 - k) / 3.0 + .15); s.Heap[k] += size * (d == 0 ? .5 : Math.Abs(d) == 1 ? .32 : .14) * room * end; } }
        public void Step(double dt, Point at)
        {
            t += dt; hand = at; int want = Many; for (int i = all.Count - 1; i >= 0; i--)
            {
                var b = all[i]; b.Age += dt; double y0 = b.Y; double dx = b.X - at.X, dy = b.Y - at.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 96 && d > 1) b.U += dx / d * (1 - d / 96) * 780 * dt;
                b.U *= Math.Pow(.16, dt); b.X += (b.U + Math.Sin(b.Age * .9 + b.P) * 16) * dt; if (b.Heavy) { b.V += (260 - b.V) * dt * 2.6; } b.Y += b.V * dt; b.A += b.W * dt * (1 + .6 * Math.Sin(b.Age * 2 + b.P));
                bool gone = b.Y > h + 30 || b.X < -120 || b.X > w + 120;
                if (!gone && b.Age > .25) foreach (var s in shelves.Values) { double x = b.X; if (x < s.T.L || x > s.T.R || y0 > s.T.Y + 2 || !Seen(s.T, x)) continue; double top = s.T.Y - s.Heap[Math.Min(s.Heap.Length - 1, (int)((x - s.T.L) / Cell))]; if (b.Y < top) continue; Drop(s, x, b.S * (b.Loose ? 2.6 : 1.7), s.T.H == IntPtr.Zero ? Full * 1.3 : Full); gone = true; break; }
                if (gone) { if (b.Loose || all.Count > want) all.RemoveAt(i); else all[i] = New(-14); }
            }
            owed += dt; if (all.Count < want && owed > .05) { owed = 0; all.Add(New(-14)); }
            // snow slides a little until it lies smooth; and now and then somebody builds a snowman
            foreach (var s in shelves.Values) { var a = s.Heap; double left = a[0]; for (int i = 1; i < a.Length - 1; i++) { double mid = a[i]; a[i] += ((left + a[i + 1]) * .5 - mid) * Math.Min(.5, dt * .7); left = mid; } for (int i = 0; i < a.Length; i++) { double most = (s.T.H == IntPtr.Zero ? Full * 1.5 : s.T.Low ? 6 : Full) * (.5 + .16 * Math.Sin(i * .21 + s.T.L) + .1 * Math.Sin(i * .067)), end = Math.Min(1, (Math.Min(i, a.Length - 1 - i) + .6) / 4.0); if (a[i] < most * end) a[i] += dt * (s.T.H == IntPtr.Zero ? .22 : .5) * end; if (s.T.Low && a[i] > 6) a[i] = 6; } } if (Lights) Rope(Math.Min(dt, .034)); Drive(dt); Feast(dt); Play_(dt);
        }

        // ---- drawing ----
        static Brush S(uint c) { return UI.B(c); } static Geometry G(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        static readonly Brush snow = S(0xFFF7FBFF), dim = S(0x9CF4F9FF), under = S(0x26304870), blue = Mat.Down(Color.FromRgb(255, 255, 255), Color.FromRgb(214, 230, 250)); static readonly Brush[] pinks = { S(0xF0FFC2D6), S(0xF0FFD9E6), S(0xF0FFAFC9), S(0xF0FFE9F0) }, golds = { S(0xF2E8833A), S(0xF2D9552B), S(0xF2F0B13C), S(0xF2A9512A) }, reds = { S(0xF0FF5C8A), S(0xF0FF8FB0), S(0xF0FF3D6E), S(0xF0FFB3CB) }; static readonly Pen drop = P(0x66BFD9FF, 1.3), wet = P(0x99DCEBFF, 1), vein = P(0x60502010, .9);
        static Pen P(uint c, double w) { var p = new Pen(S(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        protected override void OnRender(DrawingContext g)
        {
            foreach (var s in shelves.Values)
            {
               
            }
        }
        // what falls, as ready-made pictures: each is drawn once and then only copied
        readonly Dictionary<int, Flurry.Sprite> made = new Dictionary<int, Flurry.Sprite>(); Flurry.Sprite Of(int key, double half, double k, Action<DrawingContext> draw) { Flurry.Sprite s; if (!made.TryGetValue(key, out s)) { if (kept > 7000000) { made.Clear(); kept = 0; } made[key] = s = Flurry.Make(half, k, draw); kept += s.W * s.H; } return s; } long kept;   // pixels
        bool Lights { get { return festive && shelves.Count > 0 && !Native.IsZoomed(Native.GetForegroundWindow()); } }
        int lightBeat; public void Fall(Flurry f, double k)
        {
            var sw = App.Tracing ? System.Diagnostics.Stopwatch.StartNew() : null; if (Lights && rx != null) f.Strip(Lively || Media.Playing || t < lit0 + 8 || lightBeat++ % 3 == 0, () => Lights_(f, k)); Lap(sw, 1); Ground(f, k); Lap(sw, 0);
            foreach (var b in all)
            {
                double x = b.X * k, y = b.Y * k; if (b.S > 6 && !b.Loose) { int z = (int)b.S; f.Put(Of(-700 - z, z * 1.5 + 2, k, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x78, 255, 255, 255), Color.FromArgb(0, 235, 245, 255)), null, new Point(), z * 1.5, z * 1.5)), x, y, 1); }   // close to the eye: large and soft
                else { int z = (int)Math.Round(b.S * 2.5), sx = (int)((x - Math.Floor(x)) * 3), sy = (int)((y - Math.Floor(y)) * 3); double q = z / 2.5; f.Put(Of(z * 9 + sx * 3 + sy, q + 2, k, g => { g.PushTransform(new TranslateTransform((sx / 3.0 - .33) / k, (sy / 3.0 - .33) / k)); g.DrawEllipse(under, null, new Point(0, .7), q + .7, q + .7); g.DrawEllipse(q > 2.6 ? snow : dim, null, new Point(), q, q); g.Pop(); }), Math.Floor(x) + .5, Math.Floor(y) + .5, 1); }
            }
            Lap(sw, 2); Festive_(f, k); Lap(sw, 3); Truck_(f, k); Toys_(f, k); Lap(sw, 4); if (sw != null && ++laps == 200) { App.Log("season ms a picture: ground, lights, flakes, ice and tree, toys = " + string.Join(" / ", lap.Select(q => (q / 200).ToString("0.00")))); laps = 0; Array.Clear(lap, 0, 5); }
        }
        readonly double[] lap = new double[5]; int laps; void Lap(System.Diagnostics.Stopwatch sw, int i) { if (sw == null) return; lap[i] += sw.Elapsed.TotalMilliseconds; sw.Restart(); }
        // how often what lies there has to be drawn again
        public double Every { get { return 1e9; } }
        // the snowman, his feet at 0, 0; w: how far his arm and scarf have waved, 0 to 1
        static void Snowman_(DrawingContext g, double w, bool king = false)
        {
            double t = w * 6.2832; var rim = P(0x338098C0, 1);
            var twig = P(0xFF7A5232, 1.8); g.DrawLine(twig, new Point(-9, -27), new Point(-21, -35)); g.DrawLine(twig, new Point(-17, -32), new Point(-20, -29)); g.DrawLine(twig, new Point(9, -27), new Point(21, -36 + 3 * Math.Sin(t * 2))); g.DrawEllipse(blue, rim, new Point(0, -10), 14, 12); g.DrawEllipse(blue, rim, new Point(0, -28), 10.5, 9.5); g.DrawEllipse(blue, rim, new Point(0, -43), 8, 7.6);
            var k = Theme.Accent; if (Math.Max(k.R, Math.Max(k.G, k.B)) - Math.Min(k.R, Math.Min(k.G, k.B)) < 40) k = Color.FromRgb(0xE2, 0x3B, 0x4B); var scarf = new Pen(Mat.S(k), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; g.DrawLine(scarf, new Point(-7.4, -36), new Point(7.4, -36)); g.DrawLine(scarf, new Point(5, -35), new Point(7.5, -26 + Math.Sin(t))); foreach (int q in new[] { -1, 1 }) g.DrawEllipse(S(0xFF1C2230), null, new Point(q * 2.9, -44.6), 1.15, 1.3); g.DrawGeometry(S(0xFFFF8A2B), null, G("M0 -43.4 L7 -41.6 L0 -41.2 Z")); foreach (double q in new[] { -31.0, -26 }) g.DrawEllipse(S(0xFF1C2230), null, new Point(0, q), 1.1, 1.1); if (king) { g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xE9, 0x9A), Color.FromRgb(0xE0, 0x98, 0x1E), 90), P(0xFFB8740F, .7), G("M-7.4 -49 L-8.6 -59 L-4.2 -54.6 L0 -61 L4.2 -54.6 L8.6 -59 L7.4 -49 Z")); g.DrawEllipse(Mat.S(k), null, new Point(0, -51.8), 1.4, 1.4); return; } g.DrawLine(P(0xFF1C2230, 2.2), new Point(-8, -50), new Point(8, -50)); g.DrawRoundedRectangle(S(0xFF1C2230), null, new Rect(-5, -60, 10, 10), 1.4, 1.4); g.DrawLine(P((uint)(0xFF000000 | k.R << 16 | k.G << 8 | k.B), 2), new Point(-4.4, -52.4), new Point(4.4, -52.4));
        }
    }
}
