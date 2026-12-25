using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// The study room: Germu at her desk by the window, a city in the rain outside, and your focus timer. She types while a round runs, and rests with you in the break. Everything is drawn here, in lines of light.
class StudyRoom : Big
{
    const double W = 1536, H = 864; readonly Typist she = new Typist(); readonly Air air = new Air { Width = W, Height = H }; readonly TextBlock time = Word("", 74, FontWeights.Light, 1), phase = Word("", 17, FontWeights.SemiBold, .7), clock = Word("", 17, FontWeights.SemiBold, .6); readonly StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal }, noise = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) }; readonly DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) }; readonly Random dice = new Random(); double tapAt, seen, moved; bool right, down; Mood mood = Mood.Idle; Point at; string shown = "";
    internal static bool Pretend; static bool Works { get { return Pretend || FocusTimer.InRound; } }   // Pretend: for pictures
    public static void Start() { App.Open(new StudyRoom()); }
    static TextBlock Word(string s, double size, FontWeight w, double a) { return new TextBlock { Text = s, FontSize = size, FontWeight = w, Foreground = Mat.S(Color.FromArgb((byte)(255 * a), 0xE8, 0xF4, 0xFF)) }; }
    public StudyRoom() : base("Study room")
    {
        var set = new Canvas { Width = W, Height = H }; set.Children.Add(new Still_ { Width = W, Height = H }); set.Children.Add(air); she.LayoutTransform = new ScaleTransform(2.25, 2.25); Canvas.SetLeft(she, 768 - 158 * 2.25 / 2); Canvas.SetTop(she, 432); set.Children.Add(she); Room.Children.Add(new Viewbox { Child = set, Stretch = Stretch.UniformToFill });
        var top = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 44, 56, 0) }; foreach (var x in new FrameworkElement[] { phase, time, acts, noise }) { x.HorizontalAlignment = HorizontalAlignment.Right; top.Children.Add(x); } Room.Children.Add(top); clock.Margin = new Thickness(56, 48, 0, 0); clock.HorizontalAlignment = HorizontalAlignment.Left; clock.VerticalAlignment = VerticalAlignment.Top; Room.Children.Add(clock);
        FocusTimer.Changed += Paint; Sounds.Changed += Paint; Closed += (s, e) => { FocusTimer.Changed -= Paint; Sounds.Changed -= Paint; t.Stop(); }; t.Tick += (s, e) => Beat(.033); MouseMove += (s, e) => { var p = e.GetPosition(this); if ((p - at).Length > 4) { at = p; moved = seen; } };
        KeyDown += (s, e) => { if (e.Key == Key.Space) { e.Handled = true; Toggle(); } }; Loaded += (s, e) => { Paint(); she.Show(Mood.Idle); if (App.Shooting) return; t.Start(); she.Rise(); };
    }
    static void Toggle() { if (FocusTimer.Running) FocusTimer.Pause(); else if (FocusTimer.Active) FocusTimer.Resume(); else FocusTimer.StartPomodoro(); }
    void Paint()
    {
        bool on = FocusTimer.Active; time.Text = on ? FocusTimer.Label() : DateTime.Now.ToString("h:mm"); phase.Text = on ? FocusTimer.Running ? FocusTimer.Phase : FocusTimer.Phase + ", paused" : "Ready when you are"; clock.Text = on ? DateTime.Now.ToString("t") : DateTime.Now.ToString("dddd, d MMMM");
        string key = on + "." + FocusTimer.Running + Sounds.Now; if (key == shown) return; shown = key; acts.Children.Clear(); acts.Children.Add(Pill(on ? FocusTimer.Running ? "Pause" : "Go on" : "Start a focus round", Toggle, !on)); if (on) acts.Children.Add(Pill("Stop", FocusTimer.Reset, false));
        noise.Children.Clear(); foreach (int i in new[] { 0, 4, 5, 3 }) { string id = Sounds.Ids[i]; bool plays = Sounds.Has(id); noise.Children.Add(Pill(Sounds.Names[i], () => { if (plays) Sounds.Stop(); else Sounds.Play(id); }, plays)); }
    }
    static Border Pill(string s, Action a, bool lit) { var b = Kit.Pill(s, a); b.Background = lit ? (Brush)UI.Accent : Mat.S(Color.FromArgb(0x5A, 20, 22, 34)); ((TextBlock)b.Child).Foreground = lit ? UI.OnAccent : Brushes.White; b.Margin = new Thickness(7, 0, 0, 0); b.Focusable = false; return b; }

    // what she does: types in bursts while a round runs, is glad in the break, dozes when nothing happens for long
    internal static Mood Does(bool round, bool brk, double idle) { return round ? Mood.Idle : brk ? Mood.Happy : idle > 90 ? Mood.Sleep : Mood.Idle; }
    void Beat(double dt)
    {
        seen += dt; air.Now = seen; air.InvalidateVisual(); double show = seen - moved < 5 || !FocusTimer.Active ? 1 : 0; foreach (var x in new UIElement[] { acts, noise }) { double o = x.Opacity + (show - x.Opacity) * .1; x.Opacity = o; } Cursor = show > 0 ? Cursors.Arrow : Cursors.None;
        var m = Does(Works, FocusTimer.Running && FocusTimer.OnBreak, seen); if (m == Mood.Idle && seen % 5.2 < .17) m = Mood.Blink; else if (m == Mood.Idle && !Works && seen % 17 > 14) m = Mood.Tilt; if (m != mood) { mood = m; she.Show(m); }
        if (down && seen > tapAt + .07) { she.Tap(right, false); down = false; } if (Works && seen > tapAt + .1 && seen % 9 < 6.4 && dice.NextDouble() < .24) { right = !right ^ dice.Next(4) == 0; she.Tap(right, true); down = true; tapAt = seen; }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(study room|study with germu|lofi( room)?|lo-fi)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE82D", Text = "Study room", Kind = "Germu at her desk, rain outside, your focus timer", Act = Start }; }

    static Pen P(uint c, double w, double a = 1) { var k = UI.B(c).Color; return new Pen(Mat.S(Color.FromArgb((byte)(255 * a), k.R, k.G, k.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
    static void Neon(DrawingContext g, Geometry s, uint line, uint glow, double w = 2.4) { g.DrawGeometry(null, P(glow, w + 12, .08), s); g.DrawGeometry(null, P(glow, w + 5, .2), s); g.DrawGeometry(null, P(line, w), s); }
    static readonly Rect pane = new Rect(388, 64, 760, 420);

    // what stands still: the wall, the city, the desk and the things on it
    class Still_ : FrameworkElement
    {
        protected override void OnRender(DrawingContext g)
        {
            g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(16, 15, 32), Color.FromRgb(9, 10, 20), 90), null, new Rect(0, 0, W, H)); g.DrawRectangle(new RadialGradientBrush(Color.FromArgb(0x70, 0xFF, 0xB0, 0x5C), Color.FromArgb(0, 0xFF, 0xB0, 0x5C)) { Center = new Point(.235, .66), GradientOrigin = new Point(.235, .66), RadiusX = .26, RadiusY = .42 }, null, new Rect(0, 0, W, H));
            g.PushClip(new RectangleGeometry(pane, 14, 14)); g.DrawRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(9, 14, 44), 0), new GradientStop(Color.FromRgb(36, 28, 84), .6), new GradientStop(Color.FromRgb(98, 48, 104), 1) }, 90), null, pane);
            g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x60, 0xE8, 0xEE, 0xFF), Color.FromArgb(0, 0xE8, 0xEE, 0xFF)), null, new Point(990, 160), 110, 110); g.DrawGeometry(Mat.S(Color.FromRgb(0xEC, 0xF1, 0xFF)), null, Geometry.Combine(new EllipseGeometry(new Point(990, 160), 30, 30), new EllipseGeometry(new Point(1003, 152), 26, 26), GeometryCombineMode.Exclude, null));
            var r = new Random(11); for (int row = 0; row < 2; row++) { double x = pane.Left - 10; while (x < pane.Right) { double w = 44 + r.Next(62), h = (row == 0 ? 170 : 90) + r.Next(120); var c = row == 0 ? Color.FromRgb(24, 24, 62) : Color.FromRgb(12, 13, 34); g.DrawRectangle(Mat.S(c), null, new Rect(x, pane.Bottom - h, w, h)); for (double yy = pane.Bottom - h + 12; yy < pane.Bottom - 10; yy += 15) for (double xx = x + 8; xx < x + w - 10; xx += 12) if (r.Next(10) < (row == 0 ? 3 : 4)) g.DrawRectangle(Mat.S(r.Next(4) == 0 ? Color.FromArgb(0xC0, 0x7F, 0xE0, 0xFF) : Color.FromArgb((byte)(0x70 + r.Next(0x80)), 0xFF, 0xC8, 0x78)), null, new Rect(xx, yy, 5, 7)); x += w + (row == 0 ? 2 : 8); } } g.Pop();
        }
    }
    // what moves: rain, its drops on the glass, the frame over them, steam, the light of the lamp
    class Air : FrameworkElement
    {
        public double Now; static double Any(double n) { double x = Math.Sin(n * 127.1 + 3.7) * 43758.5453; return x - Math.Floor(x); }
        protected override void OnRender(DrawingContext g)
        {
            double t = Now; g.PushClip(new RectangleGeometry(pane, 14, 14)); var far = P(0xFF9FC4FF, 1, .22); var near = P(0xFFD4E6FF, 1.6, .34); for (int i = 0; i < 110; i++) { bool close = i % 3 == 0; double u = (Any(i) + t * (close ? 1.5 : 1.05) * (.85 + .3 * Any(i + .3))) % 1, x = pane.Left - 30 + (pane.Width + 70) * Any(i + .6) - u * 34, y = pane.Top - 30 + u * (pane.Height + 60), l = close ? 26 : 16; g.DrawLine(close ? near : far, new Point(x, y), new Point(x - l * .08, y + l)); }
            for (int i = 0; i < 16; i++) { double life = 5 + 6 * Any(i + 5), u = (t / life + Any(i + 7)) % 1, k = Math.Floor(t / life + Any(i + 7)), x = pane.Left + pane.Width * Any(i * 3 + k * 1.7), y = pane.Top + pane.Height * (Any(i + k) * .5 + Math.Pow(u, 3) * .6); g.DrawEllipse(Mat.S(Color.FromArgb((byte)(90 * Math.Min(1, (1 - u) * 6)), 0xDC, 0xEC, 0xFF)), null, new Point(x, y), 2.2, 3.4); } g.Pop();
            Neon(g, new RectangleGeometry(pane, 14, 14), 0xFFC9F0FA, 0xFF4FC3F0, 3); g.DrawLine(P(0xFFC9F0FA, 2, .7), new Point(768, pane.Top), new Point(768, pane.Bottom)); g.DrawLine(P(0xFFC9F0FA, 2, .7), new Point(pane.Left, 232), new Point(pane.Right, 232)); Neon(g, new LineGeometry(new Point(360, 498), new Point(1176, 498)), 0xFFC9F0FA, 0xFF4FC3F0, 4);
            // the desk
            Neon(g, new RectangleGeometry(new Rect(196, 708, 1144, 18), 9, 9), 0xFFE9D7FF, 0xFFA06CFF, 3); foreach (double x in new[] { 258.0, 1278 }) Neon(g, new LineGeometry(new Point(x, 728), new Point(x, 860)), 0xFFE9D7FF, 0xFFA06CFF, 3);
            // the lamp, a little alive
            double lamp = .92 + .05 * Math.Sin(t * 2.1) + .03 * Math.Sin(t * 5.3); g.PushOpacity(lamp); g.DrawGeometry(new LinearGradientBrush(Color.FromArgb(0x66, 0xFF, 0xC4, 0x6E), Color.FromArgb(0, 0xFF, 0xC4, 0x6E), 90), null, Geometry.Parse("M342 560 L436 548 L530 706 L300 706 Z")); g.Pop(); Neon(g, Geometry.Parse("M270 706 H350 M310 706 L286 604 L372 520 M334 556 L350 500 Q382 484 410 500 L444 544 Z"), 0xFFFFE2AE, 0xFFFFA63D, 3);
            // a cup with steam
            Neon(g, Geometry.Parse("M1010 656 V690 Q1010 706 1026 706 H1050 Q1066 706 1066 690 V656 Z M1066 664 Q1084 664 1084 678 Q1084 692 1066 692"), 0xFFFFD3E2, 0xFFFF5C9A, 2.6); for (int i = 0; i < 3; i++) { double u = (t / 3.4 + i / 3.0) % 1, x = 1026 + i * 12 + 6 * Math.Sin(u * 6 + i); g.DrawEllipse(null, P(0xFFFFFFFF, 2, .28 * Math.Sin(u * Math.PI)), new Point(x, 646 - 46 * u), 3 + 5 * u, 6 + 4 * u); }
            // books and a plant
            Neon(g, new RectangleGeometry(new Rect(1126, 684, 130, 22), 4, 4), 0xFFB9F6CA, 0xFF30D158, 2.4); Neon(g, new RectangleGeometry(new Rect(1138, 660, 112, 22), 4, 4), 0xFFFFE08A, 0xFFFFB020, 2.4); Neon(g, new RectangleGeometry(new Rect(1130, 636, 104, 22), 4, 4), 0xFFBFD8FF, 0xFF3E8BFF, 2.4); double sway = Math.Sin(t * .8) * 4; Neon(g, Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M1160 634 L1166 606 H1200 L1206 634 Z M1183 606 Q1180 570 {0:0.0} 548 Q{1:0.0} 580 1183 606 M1183 606 Q1190 560 {2:0.0} 544 Q{3:0.0} 586 1183 606 M1183 606 Q1182 566 {4:0.0} 530", 1156 + sway, 1156 + sway, 1218 + sway, 1212 + sway, 1187 + sway)), 0xFFA9F5BC, 0xFF22C55E, 2.4);
        }
    }
}
