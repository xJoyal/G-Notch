using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Germu types along at the edge of the screen: she reaches for the key you press, and it jumps up as a small cap; she moves her mouse with yours. Drag her anywhere; not in full screen.
// What a key says is shown and forgotten, never kept. In password fields, and for everyone who sees your screen through a share or a recording, the caps carry a paw print (see Secret and Letters).
class Paws : Window
{
    const double W = 276, H = 226; static Paws her; static volatile bool on; static readonly bool[] held = new bool[256];
    public static bool On { get { return Settings.Bool("pet.paws", false); } }
    public static void Start() { Settings.Changed += Set_; Set_(); }
    static void Set_() { on = On && Settings.Enabled && !App.Shooting; if (on && her == null) { her = new Paws(); her.Closed += (s, e) => her = null; her.Show(); } else if (!on && her != null) her.Go_(); }
    public static bool Live { get { return on && her != null; } }
    // from the keyboard hook, for every key: only queues
    public static void Key(int vk, bool press) { if (!on || her == null || vk < 0 || vk > 255 || vk >= 0xAD && vk <= 0xB7 || held[vk] == press) return; held[vk] = press; if (press) Secret.Ask(vk, (v, hide) => her_(p => p.Tap(v, true, hide))); else her_(p => p.Tap(vk, false, true)); }
    static void her_(Action<Paws> act) { var h = her; if (h != null) h.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (her != null && !her.going) act(her); })); }
    // from the mouse hook: a button or the wheel
    public static void Mouse(int msg, int turn) { if (!Live) return; int b = msg == 0x201 ? 1 : msg == 0x204 ? 2 : msg == 0x207 ? 3 : msg == 0x20A ? turn > 0 ? 4 : 5 : msg == 0x202 || msg == 0x205 || msg == 0x208 ? -1 : 0; if (b == 0) return; if (b == 1) Secret.Forget(); her_(p => p.Press(b)); }

    readonly Bongo she = new Bongo(); readonly Letters letters; readonly DispatcherTimer life = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }, eye = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; System.Drawing.Point at; readonly Queue<DateTime> taps = new Queue<DateTime>(); DateTime last = DateTime.Now, wink = DateTime.Now; bool going;
    Paws()
    {
        UI.Overlay(this, true); Title = "Germu's paws"; Width = W; Height = H; double k = Settings.Num("paws.size", 1, .7, 1.6); Width *= k; Height *= k; Left = Scr.L + Settings.Num("paws.x", .84, 0, .98) * Scr.W; Top = Scr.T + Settings.Num("paws.y", .80, 0, .96) * Scr.H; Left = Math.Min(Left, Scr.R - Width); Top = Math.Min(Top, Scr.B - Height);
        var hold = new Border { Width = W, Height = H, Background = Mat.S(Color.FromArgb(1, 0, 0, 0)), Cursor = Cursors.Hand }; Content = new Viewbox { Child = new Canvas { Width = W, Height = H, Children = { hold, she } } };
        hold.MouseLeftButtonDown += (s, e) => { double x = Left, y = Top; try { DragMove(); } catch (InvalidOperationException) { } if (Math.Abs(Left - x) + Math.Abs(Top - y) > 4) Settings.Set("paws.x", Math.Max(0, (Left - Scr.L) / Scr.W).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), "paws.y", Math.Max(0, (Top - Scr.T) / Scr.H).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)); else { last = DateTime.Now; glad = DateTime.Now.AddSeconds(2.6); Look(); } };
        hold.MouseRightButtonUp += (s, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K).Header("Germu's paws"); foreach (var z in new[] { Tuple.Create("Small", "0.8"), Tuple.Create("Medium", "1"), Tuple.Create("Large", "1.35") }) { var q = z; m.Item("\uE8A3", q.Item1, () => { Settings.Set("paws.size", q.Item2); double f = double.Parse(q.Item2, System.Globalization.CultureInfo.InvariantCulture); double r = Left + Width, b = Top + Height; Width = W * f; Height = H * f; Left = r - Width; Top = b - Height; }); } m.Line().Item("\uE711", "Put them away", () => Settings.Set("pet.paws", false)).Show(); };
        life.Tick += (s, e) => Look(); letters = new Letters(this, she); LocationChanged += (s, e) => letters.Follow(); SizeChanged += (s, e) => letters.Follow();
        at = System.Windows.Forms.Control.MousePosition; eye.Tick += (s, e) => Watch();
        Loaded += (s, e) => { letters.Show(); letters.Follow(); eye.Start(); Look(); life.Start(); if (Motions.Any) { Opacity = 0; UI.Animate(this, OpacityProperty, 1, 200); she.Rise(); } }; Closed += (s, e) => { life.Stop(); eye.Stop(); letters.Close(); };
    }
    DateTime glad; Mood mood;
    // how she feels while you type: quick makes her glad, a long rest makes her sleep
    internal static Mood Feels(double perSecond, double rest) { return rest > 45 ? Mood.Sleep : perSecond > 5.5 ? Mood.Happy : Mood.Idle; }
    void Look()
    {
        bool full = Native.ForegroundIsFullscreen(); var v = full ? Visibility.Hidden : Visibility.Visible; if (Visibility != v) { Visibility = v; letters.Visibility = v; } if (full) return; var now = DateTime.Now; while (taps.Count > 0 && (now - taps.Peek()).TotalSeconds > 2) taps.Dequeue();
        var m = now < glad ? Mood.Love : Feels(taps.Count / 2.0, (now - last).TotalSeconds); if (m == Mood.Idle && now > wink) { m = Mood.Blink; wink = now.AddSeconds(3 + now.Millisecond / 400.0); } if (m == mood && m != Mood.Idle && m != Mood.Blink) return; mood = m; she.Show(m);
    }
    void Tap(int vk, bool press, bool hide) { if (!IsVisible) return; if (press) { last = DateTime.Now; taps.Enqueue(last); if (mood == Mood.Sleep) Look(); } she.Key(vk, press, hide); }
    void Press(int b) { if (!IsVisible) return; if (b > 0) { last = DateTime.Now; if (mood == Mood.Sleep) Look(); } she.Click(b); }
    int still; void Watch()
    {
        if (!IsVisible) return; var p = System.Windows.Forms.Control.MousePosition; if (p == at) { if (++still == 40) eye.Interval = TimeSpan.FromMilliseconds(120); return; }
        if (still > 39) eye.Interval = TimeSpan.FromMilliseconds(30); var b = Scr.Px; she.Point((p.X - b.X) / (double)b.Width, (p.Y - b.Y) / (double)b.Height, p.X - at.X, p.Y - at.Y, still > 20); still = 0; at = p; last = DateTime.Now; if (mood == Mood.Sleep) Look();
    }
    // four moments for a look: typing, a click, moving the mouse, a password
    internal static void Pictures(string dir, Action<Window, double, string> snap)
    {
        var acts = new Action<Bongo>[] { b => { b.Key('G', true, false); b.Pose(.2); b.Key('G', false, true); b.Key('E', true, false); b.Pose(.14); b.Key('K', true, false); b.Pose(.12); }, b => { b.Click(1); b.Pose(.2); }, b => { b.Point(.9, .3, 9, 1, true); b.Pose(.25); }, b => { b.Key('S', true, true); b.Pose(.15); b.Key(0x0D, true, false); b.Pose(.2); } };
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Background = Mat.S(Color.FromRgb(0x2A, 0x30, 0x44)) }; foreach (var act in acts) { var b = new Bongo { Says = true }; var over = new Letters.Face { Width = 276, Height = 226 }; over.Draw = c => b.Pops(c, true); b.Over = over; b.Show(Mood.Idle); act(b); g.Children.Add(new Grid { Children = { b, over }, Margin = new Thickness(8) }); }
        snap(new Window { Content = g, WindowStyle = WindowStyle.None }, 1168, System.IO.Path.Combine(dir, "paws.png"));
    }
    void Go_() { if (going) return; going = true; if (!Motions.Any) { Close(); return; } var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }

    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(germu(?:'s)? )?(paws|bongo( cat)?|typing pet)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE765", Text = On ? "Put Germu's paws away" : "Let Germu type along", Kind = "She presses the keys you press and moves her mouse with yours", Act = () => Settings.Set("pet.paws", !On) }; }
}

// May this key be shown? Asked away from the keyboard hook, before anything appears: not in a password field, and not when Windows does not say what is in front.
static class Secret
{
    static readonly System.Collections.Concurrent.BlockingCollection<Tuple<int, Action<int, bool>>> keys = new System.Collections.Concurrent.BlockingCollection<Tuple<int, Action<int, bool>>>(); static bool runs; static volatile int asked = -100000; static bool hide = true; static IntPtr front;
    public static void Forget() { asked = Environment.TickCount - 100000; }
    public static void Ask(int vk, Action<int, bool> then) { if (!runs) { runs = true; new System.Threading.Thread(Run) { IsBackground = true, Name = "germu types" }.Start(); } keys.Add(Tuple.Create(vk, then)); }
    static void Run()
    {
        foreach (var k in keys.GetConsumingEnumerable())
        {
            var w = Native.GetForegroundWindow(); if (w != front || unchecked(Environment.TickCount - asked) > 400) { front = w; hide = Hidden(); asked = Environment.TickCount; }
            k.Item2(k.Item1, hide); if (k.Item1 == 0x09 || k.Item1 == 0x0D || k.Item1 == 0x1B) Forget();   // Tab and Enter may lead into another field
        }
    }
    static bool Hidden()
    {
        try { var t = System.Threading.Tasks.Task.Run(() => { var e = System.Windows.Automation.AutomationElement.FocusedElement; return e == null || e.Current.IsPassword; }); return !t.Wait(180) || t.Result; } catch (Exception) { return true; }
    }
}

// The same place as Germu's window, only for the letters on her caps. Windows leaves this window out of every share, screenshot and recording: there the caps underneath show, with a paw print.
class Letters : Window
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how); readonly Window her; readonly Bongo she;
    public Letters(Window her, Bongo she)
    {
        this.her = her; this.she = she; UI.Overlay(this, true); Title = "Germu's letters"; IsHitTestVisible = false; var face = new Face { Width = she.Width, Height = she.Height }; she.Over = face; Content = new Viewbox { Child = face };
        SourceInitialized += (s, e) => { var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; Native.MakeClickThrough(h); she.Says = SetWindowDisplayAffinity(h, 0x11); };   // an older Windows cannot leave it out: then only paw prints
        face.Draw = g => she.Pops(g, true);
    }
    public void Follow() { Left = her.Left; Top = her.Top; Width = her.Width; Height = her.Height; }
    public class Face : FrameworkElement { public Action<DrawingContext> Draw; protected override void OnRender(DrawingContext g) { if (Draw != null) Draw(g); } }
}

// Germu from head to paws at a keyboard with a mouse beside it, 276 x 226
class Bongo : Canvas
{
    const double W = 276, H = 226, BX = 22, BY = 164, U = 14.9, RH = 9.2, MX = 238, MY = 187;
    readonly Pup pup = new Pup { Width = 118, Height = 97.3, Solid = true }; readonly Letters.Face back = new Letters.Face { Width = W, Height = H }, front = new Letters.Face { Width = W, Height = H }; readonly TranslateTransform bob = new TranslateTransform(); readonly SpringRun run;
    public FrameworkElement Over; public bool Says; Color line = Color.FromRgb(0xC9, 0xF0, 0xFA), glow = Color.FromRgb(0x4F, 0xC3, 0xF0);
    // one thing on a spring, in two directions
    class Arm { public double X, Y, VX, VY, TX, TY, Down, VD, TD; }
    readonly Arm left = new Arm { X = 66, Y = 166, TX = 66, TY = 166 }, right = new Arm { X = 156, Y = 166, TX = 156, TY = 166 }, mouse = new Arm { X = MX, Y = MY, TX = MX, TY = MY }; readonly double[] lit = new double[80]; double yb, vb, tail, wag, clock, onMouse, held1, held2, wheel, idleL = 9, idleR = 9;
    class Pop { public int Vk, Button; public string Cap; public bool Hide; public double T, X, Y, Lean, Drift; } readonly List<Pop> pops = new List<Pop>();
    internal struct Cell { public int Vk; public double X, W; public int Row; }
    internal static readonly Cell[] Cells = Board();
    static Cell[] Board()
    {
        var l = new List<Cell>(); double x = 0; int row = 0; Action<int, double> k = (vk, w) => { l.Add(new Cell { Vk = vk, X = x, W = w, Row = row }); x += w; }; Action<string> many = s => { foreach (char c in s) k(c, 1); };
        many("1234567890"); k(0x08, 1.7); x = 0; row = 1; k(0x09, 1.3); many("QWERTYUIOP"); x = 0; row = 2; k(0x14, 1.6); many("ASDFGHJKL"); k(0x0D, 1.1); x = 0; row = 3; k(0xA0, 2.1); many("ZXCVBNM"); k(0xBC, 1); k(0xBE, 1); k(0xA1, .6); x = 0; row = 4; k(0xA2, 1.4); k(0x5B, 1.1); k(0xA4, 1.1); k(0x20, 5); k(0xA5, 1.1); k(0xA3, 2); return l.ToArray();
    }
    // where a key lies; one that is not drawn goes where the hand would reach for it
    internal static int CellOf(int vk) { int i = Array.FindIndex(Cells, c => c.Vk == vk); if (i >= 0) return i; double at = TypeSound.Place(vk) * 11.5; int row = vk >= 0x70 && vk <= 0x7B || vk == 0x1B ? 0 : vk >= 0x25 && vk <= 0x28 ? 4 : 2; double best = 99; for (int n = 0; n < Cells.Length; n++) if (Cells[n].Row == row) { double d = Math.Abs(Cells[n].X + Cells[n].W / 2 - at); if (d < best) { best = d; i = n; } } return i; }
    static Rect Place(Cell c) { double lean = (4 - c.Row) * 1.5; double k = (174 - lean * 2) / 11.7; return new Rect(BX + 4 + lean + c.X * k + .7, BY + 4 + c.Row * RH, c.W * k - 1.4, RH - 1.9); }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint how);
    static readonly Dictionary<int, string> names = new Dictionary<int, string> { { 0x08, "\u232B" }, { 0x09, "Tab" }, { 0x0D, "Enter" }, { 0x13, "Pause" }, { 0x14, "Caps" }, { 0x1B, "Esc" }, { 0x20, "Space" }, { 0x21, "Page up" }, { 0x22, "Page down" }, { 0x23, "End" }, { 0x24, "Home" }, { 0x25, "\u2190" }, { 0x26, "\u2191" }, { 0x27, "\u2192" }, { 0x28, "\u2193" }, { 0x2C, "PrtSc" }, { 0x2D, "Ins" }, { 0x2E, "Del" }, { 0x5B, "Win" }, { 0x5C, "Win" }, { 0x5D, "Menu" }, { 0xA0, "Shift" }, { 0xA1, "Shift" }, { 0xA2, "Ctrl" }, { 0xA3, "Ctrl" }, { 0xA4, "Alt" }, { 0xA5, "Alt" }, { 0x6A, "*" }, { 0x6B, "+" }, { 0x6D, "-" }, { 0x6E, "." }, { 0x6F, "/" }, { 0x90, "Num" } };
    internal static string CapOf(int vk) { string n; if (names.TryGetValue(vk, out n)) return n; if (vk >= '0' && vk <= '9' || vk >= 'A' && vk <= 'Z') return ((char)vk).ToString(); if (vk >= 0x60 && vk <= 0x69) return ((char)(vk - 0x30)).ToString(); if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F); uint c = MapVirtualKey((uint)vk, 2) & 0x7FFF; return c > 32 ? char.ToUpperInvariant((char)c).ToString() : ""; }

    public Bongo()
    {
        Width = W; Height = H; IsHitTestVisible = false; SetLeft(pup, 111 - 59); SetTop(pup, 24); pup.RenderTransform = bob; Children.Add(back); Children.Add(pup); Children.Add(front); back.Draw = Behind; front.Draw = Before; run = new SpringRun(Move); Unloaded += (s, e) => run.Stop();
    }
    public void Show(Mood m) { pup.Show(m, looks, Mascot.On.Black); var p = Mascot.Of(m, 0); line = p.Line; glow = p.Glow; mood = m; back.InvalidateVisual(); front.InvalidateVisual(); }
    Mood mood; int looks; void LookTo(int way) { if (way == looks || mood != Mood.Idle) return; looks = way; pup.Show(mood, way, Mascot.On.Black); }
    public void Rise() { yb = 40; run.Go(); }
    public void Key(int vk, bool press, bool hide)
    {
        int i = CellOf(vk); var c = Cells[i]; var at = Place(c); bool r = c.X + c.W / 2 > 5.6; var arm = r ? right : left; if (!press) { arm.TD = 0; run.Go(); return; }
        if (r) { onMouse = 0; idleR = 0; } else idleL = 0; arm.TX = at.X + at.Width / 2; arm.TY = at.Y + 1; arm.TD = 1; if (arm.Down > .6) arm.Down = .3; lit[i] = 1; vb += 46; LookTo(r ? 1 : -1);
        Add(new Pop { Vk = vk, Cap = CapOf(vk), Hide = hide, X = at.X + at.Width / 2, Y = at.Y - 2 });
    }
    void Add(Pop p) { p.Lean = (pops.Count % 2 == 0 ? -1 : 1) * (5 + pops.Count * 3 % 7); p.Drift = p.Lean * .9; if (pops.Count > 9) pops.RemoveAt(0); pops.Add(p); run.Go(); }
    public void Click(int b)
    {
        if (b < 0) { held1 = held2 = 0; right.TD = 0; run.Go(); return; } if (b == 1 || b == 3) held1 = 1; if (b == 2) held2 = 1; if (b > 3) wheel = b == 4 ? 1 : -1; onMouse = 1; idleR = 0; right.TD = b > 3 ? .3 : 1; LookTo(1);
        var old = pops.LastOrDefault(); if (b > 3 && old != null && old.Button == b && old.T < .5) { old.T = Math.Min(old.T, .12); run.Go(); return; }   // the wheel turns: one picture, not twenty
        Add(new Pop { Button = b, X = MX, Y = MY - 20 }); if (b > 3) right.TD = 0;
    }
    // the mouse went to (x, y) of the screen, by (dx, dy)
    public void Point(double x, double y, double dx, double dy, bool fresh)
    {
        mouse.TX = MX + (Math.Max(0, Math.Min(1, x)) - .5) * 30; mouse.TY = MY + (Math.Max(0, Math.Min(1, y)) - .5) * 17; if (idleR > .25 || onMouse > 0) { onMouse = 1; idleR = 0; } LookTo(x > .66 ? 1 : x < .33 ? -1 : 0); if (fresh) Add(new Pop { Button = 6, X = MX, Y = MY - 20, Vk = Math.Abs(dx) > Math.Abs(dy) ? dx > 0 ? 1 : 3 : dy > 0 ? 2 : 0 }); run.Go();
    }
    static bool Go(Arm a, double dt, double k, double c)
    {
        for (int n = 0; n < 4; n++) { a.VX += ((a.TX - a.X) * k - a.VX * Motions.Brake(k, c)) * dt / 4; a.VY += ((a.TY - a.Y) * k - a.VY * Motions.Brake(k, c)) * dt / 4; a.VD += ((a.TD - a.Down) * 1500 - a.VD * Motions.Brake(1500, 46)) * dt / 4; a.X += a.VX * dt / 4; a.Y += a.VY * dt / 4; a.Down += a.VD * dt / 4; }
        return Math.Abs(a.TX - a.X) + Math.Abs(a.TY - a.Y) > .05 || Math.Abs(a.VX) + Math.Abs(a.VY) > 1 || Math.Abs(a.TD - a.Down) > .01 || Math.Abs(a.VD) > .1;
    }
    bool Move(double dt)
    {
        dt = Math.Min(.03, dt); clock += dt; idleL += dt; idleR += dt; bool more = false; if (onMouse > 0) { right.TX = mouse.TX - 1; right.TY = mouse.TY + 3; } if (idleL > 1.6 && left.TD == 0) { left.TX = 66; left.TY = 166; } if (idleR > 1.6 && right.TD == 0 && onMouse == 0) { right.TX = 156; right.TY = 166; }
        more |= Go(left, dt, 900, 42); more |= Go(right, dt, 900, 42); more |= Go(mouse, dt, 700, 40); for (int i = 0; i < lit.Length; i++) if (lit[i] > 0) { lit[i] = Math.Max(0, lit[i] - dt * 1.9); more = true; }
        for (int n = 0; n < 4; n++) { vb += (-yb * 260 - vb * Motions.Brake(260, 17)) * dt / 4; yb += vb * dt / 4; } if (Math.Abs(yb) > .1 || Math.Abs(vb) > 1) more = true; else yb = vb = 0; bob.Y = yb;
        if (wheel != 0) { wheel *= Math.Exp(-dt * 5); if (Math.Abs(wheel) < .05) wheel = 0; more = true; } wag += ((pops.Count > 0 ? 1 : 0) - wag) * Math.Min(1, dt * 5); tail += dt * (2 + 5 * wag); for (int i = pops.Count - 1; i >= 0; i--) { pops[i].T += dt; if (pops[i].T > 1.15) pops.RemoveAt(i); } more |= pops.Count > 0 || wag > .02 || idleL < 1.7 || idleR < 1.7;
        back.InvalidateVisual(); front.InvalidateVisual(); if (Over != null) Over.InvalidateVisual(); return more;
    }
    static Brush B(Color c, double a) { return Mat.S(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B)); }
    static Pen P(Color c, double w, double a) { return new Pen(B(c, a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
    static readonly Color night = Color.FromRgb(9, 13, 22);
    void Tube(DrawingContext g, Geometry a, double thick) { g.DrawGeometry(null, P(glow, thick + 11, .10), a); g.DrawGeometry(null, P(glow, thick + 6, .22), a); g.DrawGeometry(null, P(line, thick + 2.4, 1), a); g.DrawGeometry(null, P(night, thick - 2.2, 1), a); }
    static StreamGeometry Curve(Point a, Point b, Point c, Point d) { var s = new StreamGeometry(); using (var x = s.Open()) { x.BeginFigure(a, false, false); x.BezierTo(b, c, d, true, true); } s.Freeze(); return s; }
    void Behind(DrawingContext g)
    {
        double y = yb * .5, w = Math.Sin(tail) * (3 + 9 * wag); Tube(g, Curve(new Point(158, 158), new Point(196, 162), new Point(178 + w, 118), new Point(204 + w, 100 - Math.Abs(w) * .4)), 9);
        var s = new StreamGeometry(); using (var x = s.Open()) { x.BeginFigure(new Point(74, 104 + y), true, true); x.BezierTo(new Point(52, 124 + y), new Point(48, 150), new Point(56, 176), true, true); x.LineTo(new Point(166, 176), true, true); x.BezierTo(new Point(174, 150), new Point(170, 124 + y), new Point(148, 104 + y), true, true); } s.Freeze();
        g.DrawGeometry(null, P(glow, 11, .10), s); g.DrawGeometry(null, P(glow, 6, .22), s); g.DrawGeometry(B(night, .96), P(line, 2.4, 1), s); var chest = Curve(new Point(98, 128 + y), new Point(104, 140 + y), new Point(118, 140 + y), new Point(124, 128 + y)); g.DrawGeometry(null, P(line, 1.8, .5), chest);
    }
    void Paw(DrawingContext g, Arm a, bool r)
    {
        double lift = (1 - Math.Max(0, Math.Min(1.2, a.Down))) * 9 - 3, x = a.X, y = a.Y - lift; var from = r ? new Point(151, 128 + yb * .5) : new Point(71, 128 + yb * .5); double out_ = r ? 16 : -16; Tube(g, Curve(from, new Point(from.X + out_, from.Y + 14), new Point(x + out_ * .5, y - 22), new Point(x, y)), 12);
        double w = 10.5 + 1.4 * Math.Max(0, a.Down), h = 8.4 - 1.2 * Math.Max(0, a.Down); var c = new Point(x, y); g.DrawEllipse(null, P(glow, 6, .22), c, w, h); g.DrawEllipse(B(night, 1), P(line, 2.4, 1), c, w, h); foreach (double t in new[] { -3.2, 3.2 }) g.DrawLine(P(line, 1.6, .85), new Point(x + t, y + h * .2), new Point(x + t, y + h * .72));
    }
    void Before(DrawingContext g)
    {
        var board = new StreamGeometry(); using (var x = board.Open()) { x.BeginFigure(new Point(BX + 6, BY), true, true); x.LineTo(new Point(BX + 176, BY), true, true); x.LineTo(new Point(BX + 184, BY + 53), true, true); x.LineTo(new Point(BX - 2, BY + 53), true, true); } board.Freeze();
        g.DrawGeometry(null, P(glow, 12, .10), board); g.DrawGeometry(null, P(glow, 6, .2), board); g.DrawGeometry(B(night, .97), P(line, 2.2, 1), board);
        for (int i = 0; i < Cells.Length; i++) { var q = Place(Cells[i]); double l = lit[i]; if (l > 0) { q.Offset(0, 1.2 * l); g.DrawRoundedRectangle(B(glow, .4 * l), null, new Rect(q.X - 2, q.Y - 2, q.Width + 4, q.Height + 4), 3.4, 3.4); } g.DrawRoundedRectangle(B(line, .17 + .8 * l), null, q, 2, 2); }
        // the mouse on its mat, with a cord that follows
        g.DrawRoundedRectangle(B(night, .9), P(glow, 1.4, .5), new Rect(212, BY + 1, 54, 51), 9, 9); double mx = mouse.X, my = mouse.Y; g.DrawGeometry(null, P(line, 1.5, .55), Curve(new Point(mx, my - 12), new Point(mx, my - 26), new Point(224, BY - 4), new Point(208, BY + 4))); MouseAt(g, mx, my, 1, held1, held2, wheel);
        Paw(g, left, false); Paw(g, right, true); Pops(g, false);
    }
    void MouseAt(DrawingContext g, double x, double y, double k, double l, double r, double turn)
    {
        g.PushTransform(new MatrixTransform(k, 0, 0, k, x, y)); var all = new Rect(-8.5, -13, 17, 26); g.DrawRoundedRectangle(null, P(glow, 6, .22), all, 8.5, 9.5); g.DrawRoundedRectangle(B(night, 1), P(line, 2, 1), all, 8.5, 9.5);
        g.PushClip(new RectangleGeometry(all, 8.5, 9.5)); if (l > 0) g.DrawRectangle(B(line, .9 * l), null, new Rect(-8.5, -13, 8.5, 11)); if (r > 0) g.DrawRectangle(B(line, .9 * r), null, new Rect(0, -13, 8.5, 11)); g.Pop(); g.DrawLine(P(line, 1.2, .7), new Point(-8, -2), new Point(8, -2)); g.DrawRoundedRectangle(B(turn != 0 ? glow : night, 1), P(line, 1.3, 1), new Rect(-1.7, -10 - turn * 1.6, 3.4, 6), 1.7, 1.7); g.Pop();
    }
    static readonly Typeface type = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    // the caps that jump up. Two layers draw them: hers with paw prints, and the one above only the letters that may be read
    internal void Pops(DrawingContext g, bool letters)
    {
        foreach (var p in pops)
        {
            if (letters && (p.Button > 0 || p.Hide || !Says || p.Cap.Length == 0)) continue; double s = 1 - Math.Exp(-7.5 * p.T) * Math.Cos(15 * p.T), up = 46 * (1 - Math.Exp(-3.4 * p.T)), a = Math.Min(1, p.T * 16) * Math.Min(1, (1.15 - p.T) / .3);
            var text = p.Button > 0 ? null : new FormattedText(p.Cap, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, p.Cap.Length > 1 ? 11.5 : 15, B(Color.FromRgb(0x14, 0x1C, 0x2C), 1), 1.5); double w = text == null ? 27 : Math.Max(25, (p.Hide || !Says ? 0 : text.Width) + 14), h = p.Button > 0 ? 34 : 25;
            double x = Math.Max(w / 2 + 3, Math.Min(W - w / 2 - 3, p.X + p.Drift * p.T)), y = p.Y - up - 6; g.PushOpacity(a); g.PushTransform(new TranslateTransform(x, y)); g.PushTransform(new RotateTransform(p.Lean * (1 - .5 * s))); g.PushTransform(new ScaleTransform(s, s));
            var r = new Rect(-w / 2, -h / 2, w, h); if (p.Button > 0) Tag(g, p); else
            {
                g.DrawRoundedRectangle(B(glow, .16), null, new Rect(r.X - 5, r.Y - 5, w + 10, h + 12), 11, 11); g.DrawRoundedRectangle(B(Color.FromRgb(0x7F, 0x93, 0xAE), 1), null, new Rect(r.X, r.Y + 3.4, w, h), 7, 7); g.DrawRoundedRectangle(Mat.Down(Color.FromRgb(255, 255, 255), Color.FromRgb(0xD9, 0xE6, 0xF2)), null, r, 7, 7); g.DrawRoundedRectangle(null, P(Colors.White, 1, .9), new Rect(r.X + 2.6, r.Y + 2, w - 5.2, h - 5), 5, 5);
                if (letters) g.DrawText(text, new Point(-text.Width / 2, -text.Height / 2 - .6)); else { var ink = B(Color.FromRgb(0x2A, 0x3A, 0x55), 1); g.DrawEllipse(ink, null, new Point(0, 2.6), 4.8, 3.9); foreach (var t in new[] { new Point(-5.4, -1.6), new Point(-1.9, -4.6), new Point(1.9, -4.6), new Point(5.4, -1.6) }) g.DrawEllipse(ink, null, t, 1.7, 2.1); }
            }
            g.Pop(); g.Pop(); g.Pop(); g.Pop();
        }
    }
    // a small mouse that says what the real one did: 1 left, 2 right, 3 middle, 4 and 5 the wheel, 6 moved (Vk: up, right, down, left)
    void Tag(DrawingContext g, Pop p)
    {
        g.DrawRoundedRectangle(B(glow, .16), null, new Rect(-21, -23, 42, 46), 15, 15); g.DrawRoundedRectangle(B(night, .95), P(line, 1.6, .9), new Rect(-17, -19, 34, 38), 11, 11); double push = p.T < .3 ? 1 : 0; int b = p.Button;
        MouseAt(g, 0, 0, b == 6 ? .72 : .95, b == 1 ? .35 + .65 * push : 0, b == 2 ? .35 + .65 * push : 0, b == 3 ? .01 : b == 4 ? 1 : b == 5 ? -1 : 0); Action<double, double, int> arrow = (x, y, way) => { g.PushTransform(new TranslateTransform(x, y)); g.PushTransform(new RotateTransform(way * 90)); g.DrawLine(P(line, 2, 1), new Point(-3, 1.6), new Point(0, -1.6)); g.DrawLine(P(line, 2, 1), new Point(3, 1.6), new Point(0, -1.6)); g.Pop(); g.Pop(); };
        double go = 1.6 * Math.Sin(p.T * 12); if (b == 4) arrow(12, -8 - go, 0); if (b == 5) arrow(12, -4 + go, 2); if (b == 6) { var at = new[] { new Point(0, -14 - go * .5), new Point(12.5 + go * .5, 0), new Point(0, 14 + go * .5), new Point(-12.5 - go * .5, 0) }; for (int i = 0; i < 4; i++) { g.PushOpacity(i == p.Vk ? 1 : .28); arrow(at[i].X, at[i].Y, i); g.Pop(); } }
    }
    // for a picture: this far into the caps
    internal void Pose(double seconds) { for (double t = 0; t < seconds; t += .016) Move(.016); }
}

// Germu at her keyboard, 158 x 132: used at the edge of the screen and in the study room
class Typist : Canvas
{
    const double W = 158, H = 132; readonly Pup pup = new Pup { Width = 122, Height = 100.6, Solid = true }; readonly Desk desk = new Desk { Width = W, Height = H }; readonly TranslateTransform bob = new TranslateTransform(); readonly SpringRun run; double yb, vb;
    public Typist() { Width = W; Height = H; IsHitTestVisible = false; SetLeft(pup, (W - 122) / 2); SetTop(pup, 1); pup.RenderTransform = bob; Children.Add(pup); Children.Add(desk); run = new SpringRun(Move); Unloaded += (s, e) => run.Stop(); }
    public void Show(Mood m, int look = 0) { pup.Show(m, look, Mascot.On.Black); var p = Mascot.Of(m, 0); desk.Line = p.Line; desk.Glow = p.Glow; desk.InvalidateVisual(); }
    public void Rise() { yb = 40; run.Go(); }
    public void Tap(bool right, bool press) { int k = right ? 1 : 0; desk.To[k] = press ? 1 : 0; if (press) { if (desk.At[k] > .6) desk.At[k] = .35; desk.Lit[k] = 1; vb += 55; } run.Go(); }
    bool Move(double dt)
    {
        dt = Math.Min(.03, dt); bool more = false; for (int k = 0; k < 2; k++) { for (int n = 0; n < 4; n++) { desk.Speed[k] += ((desk.To[k] - desk.At[k]) * 1500 - desk.Speed[k] * Motions.Brake(1500, 46)) * dt / 4; desk.At[k] += desk.Speed[k] * dt / 4; } desk.Lit[k] = Math.Max(0, desk.Lit[k] - dt * 3.4); if (Math.Abs(desk.To[k] - desk.At[k]) > .01 || Math.Abs(desk.Speed[k]) > .1 || desk.Lit[k] > 0) more = true; else { desk.At[k] = desk.To[k]; desk.Speed[k] = 0; } }
        for (int n = 0; n < 4; n++) { vb += (-yb * 260 - vb * Motions.Brake(260, 17)) * dt / 4; yb += vb * dt / 4; } if (Math.Abs(yb) > .1 || Math.Abs(vb) > 1) more = true; else yb = vb = 0; bob.Y = yb; desk.InvalidateVisual(); return more;
    }
    class Desk : FrameworkElement
    {
        public readonly double[] At = new double[2], Speed = new double[2], To = new double[2], Lit = new double[2]; public Color Line = Color.FromRgb(0xC9, 0xF0, 0xFA), Glow = Color.FromRgb(0x4F, 0xC3, 0xF0);
        Pen P(Color c, double w, double a) { return new Pen(Mat.S(Color.FromArgb((byte)(255 * a), c.R, c.G, c.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
        protected override void OnRender(DrawingContext g)
        {
            var night = Mat.S(Color.FromArgb(0xF4, 9, 13, 22)); var board = new Rect(17, 104, W - 34, 17); g.DrawRoundedRectangle(night, P(Glow, 7, .13), board, 6, 6); g.DrawRoundedRectangle(null, P(Line, 2, 1), board, 6, 6);
            for (int r = 0; r < 2; r++) for (int i = 0; i < 11; i++) { double lit = Lit[i > 5 ? 1 : 0]; g.DrawRoundedRectangle(Mat.S(Color.FromArgb((byte)(50 + 190 * lit), Line.R, Line.G, Line.B)), null, new Rect(24 + i * 10.2 + r * 1.6, 108 + r * 5.4, 6.4, 3), 1.2, 1.2); }
            for (int k = 0; k < 2; k++)
            {
                double x = k == 0 ? 37 : W - 37, y = 92 + 11 * At[k], w = 12.5 + 1.6 * Math.Max(0, At[k]), h = 9.6 - 1.4 * Math.Max(0, At[k]); if (Lit[k] > .02) g.DrawEllipse(null, P(Glow, 2, .6 * Lit[k]), new Point(x, 104), 15 + 12 * (1 - Lit[k]), 6 + 5 * (1 - Lit[k])); var c = new Point(x, y);
                g.DrawEllipse(night, P(Glow, 8, .13), c, w, h); g.DrawEllipse(null, P(Glow, 5, .25), c, w, h); g.DrawEllipse(null, P(Line, 2.5, 1), c, w, h); foreach (double t in new[] { -3.8, 3.8 }) g.DrawLine(P(Line, 1.8, .85), new Point(x + t, y + h * .25), new Point(x + t, y + h * .72));
            }
        }
    }
}
