using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// "candle for Grandma": a candle that burns down in an hour. The flame bends away from the mouse; a quick swipe through it blows it out, a click lights it again.
class Candle : Window
{
    const double W = 230, H = 270, Foot = 226, Tall = 104; internal const double Hour = 60; static Candle here;
    readonly string name; readonly View view; readonly DispatcherTimer beat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) }; readonly Random r = new Random(); readonly List<double[]> smoke = new List<double[]>();
    double burned, t, lean, v, size = .02, vs, was = double.NaN, wind; bool lit = true, moved; DateTime last = DateTime.UtcNow, kept = DateTime.UtcNow;
    // what is left of it, 1 to 0
    internal static double Left_(double minutes) { return Math.Max(0, Math.Min(1, 1 - minutes / Hour)); }
    // minutes burned | left | top | for whom; null when there is none
    internal static string[] Read(string s) { var p = (s ?? "").Split(new[] { '|' }, 4); double a, b, c; return p.Length == 4 && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a) && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b) && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out c) && a >= 0 && a < Hour ? p : null; }
    public static void Start() { var p = Read(Settings.Get("candle", "")); if (p == null || !Settings.Enabled) return; Func<int, double> n = i => double.Parse(p[i], CultureInfo.InvariantCulture); Light(p[3], n(0), n(1), n(2)); }
    public static void Light(string name) { Light(name, 0, Scr.L + Scr.W * .78, Scr.T + Scr.H * .52); }
    static void Light(string name, double burned, double x, double y) { if (here != null) here.Close(); here = new Candle(name, burned); here.Left = Math.Max(Scr.L - 60, Math.Min(Scr.L + Scr.W - W + 60, x)); here.Top = Math.Max(Scr.T, Math.Min(Scr.T + Scr.H - H, y)); here.Show(); here.Keep(); }
    internal Candle(string name, double burned)
    {
        this.name = name.Trim(); this.burned = burned; UI.Overlay(this, true); Title = "Candle"; Width = W; Height = H; Content = view = new View(this); Cursor = Cursors.Hand; beat.Tick += (s, e) => Beat(); Loaded += (s, e) => beat.Start(); Closed += (s, e) => { beat.Stop(); if (here == this) here = null; };
        MouseLeftButtonDown += (s, e) => { e.Handled = true; double x = Left, y = Top; try { DragMove(); } catch (InvalidOperationException) { } moved = Math.Abs(Left - x) + Math.Abs(Top - y) > 4; if (moved) Keep(); else if (lit) Out(); else { lit = true; last = DateTime.UtcNow; beat.Start(); } };
        MouseRightButtonUp += (s, e) => { e.Handled = true; Settings.Set("candle", ""); Close(); };
    }
    void Keep() { kept = DateTime.UtcNow; var c = CultureInfo.InvariantCulture; Settings.Set("candle", Left_(burned) > 0 ? burned.ToString("0.0", c) + "|" + Left.ToString("0", c) + "|" + Top.ToString("0", c) + "|" + name : ""); }
    double Top_ { get { return Foot - 14 - (Tall - 14) * Left_(burned); } }   // where the wax ends
    void Out() { if (!lit) return; lit = false; for (int i = 0; i < 14; i++) smoke.Add(new[] { W / 2 + r.NextDouble() * 4 - 2, Top_ - 12, -i * .09, r.NextDouble() * 6.28 }); }
    void Beat()
    {
        var now = DateTime.UtcNow; double dt = Math.Min(.1, (now - last).TotalSeconds); if (lit) burned += Math.Min(1, (now - last).TotalMinutes); last = now; if (Native.ForegroundIsFullscreen()) return; var m = System.Windows.Forms.Control.MousePosition; double x = m.X / Scr.K - Left - W / 2, y = m.Y / Scr.K - Top - (Top_ - 24);
        if (Mouse.LeftButton == MouseButtonState.Pressed) was = double.NaN; Air(dt, x, y); if (lit && Left_(burned) <= 0) Out(); if ((now - kept).TotalMinutes > 1) Keep(); if (!lit && smoke.Count == 0 && size < .02) { Keep(); beat.Stop(); if (Left_(burned) <= 0) Close(); }
    }
    // the mouse beside the flame moves the air; x and y are seen from the flame
    internal void Air(double dt, double x, double y)
    {
        t += dt; double speed = double.IsNaN(was) || dt <= 0 ? 0 : (x - was) / dt; was = x; double near = Math.Exp(-(x * x + y * y) / 5200.0); wind += (speed * near * .05 - wind) * Math.Min(1, dt * 9); if (lit && Math.Abs(speed) > 1500 && Math.Abs(x) < 70 && Math.Abs(y) < 34) Out();
        for (int i = 0; i < 3; i++) { double d = dt / 3, a = wind + 3.4 * Math.Sin(t * 1.7) + 2.2 * Math.Sin(t * 4.3 + 1) - (near > .25 ? Math.Sign(x) * 7 * near : 0); v += ((a - lean) * 60 - v * 7) * d; lean += v * d; double to = lit ? 1 + .05 * Math.Sin(t * 9.1) + .04 * Math.Sin(t * 14.7) : 0; vs += ((to - size) * (lit ? 90 : 260) - vs * (lit ? 9 : 30)) * d; size = Math.Max(0, size + vs * d); }
        lean = Math.Max(-34, Math.Min(34, lean)); foreach (var s in smoke) { s[2] += dt; if (s[2] > 0) { s[1] -= 34 * dt; s[0] += (Math.Sin(s[2] * 2.6 + s[3]) * 9 + wind) * dt; } } smoke.RemoveAll(s => s[2] > 2.6); view.InvalidateVisual();
    }

    class View : FrameworkElement
    {
        readonly Candle c; public View(Candle c) { this.c = c; Width = W; Height = H; } static Color C(int a, int rgb) { return Color.FromArgb((byte)Math.Max(0, Math.Min(255, a)), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); } static Brush Glow(Color a, Color b) { var g = new RadialGradientBrush(a, b); g.Freeze(); return g; }
        static readonly Brush halo = Glow(C(120, 0xFFB45A), C(0, 0xFF9A3C)), warm = Glow(C(150, 0xFFE2A0), C(0, 0xFFC060)), hit = Mat.S(C(1, 0)); static readonly Pen drip = new Pen(Mat.S(C(255, 0xFFF1DA)), 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        static Geometry Flame(double h, double w, double lean, double up) { var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(new Point(0, up), true, true); o.BezierTo(new Point(-w, up - h * .12), new Point(-w * .95 + lean * .3, -h * .5), new Point(lean, -h), true, true); o.BezierTo(new Point(w * .95 + lean * .3, -h * .5), new Point(w, up - h * .12), new Point(0, up), true, true); } g.Freeze(); return g; }
        protected override void OnRender(DrawingContext g)
        {
            double x = W / 2, top = c.Top_, s = Math.Min(1.2, c.size), h = Foot - top; g.DrawRectangle(hit, null, new Rect(x - 40, top - 54, 80, Foot - top + 60)); if (s > .02) { g.DrawEllipse(halo, null, new Point(x, top - 20), 108 * s, 100 * s); }
            g.DrawEllipse(Mat.S(C(70, 0)), null, new Point(x, Foot + 5), 56, 9); g.DrawEllipse(new LinearGradientBrush(C(255, 0x8C6A3E), C(255, 0x4A3520), 90), null, new Point(x, Foot + 1), 48, 10); g.DrawEllipse(new LinearGradientBrush(C(255, 0xE2B978), C(255, 0x8A6234), 90), null, new Point(x, Foot - 2), 45, 8.5);   // the brass plate
            var wax = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; wax.GradientStops.Add(new GradientStop(C(255, 0xC9B08C), 0)); wax.GradientStops.Add(new GradientStop(C(255, 0xFFF6E4), .38)); wax.GradientStops.Add(new GradientStop(C(255, 0xF2DDBB), .7)); wax.GradientStops.Add(new GradientStop(C(255, 0xA98E69), 1)); var body = new StreamGeometry(); using (var o = body.Open()) { o.BeginFigure(new Point(x - 21, top), true, true); o.LineTo(new Point(x - 21, Foot - 4), true, true); o.ArcTo(new Point(x + 21, Foot - 4), new Size(21, 6), 0, false, SweepDirection.Counterclockwise, true, true); o.LineTo(new Point(x + 21, top), true, true); } g.DrawGeometry(wax, null, body);
            if (s > .02) g.DrawGeometry(new LinearGradientBrush(C((int)(190 * s), 0xFFB45E), C(0, 0xFFB45E), 90) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, top), EndPoint = new Point(0, top + 58) }, null, body);   // the light shines through the wax
            foreach (var d in new[] { new[] { -17.0, .42 }, new[] { -8, .2 }, new[] { 13, .55 }, new[] { 19, .26 } }) if (h * d[1] > 4) g.DrawLine(drip, new Point(x + d[0], top + 2), new Point(x + d[0], top + h * d[1]));
            g.DrawEllipse(Mat.S(C(255, 0xFFF3DC)), null, new Point(x, top), 21, 6); g.DrawEllipse(Mat.S(C(255, s > .3 ? 0xFFD48A : 0xEBD6B2)), null, new Point(x, top + .6), 14, 3.7); g.DrawLine(new Pen(Mat.S(C(255, 0x2B211B)), 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(x, top), new Point(x + c.lean * .05, top - 10));
            if (s > .02) { g.DrawEllipse(warm, null, new Point(x, top - 22), 34 * s, 40 * s); g.PushTransform(new TranslateTransform(x, top - 6)); g.DrawGeometry(new LinearGradientBrush(C(235, 0xFFE9A6), C(240, 0xFF8A2A), 90), null, Flame(46 * s, 11 * s, c.lean, 2)); g.DrawGeometry(new LinearGradientBrush(C(255, 0xFFFFFF), C(255, 0xFFE27A), 90), null, Flame(29 * s, 6.4 * s, c.lean * .5, 0)); g.DrawEllipse(Mat.S(C((int)(120 * s), 0x4A7BFF)), null, new Point(0, -1), 5 * s, 3.4 * s); g.Pop(); }
            else if (c.smoke.Count > 0) g.DrawEllipse(Mat.S(C(255, 0xFF6A2A)), null, new Point(x, top - 10), 1.7, 1.7);
            foreach (var q in c.smoke) if (q[2] > 0) { double u = q[2] / 2.6; g.DrawEllipse(Mat.S(C((int)(70 * (1 - u)), 0xE6E8EE)), null, new Point(q[0], q[1]), 2.5 + 8 * u, 2.5 + 8 * u); }
            if (c.name.Length > 0) { var f = new FormattedText("for " + c.name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Georgia"), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal), 15, Mat.S(C(235, 0xFFF1D6))) { MaxTextWidth = W - 10, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center }; g.PushTransform(new TranslateTransform(1, 1)); g.DrawText(new FormattedText("for " + c.name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Georgia"), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal), 15, Mat.S(C(170, 0))) { MaxTextWidth = W - 10, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center }, new Point(5, Foot + 17)); g.Pop(); g.DrawText(f, new Point(5, Foot + 17)); }
        }
    }
    internal bool Burns { get { return lit; } }
    internal static Candle Posed(string name, double minutes, double wind, bool blown) { var c = new Candle(name, minutes); for (int i = 0; i < 60; i++) c.Air(.033, 400, 400); c.lean += wind; if (blown) { c.Out(); for (int i = 0; i < 36; i++) c.Air(.033, 400, 400); } return c; }   // for a picture
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (here != null && Regex.IsMatch(q, "^(candle|(blow|put) out( the)? candle)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F56F, Text = "Put the candle away", Act = () => { Settings.Set("candle", ""); if (here != null) here.Close(); } };
        var m = Regex.Match(q, @"^(?:light (?:a |the )?)?candle(?: for (.{1,40}))?$", RegexOptions.IgnoreCase); if (m.Success) { string who = m.Groups[1].Value.Trim(); yield return new Orders.Order { Emoji = 0x1F56F, Text = who.Length > 0 ? "Light a candle for " + who : "Light a candle", Kind = "It burns for an hour", Act = () => Light(who) }; }
    }
}
