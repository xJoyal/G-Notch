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
    static void Set_() { on = On && Settings.Enabled && !App.Shooting; if (on && her == null) { her = new Paws(); her.Closed += (s, e) => her = null; her.Show(); } else if (!on && her != null) her.Go_(); if (her != null) her.she.Sit(); }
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
        hold.MouseLeftButtonDown += (s, e) => { double x = Left, y = Top; try { DragMove(); } catch (InvalidOperationException) { } if (Math.Abs(Left - x) + Math.Abs(Top - y) > 4) Settings.Set("paws.x", Math.Max(0, (Left - Scr.L) / Scr.W).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), "paws.y", Math.Max(0, (Top - Scr.T) / Scr.H).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)); else { last = DateTime.Now; glad = DateTime.Now.AddSeconds(2.6); she.Do("pant"); Look(); } };
        hold.MouseRightButtonUp += (s, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K).Header("Germu's paws"); foreach (var z in new[] { Tuple.Create("Small", "0.8"), Tuple.Create("Medium", "1"), Tuple.Create("Large", "1.35") }) { var q = z; m.Item("\uE8A3", q.Item1, () => { Settings.Set("paws.size", q.Item2); double f = double.Parse(q.Item2, System.Globalization.CultureInfo.InvariantCulture); double r = Left + Width, b = Top + Height; Width = W * f; Height = H * f; Left = r - Width; Top = b - Height; }); } bool hers = Settings.Get("paws.side", "hers") != "mine"; m.Line().Item(hers ? "\uE73E" : " ", "Mouse in her right paw", () => Settings.Set("paws.side", "hers")).Item(hers ? " " : "\uE73E", "Mouse in her left paw", () => Settings.Set("paws.side", "mine")); m.Line().Item("\uE711", "Put them away", () => Settings.Set("pet.paws", false)).Show(); };
        life.Tick += (s, e) => Look(); letters = new Letters(this, she); she.Sit(); LocationChanged += (s, e) => letters.Follow(); SizeChanged += (s, e) => letters.Follow();
        at = System.Windows.Forms.Control.MousePosition; eye.Tick += (s, e) => Watch();
        Loaded += (s, e) => { letters.Show(); letters.Follow(); eye.Start(); Look(); life.Start(); if (Motions.Any) { Opacity = 0; UI.Animate(this, OpacityProperty, 1, 200); she.Rise(); } }; Closed += (s, e) => { life.Stop(); eye.Stop(); she.Listen(false); letters.Close(); };
    }
    DateTime glad; Mood mood;
    // how she feels while you type: quick makes her glad, a long rest makes her sleep
    internal static Mood Feels(double perSecond, double rest) { return rest > 45 ? Mood.Sleep : perSecond > 5.5 ? Mood.Happy : Mood.Idle; }
    void Look()
    {
        bool full = Native.ForegroundIsFullscreen(); var v = full ? Visibility.Hidden : Visibility.Visible; if (Visibility != v) { Visibility = v; letters.Visibility = v; } if (full) { she.Listen(false); return; } var now = DateTime.Now; while (taps.Count > 0 && (now - taps.Peek()).TotalSeconds > 2) taps.Dequeue();
        var m = now < glad ? Mood.Love : Feels(taps.Count / 2.0, (now - last).TotalSeconds); if (m == Mood.Idle && now > wink) { m = Mood.Blink; wink = now.AddSeconds(3 + now.Millisecond / 400.0); } bool tune = Media.Playing && Settings.Bool("paws.music", true); if (tune && m == Mood.Sleep) m = Mood.Idle; she.Listen(tune); she.Rests((now - last).TotalSeconds, m == Mood.Sleep); if (m == mood && m != Mood.Idle && m != Mood.Blink) return; mood = m; she.Show(m);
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
        acts = acts.Concat(Bongo.Acts.Select(a => new Action<Bongo>(b => b.Play(a, a == "yawn" ? 1.3 : a == "shake" ? .62 : a == "bark" ? .47 : a == "ball" ? 1.9 : a == "butterfly" ? 1.9 : a == "stretch" ? 1.4 : a == "tilt" ? .9 : 1.25)))).Concat(new[] { new Action<Bongo>(b => { b.Rests(60, true); b.Show(Mood.Sleep); b.Pose(1.5); }), new Action<Bongo>(b => { b.Listen(true); b.Pose(1.35); b.Listen(false); }) }).ToArray(); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6, Background = Mat.S(Color.FromRgb(0x2A, 0x30, 0x44)) }; foreach (var act in acts) { var b = new Bongo { Says = true }; var over = new Letters.Face { Width = 276, Height = 226 }; over.Draw = c => b.Pops(c, true); b.Over = over; Settings.Hold("paws.side", g.Children.Count % 2 == 0 ? "hers" : "mine"); b.Sit(); b.Show(Mood.Idle); act(b); g.Children.Add(new Grid { Children = { b, over }, Margin = new Thickness(8) }); }
        snap(new Window { Content = g, WindowStyle = WindowStyle.None }, 1752, System.IO.Path.Combine(dir, "paws.png"));
    }
    void Go_() { if (going) return; going = true; if (!Motions.Any) { Close(); return; } var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }

    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(germu(?:'s)? )?(paws|bongo( cat)?|typing pet)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE765", Text = On ? "Put Germu's paws away" : "Let Germu type along", Kind = "She presses the keys you press and moves her mouse with yours", Act = () => Settings.Set("pet.paws", !On) };
        var m = Regex.Match(q, "^germu (yawn|stretch|shake|pant|scratch|sniff|tilt|lick|bark|wave|ball|butterfly)$", RegexOptions.IgnoreCase); if (m.Success) { string a = m.Groups[1].Value.ToLowerInvariant(); yield return new Orders.Order { Glyph = "\uE76E", Text = "Germu: " + a, Kind = On ? "She does it at her desk" : "She comes to her desk and does it", Act = () => { if (!On) Settings.Set("pet.paws", true); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; t.Tick += (s, e) => { t.Stop(); if (her != null) { her.last = DateTime.Now; her.she.Do(a); } }; t.Start(); } }; }
    }
}

// May this key be shown? Asked away from the keyboard hook, before anything appears: not in a password field, and not when Windows does not say what is in front.
static class Secret
{
    static readonly System.Collections.Concurrent.BlockingCollection<Tuple<int, Action<int, bool>>> keys = new System.Collections.Concurrent.BlockingCollection<Tuple<int, Action<int, bool>>>(); static bool runs; static volatile int asked = -100000; static bool hide = true; static IntPtr front;
    public static void Forget() { asked = Environment.TickCount - 100000; }
    public static void Ask(int vk, Action<int, bool> then) { if (!runs) { runs = true; new System.Threading.Thread(Run) { IsBackground = true, Name = "germu types" }.Start(); } keys.Add(Tuple.Create(vk, then)); }
    static void Run()
    {
        Native.Named("germu-types");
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
    const double W = 276, H = 226, BX = 22, BY = 164, U = 14.9, RH = 9.2, MX = 239, MY = 191;
    readonly Pup pup = new Pup { Width = 118, Height = 97.3, Solid = true }; readonly Letters.Face back = new Letters.Face { Width = W, Height = H }, front = new Letters.Face { Width = W, Height = H }; readonly TranslateTransform bob = new TranslateTransform(); readonly RotateTransform lean = new RotateTransform(0, 59, 96); readonly ScaleTransform squash = new ScaleTransform(1, 1, 59, 96); readonly SpringRun run;
    public FrameworkElement Over; public bool Says; Color line = Color.FromRgb(0xC9, 0xF0, 0xFA), glow = Color.FromRgb(0x4F, 0xC3, 0xF0);
    // one thing on a spring, in two directions
    class Arm { public double X, Y, VX, VY, TX, TY, Down, VD, TD; }
    readonly Arm left = new Arm { X = 60, Y = 186, TX = 60, TY = 186 }, right = new Arm { X = 154, Y = 187, TX = 154, TY = 187 }, mouse = new Arm { X = MX, Y = MY, TX = MX, TY = MY }; readonly double[] lit = new double[80]; double yb, vb, tail, wag, clock, onMouse, held1, held2, wheel, idleL = 9, idleR = 9;
    class Pop { public int Vk, Button; public string Cap; public bool Hide; public double T, X, Y, Lean, Drift; } readonly List<Pop> pops = new List<Pop>();
    internal struct Cell { public int Vk; public double X, W; public int Row; }
    internal static readonly Cell[] Cells = Board();
    static Cell[] Board()
    {
        var l = new List<Cell>(); double x = 0; int row = 0; Action<int, double> k = (vk, w) => { l.Add(new Cell { Vk = vk, X = x, W = w, Row = row }); x += w; }; Action<string> many = s => { foreach (char c in s) k(c, 1); };
        many("1234567890"); k(0x08, 1.7); x = 0; row = 1; k(0x09, 1.7); many("QWERTYUIOP"); x = 0; row = 2; k(0x14, 1.6); many("ASDFGHJKL"); k(0x0D, 1.1); x = 0; row = 3; k(0xA0, 2.1); many("ZXCVBNM"); k(0xBC, 1); k(0xBE, 1); k(0xA1, .6); x = 0; row = 4; k(0xA2, 1.4); k(0x5B, 1.1); k(0xA4, 1.1); k(0x20, 5); k(0xA5, 1.1); k(0xA3, 2); return l.ToArray();
    }
    // where a key lies; one that is not drawn goes where the hand would reach for it
    internal static int CellOf(int vk) { int i = Array.FindIndex(Cells, c => c.Vk == vk); if (i >= 0) return i; double at = TypeSound.Place(vk) * 11.5; int row = vk >= 0x70 && vk <= 0x7B || vk == 0x1B ? 0 : vk >= 0x25 && vk <= 0x28 ? 4 : 2; double best = 99; for (int n = 0; n < Cells.Length; n++) if (Cells[n].Row == row) { double d = Math.Abs(Cells[n].X + Cells[n].W / 2 - at); if (d < best) { best = d; i = n; } } return i; }
    Rect Place(Cell c) { int row = 4 - c.Row; double wide = 164 + row * 2.6, k = wide / 11.7, x = flip ? c.X : 11.7 - c.X - c.W; return new Rect(BX + 91 - wide / 2 + x * k + .8, BY + 4.5 + row * RH, c.W * k - 1.6, RH - 1.8); }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint how);
    static readonly Dictionary<int, string> names = new Dictionary<int, string> { { 0x08, "\u232B" }, { 0x09, "Tab" }, { 0x0D, "Enter" }, { 0x13, "Pause" }, { 0x14, "Caps" }, { 0x1B, "Esc" }, { 0x20, "Space" }, { 0x21, "Page up" }, { 0x22, "Page down" }, { 0x23, "End" }, { 0x24, "Home" }, { 0x25, "\u2190" }, { 0x26, "\u2191" }, { 0x27, "\u2192" }, { 0x28, "\u2193" }, { 0x2C, "PrtSc" }, { 0x2D, "Ins" }, { 0x2E, "Del" }, { 0x5B, "Win" }, { 0x5C, "Win" }, { 0x5D, "Menu" }, { 0xA0, "Shift" }, { 0xA1, "Shift" }, { 0xA2, "Ctrl" }, { 0xA3, "Ctrl" }, { 0xA4, "Alt" }, { 0xA5, "Alt" }, { 0x6A, "*" }, { 0x6B, "+" }, { 0x6D, "-" }, { 0x6E, "." }, { 0x6F, "/" }, { 0x90, "Num" } };
    internal static string CapOf(int vk) { string n; if (names.TryGetValue(vk, out n)) return n; if (vk >= '0' && vk <= '9' || vk >= 'A' && vk <= 'Z') return ((char)vk).ToString(); if (vk >= 0x60 && vk <= 0x69) return ((char)(vk - 0x30)).ToString(); if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F); uint c = MapVirtualKey((uint)vk, 2) & 0x7FFF; return c > 32 ? char.ToUpperInvariant((char)c).ToString() : ""; }

    public Bongo()
    {
        Width = W; Height = H; IsHitTestVisible = false; SetLeft(pup, 111 - 59); SetTop(pup, 17); pup.Clip = Shape("M-30,-40L150,-40 150,84 104,84C99,98 74,99 59,99 44,99 19,98 14,84L-30,84Z"); pup.RenderTransform = new TransformGroup { Children = { squash, lean, bob } }; Children.Add(back); Children.Add(pup); Children.Add(front); back.Draw = Behind; front.Draw = Before; run = new SpringRun(Move); Unloaded += (s, e) => run.Stop(); Sit();
    }
    // She sits opposite: her keyboard and mouse are seen from her side, so the space bar is next to her and the mouse points at you. Her right paw is on your left; the drawing is turned over for it, all but her face and what is written
    bool flip; public void Sit() { flip = Settings.Get("paws.side", "hers") != "mine"; var t = new ScaleTransform(flip ? -1 : 1, 1, W / 2, 0); back.RenderTransform = front.RenderTransform = t; if (Over != null) Over.RenderTransform = t; SetLeft(pup, (flip ? W - 111 : 111) - 59); back.InvalidateVisual(); front.InvalidateVisual(); }
    public void Show(Mood m) { mood = m; if (act.Length > 0) return; Wear(m, looks); }
    void Wear(Mood m, int look) { if (m == worn && look == wornLook && m != Mood.Blink && m != Mood.Idle) return; worn = m; wornLook = look; pup.Show(m, flip ? -look : look, Mascot.On.Black); var p = Mascot.Of(m, 0); line = p.Line; glow = p.Glow; back.InvalidateVisual(); front.InvalidateVisual(); } Mood worn; int wornLook;
    Mood mood; int looks; void LookTo(int way) { if (way == looks || mood != Mood.Idle || act.Length > 0) return; looks = way; pup.Show(mood, flip ? -way : way, Mascot.On.Black); }
    public void Rise() { yb = 40; run.Go(); }
    public void Key(int vk, bool press, bool hide)
    {
        int i = CellOf(vk); var c = Cells[i]; var at = Place(c); bool r = at.X + at.Width / 2 > BX + 91; var arm = r ? right : left; if (press) Stop(); if (!press) { arm.TD = 0; run.Go(); return; }
        if (r) { onMouse = 0; idleR = 0; } else idleL = 0; arm.TX = at.X + at.Width / 2; arm.TY = at.Y + 1; arm.TD = 1; if (arm.Down > .6) arm.Down = .3; lit[i] = 1; vb += 46; LookTo(r ? 1 : -1);
        Add(new Pop { Vk = vk, Cap = CapOf(vk), Hide = hide, X = at.X + at.Width / 2, Y = at.Y - 2 });
    }
    void Add(Pop p) { p.Lean = (pops.Count % 2 == 0 ? -1 : 1) * (5 + pops.Count * 3 % 7); p.Drift = p.Lean * .9; if (pops.Count > 9) pops.RemoveAt(0); pops.Add(p); run.Go(); }
    public void Click(int b)
    {
        if (b > 0) Stop(); if (b < 0) { held1 = held2 = 0; right.TD = 0; run.Go(); return; } if (b == 1 || b == 3) held1 = 1; if (b == 2) held2 = 1; if (b > 3) wheel = b == 4 ? 1 : -1; onMouse = 1; idleR = 0; right.TD = b > 3 ? .3 : 1; LookTo(1);
        var old = pops.LastOrDefault(); if (b > 3 && old != null && old.Button == b && old.T < .5) { old.T = Math.Min(old.T, .12); run.Go(); return; }   // the wheel turns: one picture, not twenty
        Add(new Pop { Button = b, X = MX, Y = MY - 20 }); if (b > 3) right.TD = 0;
    }
    // the mouse went to (x, y) of the screen, by (dx, dy)
    public void Point(double x, double y, double dx, double dy, bool fresh)
    {
        mouse.TX = MX + (Math.Max(0, Math.Min(1, x)) - .5) * (flip ? 28 : -28); mouse.TY = MY - (Math.Max(0, Math.Min(1, y)) - .5) * 15; if (act.Length == 0 && !asleep && (idleR > .25 || onMouse > 0)) { onMouse = 1; idleR = 0; } { int way = x > .66 ? 1 : x < .33 ? -1 : 0; LookTo(flip ? -way : way); } if (fresh) Add(new Pop { Button = 6, X = MX, Y = MY - 20, Vk = Math.Abs(dx) > Math.Abs(dy) ? dx > 0 ? 1 : 3 : dy > 0 ? 2 : 0 }); run.Go();
    }
    static bool Go(Arm a, double dt, double k, double c)
    {
        for (int n = 0; n < 4; n++) { a.VX += ((a.TX - a.X) * k - a.VX * Motions.Brake(k, c)) * dt / 4; a.VY += ((a.TY - a.Y) * k - a.VY * Motions.Brake(k, c)) * dt / 4; a.VD += ((a.TD - a.Down) * 1500 - a.VD * Motions.Brake(1500, 46)) * dt / 4; a.X += a.VX * dt / 4; a.Y += a.VY * dt / 4; a.Down += a.VD * dt / 4; }
        return Math.Abs(a.TX - a.X) + Math.Abs(a.TY - a.Y) > .05 || Math.Abs(a.VX) + Math.Abs(a.VY) > 1 || Math.Abs(a.TD - a.Down) > .01 || Math.Abs(a.VD) > .1;
    }
    bool Move(double dt)
    {
        if (act.Length > 0 && act != "shake" || asleep || hears && pops.Count == 0) { owed += dt; if (owed < (asleep ? .044 : .031)) return true; dt = owed; owed = 0; } dt = Math.Min(.045, dt); clock += dt; idleL += dt; idleR += dt; bool more = Live_(dt) | Music(dt); if (onMouse > 0 && act.Length == 0 && !asleep) { right.TX = mouse.TX - 1; right.TY = mouse.TY - 6; } if (act.Length == 0 && !asleep && idleL > 1.6 && left.TD == 0) { left.TX = 60; left.TY = 186; } if (act.Length == 0 && !asleep && idleR > 1.6 && right.TD == 0 && onMouse == 0) { right.TX = 154; right.TY = 187; }
        more |= Go(left, dt, 900, 42); more |= Go(right, dt, 900, 42); more |= Go(mouse, dt, 700, 40); for (int i = 0; i < lit.Length; i++) if (lit[i] > 0) { lit[i] = Math.Max(0, lit[i] - dt * 1.9); more = true; }
        for (int n = 0; n < 4; n++) { vb += (-yb * 260 - vb * Motions.Brake(260, 17)) * dt / 4; yb += vb * dt / 4; } if (Math.Abs(yb) > .1 || Math.Abs(vb) > 1) more = true; else yb = vb = 0; bob.X = flip ? -head.X : head.X; bob.Y = yb + head.Y; lean.Angle = flip ? -turn.X : turn.X; squash.ScaleY = 1 + .03 * Math.Min(1, tongue) * Math.Sin(clock * 17) * (act == "pant" ? 1 : 0);
        if (wheel != 0) { wheel *= Math.Exp(-dt * 5); if (Math.Abs(wheel) < .05) wheel = 0; more = true; } wag += (Math.Max(pops.Count > 0 ? .8 : 0, wagTo) - wag) * Math.Min(1, dt * 5); tail += dt * (2 + 5 * wag); for (int i = pops.Count - 1; i >= 0; i--) { pops[i].T += dt; if (pops[i].T > 1.15) pops.RemoveAt(i); } more |= pops.Count > 0 || wag > .02 || idleL < 1.7 || idleR < 1.7;
        back.InvalidateVisual(); front.InvalidateVisual(); if (Over != null) Over.InvalidateVisual(); return more;
    }
    static Brush B(Color c, double a) { return Mat.S(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B)); }
    static Pen P(Color c, double w, double a) { return new Pen(B(c, a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
    static readonly Color night = Color.FromRgb(9, 13, 22), red = Color.FromRgb(0xFF, 0x5A, 0x4F), gold = Color.FromRgb(0xFF, 0xD3, 0x4D), pale = Color.FromRgb(0xFF, 0xF3, 0xC4), pink = Color.FromRgb(0xFF, 0x7C, 0x98);
    // ---- what a dog does when nobody types ----
    internal static readonly string[] Acts = { "yawn", "stretch", "shake", "pant", "scratch", "sniff", "tilt", "lick", "bark", "wave", "ball", "butterfly" }; static readonly double[] lasts = { 3.2, 3.4, 1.7, 3.4, 2.7, 3.0, 2.8, 3.0, 2.0, 2.8, 4.6, 5.0 };
    static readonly Random dice = new Random(); readonly Arm head = new Arm(), turn = new Arm(); string act = "", before = ""; double actT, nextAct = 5, wagTo, tongue, tongueTo, chin; bool asleep; Point toy; double owed;   // on her own she is drawn 30 times a second, asleep 22
    // called four times a second with how long nobody has done anything: after five seconds the first thing, then one every eight to twenty
    public void Rests(double seconds, bool sleep) { if (sleep != asleep) { asleep = sleep; if (sleep) { act = ""; onMouse = 0; } else { Home(); } run.Go(); } if (seconds < 4) { nextAct = 5 + 4 * dice.NextDouble(); return; } if (asleep || act.Length > 0 || seconds < nextAct || !Motions.Full) return; string a = seconds > 36 ? "yawn" : Acts[dice.Next(Acts.Length)]; if (a == before && a != "yawn") a = Acts[(Array.IndexOf(Acts, a) + 5) % Acts.Length]; Do(a); nextAct = seconds + 8 + 12 * dice.NextDouble(); }
    // a song plays: she puts her headphones on and nods with the bass, as it really sounds
    bool hears; double on, bass, before_, nod; readonly int[] sound = new int[20]; public bool Hears { get { return hears; } }
    public void Listen(bool yes) { if (yes == hears) return; hears = yes; Beat.Watch(yes ? 1 : -1); if (!yes && act.Length == 0 && !asleep) { head.TX = head.TY = turn.TX = wagTo = 0; left.TY = 186; right.TY = 187; } run.Go(); }
    double low = 999, high; internal double Low(int[] l, double dt) { double v = (l[0] + l[1] + l[2] + l[3]) / 4.0; low = Math.Min(v, low + 5 * dt); high = Math.Max(v, high - 5 * dt); return Math.Pow(Math.Max(0, Math.Min(1, (v - low) / Math.Max(14, high - low))), 1.4); }   // between the quietest and the loudest lately, so a soft song moves her too
    bool Music(double dt)
    {
        on += ((hears ? 1 : 0) - on) * Math.Min(1, dt * 7); if (!hears) { bass = nod = 0; return on > .01; } double v = Beat.Hear(sound) ? Low(sound, dt) : .35 + .35 * Math.Max(0, Math.Sin(clock * 6.6)); if (v - before_ > .12) nod = 1; before_ += (v - before_) * Math.Min(1, dt * 9); bass += (v - bass) * Math.Min(1, dt * 16); nod *= Math.Exp(-dt * 6.5);
        if (act.Length == 0 && !asleep) { head.TY = 5.5 * nod + 1.5 * bass; turn.TX = 4.5 * Math.Sin(clock * 1.65); head.TX = 2.5 * Math.Sin(clock * 1.65); wagTo = .35 + .7 * bass; if (idleL > 1.6 && idleR > 1.6 && onMouse == 0) { bool side = Math.Sin(clock * 1.65) > 0; left.TY = 186 - (side ? 7 * nod : 0); right.TY = 187 - (side ? 0 : 7 * nod); } } return true;
    }
    void Phones(DrawingContext g)
    {
        if (on < .02) return; g.PushTransform(new TranslateTransform(head.X, head.Y + yb - 26 * (1 - on))); g.PushTransform(new RotateTransform(turn.X, 111, 113)); g.PushOpacity(Math.Min(1, on * 1.4)); var band = Curve(new Point(68, 78), new Point(70, 33), new Point(152, 33), new Point(154, 78)); var c = Color.FromRgb(0x9A, 0x7B, 0xFF); g.DrawGeometry(null, P(c, 12, .2), band); g.DrawGeometry(null, P(night, 8.4, 1), band); g.DrawGeometry(null, P(Color.FromRgb(0xD9, 0xCC, 0xFF), 5.4, 1), band);
        foreach (int way in new[] { -1, 1 }) { double k = 1 + .10 * nod; var at = new Point(111 + way * 43.5, 84); g.DrawEllipse(null, P(c, 6, .25 + .3 * nod), at, 8 * k, 13 * k); g.DrawEllipse(B(c, 1), P(Color.FromRgb(0xE6, 0xDD, 0xFF), 2, 1), at, 8 * k, 13 * k); g.DrawEllipse(B(Color.FromRgb(0x4B, 0x35, 0x9E), 1), null, at, 3.6, 7); } g.Pop(); g.Pop(); g.Pop();
    }
    public void Do(string a) { if (Array.IndexOf(Acts, a) < 0 || !Motions.Full) return; if (act.Length > 0) Home(); act = before = a; actT = 0; onMouse = 0; run.Go(); }
    void Stop() { if (act.Length == 0 && !asleep) return; act = ""; asleep = false; Home(); }
    void Home() { head.TX = head.TY = turn.TX = 0; wagTo = tongueTo = 0; act = ""; left.TX = 60; left.TY = 186; right.TX = 154; right.TY = 187; left.TD = right.TD = 0; idleL = idleR = 0; Wear(mood, looks); run.Go(); }
    static double Up(double t, double from, double to, double ease) { return Math.Max(0, Math.Min(1, Math.Min((t - from) / ease, (to - t) / ease))); }
    static double Soft(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
    void Paws_(double lx, double ly, double rx, double ry) { left.TX = lx; left.TY = ly; right.TX = rx; right.TY = ry; }
    bool Live_(double dt)
    {
        if (asleep) { head.TY = 25 + 1.3 * Math.Sin(clock * 1.5); head.TX = -3; turn.TX = 5; Paws_(68, 192 + (Math.Sin(clock * .8) > .93 ? 2.5 * Math.Sin(clock * 30) : 0), 148, 193); wagTo = tongueTo = 0; }
        else if (act.Length > 0)
        {
            double t = actT += dt, all = lasts[Array.IndexOf(Acts, act)], e = Soft(Up(t, 0, all, .35)); head.TX = head.TY = turn.TX = 0; tongueTo = 0; wagTo = .25; Paws_(60, 186, 154, 187); left.TD = right.TD = 0;
            switch (act)
            {
                case "yawn": { double o = Soft(Up(t, .45, 2.35, .45)); head.TY = -5 * o + 3 * e; turn.TX = -9 * o; tongueTo = .75 * o; Paws_(60 - 14 * o, 186 + 12 * o, 154 + 12 * o, 187 + 12 * o); left.TD = right.TD = o > .5 ? 1 : 0; Wear(t < .4 ? Mood.Blink : t < 2.3 ? Mood.Yawn : t < 2.7 ? Mood.Blink : Mood.Idle, 0); break; }
                case "stretch": { double o = Soft(Up(t, .2, 2.7, .55)); head.TY = 26 * o; turn.TX = 3 * Math.Sin(t * 5) * o; Paws_(60 - 24 * o, 186 + 19 * o, 154 + 26 * o, 187 + 18 * o); wagTo = 1.2 * o; Wear(t < 2.6 ? Mood.Happy : Mood.Idle, 0); break; }
                case "shake": { double o = Soft(Up(t, .1, 1.3, .22)); turn.X = Math.Sin(t * 41) * 17 * o; turn.TX = turn.X; turn.VX = 0; head.TX = Math.Sin(t * 41 + 1) * 5 * o; wagTo = .9; Wear(t < 1.25 ? Mood.Blink : Mood.Happy, 0); break; }
                case "pant": head.TY = 1.6 * Math.Sin(t * 17) * e; tongueTo = 1.15 * e; wagTo = 1.3; Wear(Mood.Happy, 0); break;
                case "scratch": { double o = Soft(Up(t, .1, 2.4, .3)); turn.TX = 15 * o + 2.4 * Math.Sin(t * 34) * o; head.TX = 4 * o; head.TY = 5 * o; Paws_(60, 186, 154 + 17 * o, 187 - 126 * o + 8 * Math.Sin(t * 34) * o); wagTo = .5; Wear(t < 2.3 ? Mood.Happy : Mood.Idle, 0); break; }
                case "sniff": { double o = Soft(Up(t, .1, 2.8, .4)); head.TY = 15 * o; head.TX = 17 * Math.Sin(t * 2.5) * o; turn.TX = 5 * Math.Sin(t * 2.5) * o; head.TY += 1.8 * Math.Sin(t * 22) * o; wagTo = .6; Wear(Mood.Idle, Math.Sin(t * 2.5) > .2 ? 1 : Math.Sin(t * 2.5) < -.2 ? -1 : 0); break; }
                case "tilt": { double o = t < 1.35 ? 1 : -1; turn.TX = 15 * o * e; head.TX = 4 * o * e; wagTo = .35; Wear(t < 2.6 ? Mood.Tilt : Mood.Idle, t < 1.35 ? 1 : -1); break; }
                case "lick": { double o = Soft(Up(t, .1, 2.7, .35)); Paws_(60, 186, 154 - 32 * o, 187 - 60 * o + 2.5 * Math.Sin(t * 13) * o); head.TY = 5 * o + 2.6 * Math.Sin(t * 13) * o; turn.TX = 9 * o; tongueTo = (.55 + .45 * Math.Sin(t * 13)) * o; Wear(t < 2.6 ? Mood.Happy : Mood.Idle, 0); break; }
                case "bark": { double o = Math.Max(Math.Exp(-Math.Pow((t - .45) * 9, 2)), Math.Exp(-Math.Pow((t - 1.0) * 9, 2))); head.TY = -8 * o; head.TX = 3 * o; turn.TX = -8 * o; Paws_(60, 186 - 6 * o, 154, 187 - 6 * o); wagTo = 1; Wear(o > .3 ? Mood.Yawn : Mood.Idle, 0); break; }
                case "wave": { double o = Soft(Up(t, .1, 2.5, .35)); Paws_(60 - 22 * o, 186 - 96 * o, 154, 187); left.TX += 8 * Math.Sin(t * 10) * o; turn.TX = -7 * o; wagTo = 1.1; Wear(t < 2.4 ? Mood.Happy : Mood.Idle, 0); break; }
                case "ball": { double x = t < 1.1 ? 14 + 50 * t / 1.1 : t < 2.6 ? 64 + 88 * (t - 1.1) / 1.5 : t < 3.1 ? 152 : 152 - 175 * (t - 3.1) / 1.2, hop = t < 1.1 ? Math.Abs(Math.Sin(t * 7)) * 12 : t < 2.6 ? Math.Sin((t - 1.1) / 1.5 * Math.PI) * 46 : t < 3.1 ? 0 : Math.Abs(Math.Sin((t - 3.1) * 6)) * 14; toy = new Point(x, 188 - hop); int way = x < 90 ? -1 : x > 132 ? 1 : 0; double a = Math.Exp(-Math.Pow((t - 1.1) * 5, 2)), b = Math.Exp(-Math.Pow((t - 2.75) * 4, 2)); Paws_(60, 186 - 16 * Up(t, .7, 1.1, .3) + 6 * a, 154 + 4 * b, 187 - 26 * Up(t, 2.0, 2.62, .3) + 6 * b); turn.TX = way * 7; head.TX = way * 5; head.TY = 4; wagTo = 1.2; Wear(t > 3.2 ? Mood.Happy : Mood.Idle, way); break; }
                default: { double q = Math.Min(1, t / 3.0), fx = 215 - 104 * Soft(q) + 34 * Math.Sin(t * 2.3) * (1 - q), fy = 20 + 71 * Soft(q) - 12 * Math.Abs(Math.Sin(t * 3.4)) * (1 - q); if (t > 3.9) { fx += (t - 3.9) * 90; fy -= (t - 3.9) * 120; } toy = new Point(fx, fy); int way = fx > 128 ? 1 : fx < 96 ? -1 : 0; bool sneeze = t > 3.55 && t < 4.0; head.TX = way * 5 * e; head.TY = sneeze ? 9 : -2 * e; turn.TX = sneeze ? 6 : way * 6 * e; wagTo = .5; Wear(sneeze ? Mood.Blink : t > 3.0 && t < 3.55 ? Mood.Surprised : Mood.Idle, way); break; }
            }
            if (t > all) Home();
        }
        bool more = Go(head, dt, 230, 21) | Go(turn, dt, 230, 19); tongue += (tongueTo - tongue) * Math.Min(1, dt * 14); return more || act.Length > 0 || asleep || tongue > .02;
    }
    void Lit(DrawingContext g, Geometry a, Brush fill, double thick) { g.DrawGeometry(null, P(glow, thick + 9, .10), a); g.DrawGeometry(null, P(glow, thick + 4, .24), a); g.DrawGeometry(fill, P(line, thick, 1), a); }
    static StreamGeometry Curve(Point a, Point b, Point c, Point d) { var s = new StreamGeometry(); using (var x = s.Open()) { x.BeginFigure(a, false, false); x.BezierTo(b, c, d, true, true); } s.Freeze(); return s; }
    static Geometry Shape(string d) { var q = Geometry.Parse(d); q.Freeze(); return q; }
    // broad shoulders that run down from the neck, and a tail that wags about its root
    static readonly Geometry body = Shape("M88,92L134,92C135,106 140,113 152,119 172,129 176,152 164,176L58,176C46,152 50,129 70,119 82,113 87,106 88,92Z"), inside = Shape("M90,92L132,92C133,107 139,115 151,121 169,130 173,152 162,175L60,175C49,152 53,130 71,121 83,115 89,107 90,92Z"), brush = Shape("M156,132C172,130 184,115 182,98 191,93 202,103 200,118 196,139 178,152 158,150Z"), hairs = Shape("M190,102C192,118 184,132 170,141"), fur = Shape("M98,128L103,139 107,133 111,148 115,133 119,139 124,128"), paw = Shape("M-14.5,3C-17,-9 -8,-12.5 0,-12.5 8,-12.5 17,-9 14.5,3 13.4,9 7,10 0,10 -7,10 -13.4,9 -14.5,3Z"), toes = Shape("M-5.2,9L-5.2,1M5.2,9L5.2,1"), all = new RectangleGeometry(new Rect(-60, -60, W + 120, H + 120)), outside = new CombinedGeometry(GeometryCombineMode.Exclude, all, inside);
    void Behind(DrawingContext g)
    {
        double dip = Math.Max(0, head.Y) * .22; g.PushTransform(new RotateTransform(Math.Sin(tail * 1.25) * (3 + 15 * wag) - 3 * wag, 160, 142)); Lit(g, brush, B(night, 1), 2.4); g.DrawGeometry(null, P(line, 1.6, .5), hairs); g.Pop();
        g.PushTransform(Body_(dip)); Lit(g, body, B(night, 1), 2.4); g.Pop();
    }
    Transform Body_(double dip) { double breath = 1 + (asleep ? .016 : .007) * Math.Sin(clock * (asleep ? 1.5 : 2.4)); return new MatrixTransform(2 - breath, 0, 0, breath, 111 * (breath - 1), 176 * (1 - breath) + yb * .4 + dip); }
    // a foreleg out of the shoulder. Its outline is drawn only where it leaves the body, so the two are one shape; on the chest a softer line tells where it runs
    void Leg(DrawingContext g, Arm a, bool r)
    {
        double lift = (1 - Math.Max(0, Math.Min(1.2, a.Down))) * 8 - 3, x = a.X, y = a.Y - lift, side = r ? 1 : -1, sx = 111 + side * 41, sy = 135 + yb * .4 + Math.Max(0, head.Y) * .22, dx = x - sx, dy = y - sy, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), half = Math.Min(d / 2, 31), knee = Math.Sqrt(Math.Max(0, 31 * 31 - half * half)) * .55; double px = -dy / d, py = dx / d; if (px * side < 0) { px = -px; py = -py; } double kx = (sx + x) / 2 + px * (knee + 2.5), ky = (sy + y) / 2 + py * (knee + 2.5); const int N = 12;
        var one = new Point[N + 1]; var two = new Point[N + 1]; for (int i = 0; i <= N; i++) { double t = i / (double)N, u = 1 - t, cx = u * u * sx + 2 * u * t * kx + t * t * x, cy = u * u * sy + 2 * u * t * ky + t * t * y, tx = 2 * u * (kx - sx) + 2 * t * (x - kx), ty = 2 * u * (ky - sy) + 2 * t * (y - ky), l = Math.Max(.01, Math.Sqrt(tx * tx + ty * ty)), w = 15.5 - 5 * t + 1.4 * Math.Sin(t * Math.PI); one[i] = new Point(cx + ty / l * w, cy - tx / l * w); two[i] = new Point(cx - ty / l * w, cy + tx / l * w); }
        Func<bool, int, StreamGeometry> make = (shut, from) => { var s = new StreamGeometry(); using (var q = s.Open()) { q.BeginFigure(one[from], shut, shut); for (int i = from + 1; i <= N; i++) q.LineTo(one[i], true, true); q.LineTo(two[N], shut, true); for (int i = N - 1; i >= from; i--) q.LineTo(two[i], true, true); if (shut) q.ArcTo(one[from], new Size(15.5, 15.5), 0, false, SweepDirection.Clockwise, true, true); } s.Freeze(); return s; };
        var whole = make(true, 0); g.PushClip(outside); g.DrawGeometry(null, P(glow, 11.4, .10), whole); g.DrawGeometry(null, P(glow, 6.4, .24), whole); g.DrawGeometry(null, P(line, 2.4 * 2, 1), whole); g.Pop(); g.DrawGeometry(B(night, 1), null, whole); g.DrawGeometry(null, P(glow, 6, .16), make(false, 3)); g.DrawGeometry(null, P(line, 1.9, .62), make(false, 3)); g.DrawGeometry(null, P(line, 2.4, 1), make(false, 7));
        double h = Math.Max(0, a.Down), ang = Math.Atan2(y - ky, x - kx) * 57.3 - 90; if (ang < -180) ang += 360; g.PushTransform(new MatrixTransform(1 + .10 * h, 0, 0, 1 - .12 * h, x, y)); g.PushTransform(new RotateTransform(Math.Abs(ang) < 60 ? ang * .5 : ang)); Lit(g, paw, B(night, 1), 2.4); g.DrawGeometry(null, P(line, 1.8, .9), toes); g.Pop(); g.Pop();
    }
    // a short collar close to the neck, with a bone that swings
    void Collar(DrawingContext g)
    {
        double y = 109 + yb * .8 + head.Y * .92, x = 111 + head.X * .7, w = 21.5; var c = Curve(new Point(x - w, y), new Point(x - w * .5, y + 7), new Point(x + w * .5, y + 7), new Point(x + w, y)); g.DrawGeometry(null, P(red, 11, .25), c); g.DrawGeometry(null, P(red, 6, 1), c); g.PushTransform(new RotateTransform(Math.Max(-38, Math.Min(38, vb * .12 + turn.VX * .10 + 5 * wag * Math.Sin(tail * 1.7))), x, y + 5)); g.PushTransform(new TranslateTransform(x, y + 12)); g.DrawGeometry(B(gold, 1), P(pale, 1, 1), Bone); g.Pop(); g.Pop();
    }
    static readonly Geometry Deck = Shape("M33,164L193,164C198,164 200.5,166 201.4,170L206,207C206.6,212 204,214 199,214L27,214C22,214 19.4,212 20,207L24.6,170C25.5,166 28,164 33,164Z"), Lip = Shape("M33,163L193,163C198.6,163 201.4,165.4 202.2,170L207.4,210C208.2,217 205,220 199,220L27,220C21,220 17.8,217 18.6,210L23.8,170C24.6,165.4 27.4,163 33,163Z");
    static readonly Geometry Bone = Shape("M-4.4,-2L4.4,-2C4.4,-5.6 9.6,-5.2 8.6,-1.5 11,1 7.9,4.9 4.8,2.3L-4.8,2.3C-7.9,4.9 -11,1 -8.6,-1.5 -9.6,-5.2 -4.4,-5.6 -4.4,-2Z");
    void Tongue(DrawingContext g) { if (tongue < .04) return; g.PushTransform(new TranslateTransform(head.X, head.Y + yb)); g.PushTransform(new RotateTransform(turn.X, 111, 113)); double l = 13 * tongue; var s = new StreamGeometry(); using (var q = s.Open()) { q.BeginFigure(new Point(106.4, 102), true, true); q.BezierTo(new Point(106, 102 + l * .8), new Point(106.5, 103 + l), new Point(111, 103 + l), true, true); q.BezierTo(new Point(115.5, 103 + l), new Point(116, 102 + l * .8), new Point(115.6, 102), true, true); } s.Freeze(); g.DrawGeometry(null, P(pink, 6, .22), s); g.DrawGeometry(B(pink, 1), P(Color.FromRgb(0xFF, 0xC2, 0xD0), 1.2, 1), s); g.DrawLine(P(Color.FromRgb(0xD8, 0x4E, 0x72), 1.2, .8), new Point(111, 103), new Point(111, 101 + l * .8)); g.Pop(); g.Pop(); }
    // what flies about while she is at it: drops, puffs, woofs, a ball, a butterfly
    void Air(DrawingContext g)
    {
        double t = actT; if (act == "shake") for (int i = 0; i < 10; i++) { double u = (t * 1.7 + i * .1) % 1, a = -Math.PI * (.08 + .84 * i / 9), d = 52 + 40 * u; double o = Up(t, .1, 1.35, .15) * (1 - u); g.DrawLine(P(line, 2.2, o), new Point(111 + Math.Cos(a) * d, 66 + Math.Sin(a) * d * .82), new Point(111 + Math.Cos(a) * (d + 7), 66 + Math.Sin(a) * (d + 7) * .82)); }
        if (act == "sniff") for (int i = 0; i < 3; i++) { double u = (t * 1.5 + i / 3.0) % 1; double way = i % 2 == 0 ? 1 : -1; g.DrawEllipse(null, P(line, 1.6, .7 * (1 - u) * Up(t, .2, 2.6, .3)), new Point(111 + head.X + way * (11 + 15 * u), 103 + head.Y - 3 * u), 2 + 4.5 * u, 1.6 + 3 * u); }
        if (act == "bark") foreach (double at in new[] { .45, 1.0 }) { double u = (t - at + .06) / .42; if (u > 0 && u < 1) for (int i = 0; i < 3; i++) foreach (int way in new[] { -1, 1 }) { double k = 40 + 34 * u + i * 9; g.DrawGeometry(null, P(line, 2.4, (1 - u) * (1 - i * .25)), Curve(new Point(111 + way * k, 74), new Point(111 + way * (k + 7), 84), new Point(111 + way * (k + 7), 96), new Point(111 + way * k, 106))); } }
        if (act == "scratch") for (int i = 0; i < 3; i++) { double u = (t * 3 + i / 3.0) % 1; g.DrawLine(P(line, 1.8, .7 * (1 - u) * Up(t, .4, 2.2, .2)), new Point(176 + 10 * u, 44 + i * 9), new Point(183 + 12 * u, 40 + i * 9)); }
        if (act == "ball") { double o = Up(t, 0, 4.4, .25); g.PushOpacity(o); g.DrawEllipse(B(red, .25), null, toy, 15, 15); g.DrawEllipse(B(red, 1), P(Color.FromRgb(0xFF, 0xC9, 0xC4), 1.6, 1), toy, 9.5, 9.5); g.PushTransform(new RotateTransform(toy.X * 6, toy.X, toy.Y)); g.DrawGeometry(null, P(Color.FromRgb(0xFF, 0xF0, 0xEE), 1.8, .9), Curve(new Point(toy.X - 8, toy.Y - 4), new Point(toy.X - 2, toy.Y), new Point(toy.X + 2, toy.Y), new Point(toy.X + 8, toy.Y - 4))); g.Pop(); g.Pop(); }
        if (act == "butterfly") { double f = Math.Abs(Math.Sin(t * 16)) * .8 + .2, o = Up(t, 0, 4.9, .3); var c = Color.FromRgb(0xFF, 0xB8, 0x5A); g.PushOpacity(o); g.PushTransform(new TranslateTransform(toy.X, toy.Y)); g.PushTransform(new RotateTransform(12 * Math.Sin(t * 3))); foreach (int way in new[] { -1, 1 }) { g.DrawEllipse(B(c, .9), P(pale, 1.2, 1), new Point(way * 5.6 * f, -3), 5.4 * f, 5.6); g.DrawEllipse(B(pink, .9), P(pale, 1, 1), new Point(way * 4.2 * f, 4), 3.8 * f, 3.8); } g.DrawLine(P(night, 2.4, 1), new Point(0, -5), new Point(0, 6)); g.DrawLine(P(pale, 1, 1), new Point(0, -5), new Point(-3, -10)); g.DrawLine(P(pale, 1, 1), new Point(0, -5), new Point(3, -10)); g.Pop(); g.Pop(); g.Pop(); }
        if (act == "yawn") { double u = (t - .7) / 1.6; if (u > 0 && u < 1) g.DrawEllipse(null, P(line, 1.6, .5 * (1 - u)), new Point(111 + 34 * u, 92 - 26 * u), 3 + 5 * u, 3 + 5 * u); }
    }
    internal double Where(int vk, bool down = false) { var q = Place(Cells[CellOf(vk)]); return down ? q.Y : flip ? W - q.X - q.Width : q.X; }
    internal bool Quiet { get { return act.Length == 0 && !asleep && !hears && Math.Abs(head.X) + Math.Abs(head.Y) + Math.Abs(turn.X) < .5; } }
    // for a film: one thing after another
    internal void Play(string a, double seconds) { Do(a); Pose(seconds); }
    void Before(DrawingContext g)
    {
        g.PushTransform(Body_(Math.Max(0, head.Y) * .22)); g.DrawGeometry(null, P(line, 2, .7), fur); g.Pop();
        g.DrawGeometry(null, P(glow, 12, .10), Lip); g.DrawGeometry(null, P(glow, 6, .2), Lip); g.DrawGeometry(B(Color.FromRgb(0x05, 0x08, 0x10), 1), P(line, 2.2, 1), Lip); g.DrawGeometry(Mat.Down(Color.FromRgb(0x1A, 0x22, 0x33), Color.FromRgb(0x0D, 0x12, 0x1E)), P(line, 1.1, .55), Deck);
        for (int i = 0; i < Cells.Length; i++)
        {
            var q = Place(Cells[i]); double l = lit[i]; int vk = Cells[i].Vk; bool mark = vk == 0x0D || vk == 0x08; var side = B(Color.FromRgb(0x04, 0x07, 0x0E), 1); var top = mark ? Color.FromRgb(0x8E, 0x3B, 0x3A) : vk == 0x20 || vk < 0x30 || vk > 0x5A ? Color.FromRgb(0x2A, 0x36, 0x4C) : Color.FromRgb(0x3A, 0x49, 0x63);
            g.DrawRoundedRectangle(side, null, new Rect(q.X, q.Y + 1.7, q.Width, q.Height), 2.2, 2.2); q.Offset(0, 1.3 * l); if (l > 0) g.DrawRoundedRectangle(B(glow, .45 * l), null, new Rect(q.X - 2.4, q.Y - 2.4, q.Width + 4.8, q.Height + 4.8), 4, 4); g.DrawRoundedRectangle(B(Color.FromRgb((byte)(top.R + (line.R - top.R) * l), (byte)(top.G + (line.G - top.G) * l), (byte)(top.B + (line.B - top.B) * l)), 1), null, q, 2.2, 2.2); g.DrawRoundedRectangle(B(Colors.White, .10), null, new Rect(q.X + 1.2, q.Y + .8, Math.Max(0, q.Width - 2.4), q.Height * .38), 1.4, 1.4);
        }
        // the mouse on its mat, with a cord that follows
        g.DrawRoundedRectangle(B(night, .9), P(glow, 1.4, .5), new Rect(212, BY + 1, 54, 51), 9, 9); double mx = mouse.X, my = mouse.Y; g.DrawGeometry(null, P(line, 1.5, .55), Curve(new Point(mx, my + 12), new Point(mx, my + 30), new Point(222, 226), new Point(205, 216))); g.PushTransform(new MatrixTransform(flip ? 1 : -1, 0, 0, -1, mx, my)); MouseAt(g, 0, 0, 1, held1, held2, wheel); g.Pop();
        Collar(g); Tongue(g); Phones(g); Leg(g, left, false); Leg(g, right, true); Air(g); Pops(g, false);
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
            double x = Math.Max(w / 2 + 3, Math.Min(W - w / 2 - 3, p.X + p.Drift * p.T)), y = p.Y - up - 6; g.PushOpacity(a); g.PushTransform(new TranslateTransform(x, y)); g.PushTransform(new ScaleTransform(flip ? -1 : 1, 1)); g.PushTransform(new RotateTransform(p.Lean * (1 - .5 * s))); g.PushTransform(new ScaleTransform(s, s));
            var r = new Rect(-w / 2, -h / 2, w, h); if (p.Button > 0) Tag(g, p); else
            {
                g.DrawRoundedRectangle(B(glow, .16), null, new Rect(r.X - 5, r.Y - 5, w + 10, h + 12), 11, 11); g.DrawRoundedRectangle(B(Color.FromRgb(0x7F, 0x93, 0xAE), 1), null, new Rect(r.X, r.Y + 3.4, w, h), 7, 7); g.DrawRoundedRectangle(Mat.Down(Color.FromRgb(255, 255, 255), Color.FromRgb(0xD9, 0xE6, 0xF2)), null, r, 7, 7); g.DrawRoundedRectangle(null, P(Colors.White, 1, .9), new Rect(r.X + 2.6, r.Y + 2, w - 5.2, h - 5), 5, 5);
                if (letters) g.DrawText(text, new Point(-text.Width / 2, -text.Height / 2 - .6)); else { var ink = B(Color.FromRgb(0x2A, 0x3A, 0x55), 1); g.DrawEllipse(ink, null, new Point(0, 2.6), 4.8, 3.9); foreach (var t in new[] { new Point(-5.4, -1.6), new Point(-1.9, -4.6), new Point(1.9, -4.6), new Point(5.4, -1.6) }) g.DrawEllipse(ink, null, t, 1.7, 2.1); }
            }
            g.Pop(); g.Pop(); g.Pop(); g.Pop(); g.Pop();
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
    internal void Pose(double seconds) { for (double t = 0; t < seconds; t += .016) { Move(.016); pup.Move(.016); } }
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
