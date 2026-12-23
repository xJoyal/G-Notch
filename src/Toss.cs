using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Throw a window: let go of it while your hand still moves, and it glides on, slows down and bounces softly off the edges of the screen. A click stops it.
static class Toss
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags); [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    static IntPtr hook, held; static Shield.WinEventProc proc; static Native.RECT first; static readonly List<double[]> path = new List<double[]>(); static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    static readonly DispatcherTimer watch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(12) }; static SpringRun run; static double x, y, u, v; static int w, h; static System.Drawing.Rectangle room;
    public static bool On { get { return Settings.Enabled && Settings.Bool("toss.on", false); } }
    public static void Start() { watch.Tick += (s, e) => Look(); run = new SpringRun(Step); Settings.Changed += Sync; Sync(); }
    static void Sync()
    {
        if (On == (hook != IntPtr.Zero)) return; if (!On) { UnhookWinEvent(hook); hook = IntPtr.Zero; return; }
        proc = (a, ev, win, obj, child, th, t) => { if (obj != 0) return; if (ev == 10) { run.Stop(); held = win; Native.GetWindowRect(win, out first); path.Clear(); watch.Start(); } else Let(win); }; hook = Shield.SetWinEventHook(10, 11, IntPtr.Zero, proc, 0, 0, 2); if (hook == IntPtr.Zero) App.Log("toss: no window events");
    }
    static void Look() { var p = System.Windows.Forms.Control.MousePosition; path.Add(new[] { clock.Elapsed.TotalSeconds, p.X, p.Y }); if (path.Count > 40) path.RemoveAt(0); if (path.Count > 2 && (GetAsyncKeyState(1) & 0x8000) == 0 && path[path.Count - 1][0] - path[0][0] > 3) watch.Stop(); }
    // how fast the hand was over its last tenth of a second, in pixels a second
    internal static Vector Speed(IList<double[]> p, double now) { var l = p.Where(q => now - q[0] < .1).ToList(); if (l.Count < 3) return new Vector(); var a = l[0]; var b = l[l.Count - 1]; double t = b[0] - a[0]; return t < .02 ? new Vector() : new Vector((b[1] - a[1]) / t, (b[2] - a[2]) / t); }
    static void Let(IntPtr win)
    {
        Look(); watch.Stop(); if (App.Tracing) App.Log("toss: let go, same " + (win == held)); if (win != held || !Motions.Full) return; Native.RECT r; if (!Native.GetWindowRect(win, out r) || Native.IsZoomed(win) || r.Right - r.Left != first.Right - first.Left || r.Bottom - r.Top != first.Bottom - first.Top) return;   // resized, or laid into a corner by Windows
        var s = Speed(path, clock.Elapsed.TotalSeconds); double k = Scr.K; if (App.Tracing) App.Log("toss: " + (int)s.X + "," + (int)s.Y + " from " + path.Count + " looks, the last " + (path.Count > 1 ? ((path[path.Count - 1][0] - path[path.Count - 2][0]) * 1000).ToString("0") : "?") + " ms apart"); if (s.Length < 1100 * k) return; if (s.Length > 5200 * k) s *= 5200 * k / s.Length; room = System.Windows.Forms.Screen.FromHandle(win).WorkingArea; x = r.Left; y = r.Top; w = r.Right - r.Left; h = r.Bottom - r.Top; u = s.X * .8; v = s.Y * .8; run.Go();
    }
    // one axis: where it is, how fast, how long it is, and between which edges it may be; true when it hit one
    internal static bool Move(ref double at, ref double speed, double size, double lo, double hi, double dt)
    {
        at += speed * dt; speed *= Math.Exp(-2.7 * dt); double far = Math.Max(lo, hi - size), near = Math.Min(lo, hi - size); if (at < near && speed < 0) { at = near; speed *= -.5; return true; } if (at > far && speed > 0) { at = far; speed *= -.5; return true; } return false;
    }
    static bool Step(double dt)
    {
        if ((GetAsyncKeyState(1) & 0x8000) != 0 || !Native.IsWindowVisible(held) || Native.IsIconic(held) || Native.IsZoomed(held)) return false; double su = u, sv = v; const double Edge = 7; bool a = Move(ref x, ref u, w, room.Left - Edge, room.Right + Edge, dt), b = Move(ref y, ref v, h, room.Top, room.Bottom + Edge, dt); SetWindowPos(held, IntPtr.Zero, (int)Math.Round(x), (int)Math.Round(y), 0, 0, 0x4015);
        if (a && Math.Abs(su) > 700) Season.Bump(su > 0 ? x + w : x, y + h / 2, Math.Abs(su)); if (b && Math.Abs(sv) > 700) Season.Bump(x + w / 2, sv > 0 ? y + h : y, Math.Abs(sv)); return Math.Abs(u) + Math.Abs(v) > 34;
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(throw|toss|fling)( windows?)?$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE7C2", Text = Settings.Bool("toss.on", false) ? "Windows stay where you drop them" : "Throw windows", Kind = "Let go while moving, and a window glides and bounces", Act = () => Settings.Set("toss.on", !Settings.Bool("toss.on", false)) }; }
}

partial class Season
{
    // a thrown window hit an edge there (in pixels): a puff of snow
    public static void Bump(double x, double y, double speed) { if (open != null && open.kind == 0) open.world.Knock(x / Scr.K - Scr.L, y / Scr.K - Scr.T, speed); }
    internal partial class World { internal void Knock(double x, double y, double speed) { Puff(x, y, 14 + (int)(speed / 90), 120 + speed * .08); shake = Math.Min(1, shake + speed / 7000); } }
}

// Something follows your cursor: a comet, stardust, a ribbon, bubbles or snow. Nothing is drawn while it rests.
class CursorTrail
{
    public static readonly string[] Names = { "Off", "Comet", "Stardust", "Ribbon", "Bubbles", "Snow" }; public static int Kind { get { return (int)Settings.Num("trail.kind", 0, 0, Names.Length - 1); } }
    class Bit { public double X, Y, U, V, Age, Life, S, P; public bool B; } static readonly DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Render); static Flurry f; static readonly List<Bit> all = new List<Bit>(); static readonly Dictionary<int, Flurry.Sprite> made = new Dictionary<int, Flurry.Sprite>(); static readonly List<double[]> been = new List<double[]>(); static readonly double[] rx = new double[22], ry = new double[22]; static readonly Random r = new Random(); static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); static double was, lx = double.NaN, ly, still; static int kind; static bool shown, pressed; static Color a, b;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    public static void Start() { t.Tick += (s, e) => { try { Beat_(); } catch (Exception x) { App.Log("trail: " + x.Message); Rest(); t.Stop(); } }; Settings.Changed += Sync; Theme.Changed += () => { made.Clear(); Colours_(); }; Sync(); }
    static void Colours_() { a = Theme.Accent; double hi = Math.Max(a.R, Math.Max(a.G, a.B)), lo = Math.Min(a.R, Math.Min(a.G, a.B)); if (hi - lo < 28) a = Color.FromRgb(0x6F, 0xB8, 0xFF); b = Color.FromRgb((byte)((a.G + 255) / 2), (byte)(a.R / 2 + 60), a.B > 200 ? a.B : (byte)(255 - a.B / 3)); }
    static void Sync() { int k = Settings.Enabled && !App.Shooting && Motions.Any ? Kind : 0; if (k == kind) return; kind = k; made.Clear(); all.Clear(); been.Clear(); Colours_(); if (k == 0) { t.Stop(); Rest(); if (f != null) { f.Dispose(); f = null; } } else { t.Interval = TimeSpan.FromMilliseconds(60); t.Start(); } }
    static void Rest() { shown = false; if (f != null) f.Hide(); }
    internal static int Many(int kind, double moved) { return kind == 2 ? (int)Math.Min(9, moved / 9) : kind == 4 ? (int)Math.Min(3, moved / 34) : kind == 5 ? (int)Math.Min(6, moved / 14) : 0; }
    static void Beat_()
    {
        double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.05, now - was); was = now; var p = System.Windows.Forms.Control.MousePosition; double k = Scr.K, x = p.X / k - Scr.L, y = p.Y / k - Scr.T; if (double.IsNaN(lx)) { lx = x; ly = y; for (int i = 0; i < rx.Length; i++) { rx[i] = x; ry[i] = y; } } double dx = x - lx, dy = y - ly, moved = Math.Sqrt(dx * dx + dy * dy); bool down = (GetAsyncKeyState(1) & 0x8000) != 0, click = down && !pressed; pressed = down;
        if (moved < .5 && !click && !shown) return; if (!shown) { if (Native.ForegroundIsFullscreen()) { lx = x; ly = y; return; } if (f == null) f = new Flurry(Scr.Px); f.Show(); shown = true; still = 0; t.Interval = TimeSpan.FromMilliseconds(15); for (int i = 0; i < rx.Length; i++) { rx[i] = lx; ry[i] = ly; } }
        if (kind == 1 && moved > 0) { int n = Math.Max(1, (int)(moved / 4)); for (int i = 1; i <= n; i++) been.Add(new[] { lx + dx * i / n, ly + dy * i / n, now }); } int more = Many(kind, moved); for (int i = 0; i < more && all.Count < 160; i++) { double q = r.NextDouble(); all.Add(new Bit { X = lx + dx * q + (r.NextDouble() - .5) * 8, Y = ly + dy * q + (r.NextDouble() - .5) * 8, U = dx * 1.4 + (r.NextDouble() - .5) * 46, V = kind == 4 ? -30 - 40 * r.NextDouble() : kind == 5 ? 26 + 30 * r.NextDouble() : dy * 1.2 + (r.NextDouble() - .5) * 40, Life = kind == 4 ? 1.5 : kind == 5 ? 1.7 : .55 + .5 * r.NextDouble(), S = kind == 4 ? 4 + 7 * r.NextDouble() : kind == 5 ? 3 + 3.5 * r.NextDouble() : 2 + 3 * r.NextDouble(), P = r.NextDouble() * 6, B = r.Next(2) == 0 }); }
        if (click) for (int i = 0; i < 16; i++) { double g = i * .3927, v = 90 + 130 * r.NextDouble(); all.Add(new Bit { X = x, Y = y, U = Math.Cos(g) * v, V = Math.Sin(g) * v, Life = .45 + .25 * r.NextDouble(), S = kind == 4 ? 5 : 3, P = g, B = i % 2 == 0 }); } lx = x; ly = y;
        f.Seen = 1; f.Begin(); bool busy = false;
        if (kind == 1) { been.RemoveAll(q => now - q[2] > .34); foreach (var q in been) { double old = (now - q[2]) / .34, z = 1 - old; f.Put(Spot(old > .5 ? b : a, 2.2 + 5 * z), q[0] * k, q[1] * k, z * z * .55); } busy |= been.Count > 0; }
        if (kind == 3) { double far = 0; rx[0] = x; ry[0] = y; for (int i = 1; i < rx.Length; i++) { double go = Math.Min(1, dt * (34 - i * .7)); rx[i] += (rx[i - 1] - rx[i]) * go; ry[i] += (ry[i - 1] - ry[i]) * go; far += Math.Abs(rx[i] - rx[i - 1]) + Math.Abs(ry[i] - ry[i - 1]); } if (far > 3) { busy = true; for (int i = 1; i < rx.Length; i++) { double ex = rx[i] - rx[i - 1], ey = ry[i] - ry[i - 1], l = Math.Sqrt(ex * ex + ey * ey); int n = Math.Max(1, (int)(l / 2.5)); double nx = l > .1 ? -ey / l : 0, ny = l > .1 ? ex / l : 0; for (int j = 0; j < n; j++) { double q = (i - 1 + (double)j / n) / rx.Length, sway = 5 * q * Math.Sin(q * 13 - now * 9), z = 1 - q; foreach (int side in new[] { -1, 1 }) f.Put(Spot(side < 0 ? a : b, 1.4 + 2.6 * z), (rx[i - 1] + ex * j / n + nx * (sway + side * 2.4 * z)) * k, (ry[i - 1] + ey * j / n + ny * (sway + side * 2.4 * z)) * k, z * .8); } } } }
        for (int i = all.Count - 1; i >= 0; i--) { var q = all[i]; q.Age += dt; if (q.Age > q.Life) { all.RemoveAt(i); continue; } double z = q.Age / q.Life; q.U *= Math.Pow(.12, dt); if (kind == 2) q.V += 150 * dt; q.X += (q.U + (kind == 4 || kind == 5 ? 14 * Math.Sin(q.Age * 5 + q.P) : 0)) * dt; q.Y += q.V * dt; double o = Math.Min(1, (1 - z) * 2.2) * (kind == 2 ? .55 + .45 * Math.Sin(q.Age * 22 + q.P) : 1); f.Put(kind == 4 ? Bubble(q.S * (.8 + .3 * z)) : kind == 5 ? Flake(q.S) : Star(q.B ? a : b, q.S * (1.2 - .6 * z)), q.X * k, q.Y * k, Math.Max(0, o)); } busy |= all.Count > 0; f.End();
        still = busy ? 0 : still + dt; if (still > .25) { Rest(); t.Interval = TimeSpan.FromMilliseconds(60); }
    }
    static Flurry.Sprite Of(int key, double half, Action<DrawingContext> draw) { Flurry.Sprite s; if (!made.TryGetValue(key, out s)) made[key] = s = Flurry.Make(half, Scr.K, draw); return s; }
    static Flurry.Sprite Spot(Color c, double z) { int n = Math.Max(2, (int)(z * 2)); return Of(1000 + n * 2 + (c == a ? 0 : 1), n * .5 + 1, g => g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(235, (byte)((c.R + 255) / 2), (byte)((c.G + 255) / 2), (byte)((c.B + 255) / 2)), 0), new GradientStop(Color.FromArgb(150, c.R, c.G, c.B), .45), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) }), null, new Point(), n * .5, n * .5)); }
    static Flurry.Sprite Star(Color c, double z) { int n = Math.Max(2, (int)(z * 2)); double q = n * .5; return Of(3000 + n * 2 + (c == a ? 0 : 1), q * 2 + 1, g => { g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(), q * 1.9, q * 1.9); g.PushTransform(new ScaleTransform(q / 5, q / 5)); g.DrawGeometry(Brushes.White, null, Geometry.Parse("M0 -7 Q.8 -.8 7 0 Q.8 .8 0 7 Q-.8 .8 -7 0 Q-.8 -.8 0 -7 Z")); g.Pop(); }); }
    static Flurry.Sprite Bubble(double z) { int n = Math.Max(2, (int)z); return Of(5000 + n, n + 2, g => { g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(10, 255, 255, 255), .5), new GradientStop(Color.FromArgb(90, a.R, a.G, a.B), .9), new GradientStop(Color.FromArgb(150, b.R, b.G, b.B), 1) }), new Pen(Mat.S(Color.FromArgb(150, 255, 255, 255)), .8), new Point(), n, n); g.DrawEllipse(Mat.S(Color.FromArgb(210, 255, 255, 255)), null, new Point(-n * .36, -n * .4), n * .2, n * .14); }); }
    static Flurry.Sprite Flake(double z) { int n = Math.Max(2, (int)z); return Of(7000 + n, n + 2, g => { var p = new Pen(Mat.S(Color.FromArgb(235, 246, 251, 255)), Math.Max(.8, n * .2)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; for (int i = 0; i < 6; i++) { g.PushTransform(new RotateTransform(i * 60)); g.DrawLine(p, new Point(), new Point(0, -n)); g.DrawLine(p, new Point(0, -n * .6), new Point(n * .28, -n * .88)); g.DrawLine(p, new Point(0, -n * .6), new Point(-n * .28, -n * .88)); g.Pop(); } }); }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^(?:cursor )?trail(?: (off|comet|stardust|ribbon|bubbles|snow))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; if (m.Groups[1].Success) { int n = Array.FindIndex(Names, x => x.Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)); yield return new Orders.Order { Glyph = "\uE962", Text = n == 0 ? "No cursor trail" : "Cursor trail: " + Names[n], Kind = "Follows your cursor", Act = () => Settings.Set("trail.kind", n) }; yield break; } for (int i = 0; i < Names.Length; i++) { int n = i; if (n != Kind) yield return new Orders.Order { Glyph = "\uE962", Text = n == 0 ? "No cursor trail" : "Cursor trail: " + Names[n], Kind = "Follows your cursor", Act = () => Settings.Set("trail.kind", n) }; } }
}
