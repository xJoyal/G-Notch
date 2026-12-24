using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Germu types along: a small desk at the edge of the screen, her left paw goes down for the keys on the left, her right one for the right. That side is all it ever knows of a key. Drag her anywhere; not in full screen.
class Paws : Window
{
    const double W = 158, H = 132; static Paws her; static volatile bool on; static readonly bool[] held = new bool[256];
    public static bool On { get { return Settings.Bool("pet.paws", false); } }
    public static void Start() { Settings.Changed += Set_; Set_(); }
    static void Set_() { on = On && Settings.Enabled && !App.Shooting; if (on && her == null) { her = new Paws(); her.Closed += (s, e) => her = null; her.Show(); } else if (!on && her != null) her.Go_(); }
    // from the keyboard hook, for every key: only says which side, and leaves
    public static void Key(int vk, bool press) { if (!on || her == null || vk < 0 || vk > 255 || vk >= 0xAD && vk <= 0xB7 || held[vk] == press) return; held[vk] = press; bool right = TypeSound.Place(vk) > .47; her.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (her != null) her.Tap(right, press); })); }

    readonly Typist she = new Typist(); readonly DispatcherTimer life = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; readonly Queue<DateTime> taps = new Queue<DateTime>(); DateTime last = DateTime.Now, wink = DateTime.Now; bool going;
    Paws()
    {
        UI.Overlay(this, true); Title = "Germu's paws"; Width = W; Height = H; double k = Settings.Num("paws.size", 1, .7, 1.6); Width *= k; Height *= k; Left = Scr.L + Settings.Num("paws.x", .84, 0, .98) * Scr.W; Top = Scr.T + Settings.Num("paws.y", .80, 0, .96) * Scr.H; Left = Math.Min(Left, Scr.R - Width); Top = Math.Min(Top, Scr.B - Height);
        var hold = new Border { Width = W, Height = H, Background = Mat.S(Color.FromArgb(1, 0, 0, 0)), Cursor = Cursors.Hand }; Content = new Viewbox { Child = new Canvas { Width = W, Height = H, Children = { hold, she } } };
        hold.MouseLeftButtonDown += (s, e) => { double x = Left, y = Top; try { DragMove(); } catch (InvalidOperationException) { } if (Math.Abs(Left - x) + Math.Abs(Top - y) > 4) Settings.Set("paws.x", Math.Max(0, (Left - Scr.L) / Scr.W).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), "paws.y", Math.Max(0, (Top - Scr.T) / Scr.H).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)); else { last = DateTime.Now; glad = DateTime.Now.AddSeconds(2.6); Look(); } };
        hold.MouseRightButtonUp += (s, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / Scr.K, p.Y / Scr.K).Header("Germu's paws"); foreach (var z in new[] { Tuple.Create("Small", "0.8"), Tuple.Create("Medium", "1"), Tuple.Create("Large", "1.35") }) { var q = z; m.Item("\uE8A3", q.Item1, () => { Settings.Set("paws.size", q.Item2); double f = double.Parse(q.Item2, System.Globalization.CultureInfo.InvariantCulture); double r = Left + Width, b = Top + Height; Width = W * f; Height = H * f; Left = r - Width; Top = b - Height; }); } m.Line().Item("\uE711", "Put them away", () => Settings.Set("pet.paws", false)).Show(); };
        life.Tick += (s, e) => Look(); Loaded += (s, e) => { Look(); life.Start(); if (Motions.Any) { Opacity = 0; UI.Animate(this, OpacityProperty, 1, 200); she.Rise(); } }; Closed += (s, e) => { life.Stop(); };
    }
    DateTime glad; Mood mood;
    // how she feels while you type: quick makes her glad, a long rest makes her sleep
    internal static Mood Feels(double perSecond, double rest) { return rest > 45 ? Mood.Sleep : perSecond > 5.5 ? Mood.Happy : Mood.Idle; }
    void Look()
    {
        bool full = Native.ForegroundIsFullscreen(); var v = full ? Visibility.Hidden : Visibility.Visible; if (Visibility != v) Visibility = v; if (full) return; var now = DateTime.Now; while (taps.Count > 0 && (now - taps.Peek()).TotalSeconds > 2) taps.Dequeue();
        var m = now < glad ? Mood.Love : Feels(taps.Count / 2.0, (now - last).TotalSeconds); if (m == Mood.Idle && now > wink) { m = Mood.Blink; wink = now.AddSeconds(3 + now.Millisecond / 400.0); } if (m == mood && m != Mood.Idle && m != Mood.Blink) return; mood = m; she.Show(m);
    }
    void Tap(bool right, bool press) { if (going || !IsVisible) return; if (press) { last = DateTime.Now; taps.Enqueue(last); if (mood == Mood.Sleep) Look(); } she.Tap(right, press); }
    void Go_() { if (going) return; going = true; if (!Motions.Any) { Close(); return; } var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }

    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(germu(?:'s)? )?(paws|bongo( cat)?|typing pet)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE765", Text = On ? "Put Germu's paws away" : "Let Germu type along", Kind = "Her paws go down with your keys", Act = () => Settings.Set("pet.paws", !On) }; }
}

// Germu at her keyboard, 158 x 132: used at the edge of the screen and in the study room
class Typist : Canvas
{
    const double W = 158, H = 132; readonly Pup pup = new Pup { Width = 122, Height = 100.6 }; readonly Desk desk = new Desk { Width = W, Height = H }; readonly TranslateTransform bob = new TranslateTransform(); readonly SpringRun run; double yb, vb;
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
        static readonly Color edge = Color.FromRgb(0x2B, 0x1A, 0x12); static readonly Brush cream = Mat.S(Color.FromRgb(0xF8, 0xE6, 0xCB));   // her light paws
        Pen P(Color c, double w, double a) { return new Pen(Mat.S(Color.FromArgb((byte)(255 * a), c.R, c.G, c.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
        protected override void OnRender(DrawingContext g)
        {
            var night = Mat.S(Color.FromArgb(0xF4, 9, 13, 22)); var board = new Rect(17, 104, W - 34, 17); g.DrawRoundedRectangle(night, P(Glow, 7, .13), board, 6, 6); g.DrawRoundedRectangle(null, P(Line, 2, 1), board, 6, 6);
            for (int r = 0; r < 2; r++) for (int i = 0; i < 11; i++) { double lit = Lit[i > 5 ? 1 : 0]; g.DrawRoundedRectangle(Mat.S(Color.FromArgb((byte)(50 + 190 * lit), Line.R, Line.G, Line.B)), null, new Rect(24 + i * 10.2 + r * 1.6, 108 + r * 5.4, 6.4, 3), 1.2, 1.2); }
            for (int k = 0; k < 2; k++)
            {
                double x = k == 0 ? 37 : W - 37, y = 92 + 11 * At[k], w = 12.5 + 1.6 * Math.Max(0, At[k]), h = 9.6 - 1.4 * Math.Max(0, At[k]); if (Lit[k] > .02) g.DrawEllipse(null, P(Glow, 2, .6 * Lit[k]), new Point(x, 104), 15 + 12 * (1 - Lit[k]), 6 + 5 * (1 - Lit[k])); var c = new Point(x, y);
                g.DrawEllipse(null, P(Glow, 6, .22), c, w, h); g.DrawEllipse(cream, P(edge, 1.8, 1), c, w, h); foreach (double t in new[] { -3.8, 3.8 }) g.DrawLine(P(edge, 1.7, 1), new Point(x + t, y + h * .25), new Point(x + t, y + h * .72));
            }
        }
    }
}
