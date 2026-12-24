using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

// Light and dark, as day and night: a drop of glass slides over, the sun in it goes behind the moon until only a gold ring is left, and comes out as a crescent, while the light on the cloth behind goes with it.
class DayNight : FrameworkElement
{
    const double H = 176, PW = 236, PH = 92, KW = 100, Z = .4;   // Z: drawn large and shown this small, as the other switches
     double p, from, t; int to; bool down, moved; double grab; readonly SpringRun run; Action<bool> pick;
    public DayNight(bool night, Action<bool> pick)
    {
        this.pick = pick; to = night ? 1 : 0; p = to; Width = (PW + 8) * Z; Height = (PH + 6) * Z; Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null; Say(); ToolTip = "Day and night"; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); GotKeyboardFocus += (s, e) => InvalidateVisual(); LostKeyboardFocus += (s, e) => InvalidateVisual();
        MouseLeftButtonDown += (s, e) => { double x = e.GetPosition(this).X / Z; if (Math.Abs(x - ActualWidth / Z / 2) > PW / 2 + 10) return; run.Stop(); down = true; moved = false; grab = x - Knob; CaptureMouse(); e.Handled = true; };
        MouseMove += (s, e) => { if (!down) return; double q = (e.GetPosition(this).X / Z - grab - Left_) / Way; if (Math.Abs(q - p) * Way > 3) moved = true; if (!moved) return; p = Math.Max(0, Math.Min(1, q)); InvalidateVisual(); };
        MouseLeftButtonUp += (s, e) => { if (!down) return; down = false; ReleaseMouseCapture(); Go(moved ? (p > .5 ? 1 : 0) : 1 - to); }; LostMouseCapture += (s, e) => { if (down) { down = false; Go(p > .5 ? 1 : 0); } }; KeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Enter) { Go(1 - to); e.Handled = true; } };
    }
    internal double At { set { p = value; InvalidateVisual(); } }   // for pictures
    void Say() { System.Windows.Automation.AutomationProperties.SetName(this, to == 1 ? "Night, dark mode is on" : "Day, light mode is on"); }
    double Left_ { get { return ActualWidth / Z / 2 - PW / 2 + 4 + KW / 2; } } double Way { get { return PW - 8 - KW; } } double Knob { get { return Left_ + Way * p; } }
    void Go(int side) { to = side; from = p; t = 0; Say(); if (!Motions.Full) { p = to; InvalidateVisual(); Done(); return; } run.Go(); }
    bool Step(double dt) { t += dt; p = Path(from, to, t); InvalidateVisual(); if (t < 1.5) return true; p = to; Done(); return false; }
    void Done() { bool night = to == 1; Task.Run(() => pick(night)); }   // Windows and every open app repaint now, which takes a moment: not on this thread, and not before the end
    static double S(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
    // to the middle, a breath as an eclipse, then on, a little too far and back
    internal static double Path(double from, double to, double t)
    {
        double mid = to > from ? .47 : .53; bool past = to > from ? from >= mid : from <= mid; if (past) return to + (from - to) * Math.Exp(-9 * t) * Math.Cos(9 * t); if (t < .46) return from + (mid - from) * S(0, .46, t); double hold = mid + Math.Sign(to - from) * .03 * S(.46, .72, t); if (t < .72) return hold; double u = t - .72; return to + (hold - to) * Math.Exp(-7.5 * u) * (Math.Cos(8 * u) + .9 * Math.Sin(8 * u));
    }
    static Color Mix(Color a, Color b, double k) { return Color.FromArgb((byte)(a.A + (b.A - a.A) * k), (byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    static Color C(uint c) { return Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth / Z; if (w < PW) return; double night = S(.14, .44, p), day = 1 - night; Func<uint, uint, Color> mix = (a, b) => Mix(C(a), C(b), night); double cx = w / 2, cy = H / 2, kx = Knob; g.PushTransform(new ScaleTransform(Z, Z)); g.PushTransform(new TranslateTransform(0, (PH + 6 - H) / 2)); g.PushClip(new RectangleGeometry(new Rect(cx - PW / 2 - 2, cy - PH / 2 - 2, PW + 4, PH + 4), PH / 2 + 2, PH / 2 + 2));
        // cloth: folds of light, one from the upper left, one to the upper right, one from below
        g.DrawRectangle(new LinearGradientBrush(mix(0xFFFBF6F2, 0xFF08080B), mix(0xFFCFC5BC, 0xFF16120F), 68), null, new Rect(0, 0, w, H)); var lamp = new RadialGradientBrush(mix(0x90FFFFFF, 0x2E8A6A50), mix(0x00FFFFFF, 0x008A6A50)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(kx, cy), GradientOrigin = new Point(kx, cy), RadiusX = 250, RadiusY = 170 }; g.DrawRectangle(lamp, null, new Rect(0, 0, w, H));
        Func<double, double> X = v => cx + v; Action<Point, Point, Point, Point, Point> fold = (a, b, c, d, shade) =>
        {
            var line = new StreamGeometry(); using (var q = line.Open()) { q.BeginFigure(a, false, false); q.BezierTo(b, c, d, true, true); } var body = new StreamGeometry(); using (var q = body.Open()) { q.BeginFigure(a, true, true); q.BezierTo(b, c, d, true, true); q.LineTo(shade, true, true); }
            g.DrawGeometry(new LinearGradientBrush(mix(0x40A8968A, 0x50604838), mix(0x00A8968A, 0x00604838), new Point(.2, 0), new Point(.8, 1)), null, body); for (int i = 0; i < 11; i++) { double u = i / 10.0, z = 2 + 74 * Math.Pow(1 - u, 1.7); g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb((byte)(i == 10 ? 215 : 12 + 20 * u * u * u), 255, (byte)(236 - 34 * night), (byte)(214 - 52 * night))), z) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line); }
        };
        fold(new Point(X(-300), -20), new Point(X(-190), 70), new Point(X(-150), 62), new Point(X(-60), 118), new Point(X(-340), 200)); fold(new Point(X(-20), 96), new Point(X(120), 84), new Point(X(150), 40), new Point(X(330), -14), new Point(X(330), 120)); fold(new Point(X(-210), H + 24), new Point(X(-120), 130), new Point(X(-90), 124), new Point(X(30), 84), new Point(X(80), H + 40));
        // the pill
        var pill = new Rect(cx - PW / 2, cy - PH / 2, PW, PH); g.DrawRoundedRectangle(new LinearGradientBrush(mix(0x66FFFFFF, 0xA8060608), mix(0x30FFFFFF, 0x70141210), 90), new Pen(new LinearGradientBrush(mix(0xD0FFFFFF, 0x80C8A890), mix(0x70907C70, 0xC0D8BCA0), 70), 1.3), pill, PH / 2, PH / 2); if (IsKeyboardFocused) g.DrawRoundedRectangle(null, new Pen(Mat.S(Theme.Accent), 2), new Rect(pill.X - 5, pill.Y - 5, PW + 10, PH + 10), PH / 2 + 5, PH / 2 + 5);
        double sunX = Left_, moonX = Left_ + Way; g.PushOpacity(.8 * S(.62, .9, p)); Sun(g, sunX, cy, 6.4, null, C(0xFFE8DCD0), 1); g.Pop(); g.PushOpacity(.75 * (1 - S(.08, .3, p))); g.DrawGeometry(null, new Pen(Mat.S(C(0xFF4A423C)), 1.7), Moon(moonX, cy, 10.5, 1)); g.Pop();
        // the drop of glass: a square with very round corners, stretched a little while it moves
        double kh = PH - 8, pull = down || p == to ? 0 : 5 * Math.Sin(Math.Min(1, Math.Abs(p - from) * 1.1) * Math.PI); var knob = new Rect(kx - KW / 2 - pull / 2, cy - kh / 2 + pull * .2, KW + pull, kh - pull * .4); double r = 38; for (int i = 3; i > 0; i--) g.DrawRoundedRectangle(Mat.S(Color.FromArgb((byte)(10 + 12 * night), 0, 0, 0)), null, new Rect(knob.X - i, knob.Y - i + 3, knob.Width + 2 * i, knob.Height + 2 * i), r + i, r + i);
        g.DrawRoundedRectangle(new LinearGradientBrush(mix(0xF0E9E3DE, 0xF0201E20), mix(0xF0BDB5AE, 0xF0060607), 62), null, knob, r, r); g.DrawRoundedRectangle(new RadialGradientBrush(mix(0x70FFFFFF, 0x38FFFFFF), mix(0x00FFFFFF, 0x00FFFFFF)) { Center = new Point(.3, .12), GradientOrigin = new Point(.3, .12), RadiusX = .6, RadiusY = .4 }, null, knob, r, r); g.DrawRoundedRectangle(new RadialGradientBrush(mix(0x80FFFFFF, 0x60E8C8A8), mix(0x00FFFFFF, 0x00E8C8A8)) { Center = new Point(.72, .95), GradientOrigin = new Point(.72, .95), RadiusX = .42, RadiusY = .2 }, null, knob, r, r);
        g.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(mix(0xFFFFFFFF, 0xB0FFFFFF), mix(0xA0786C64, 0x90C8A080), 75), 1.6), knob, r, r); knob.Inflate(-3.4, -3.4); g.DrawRoundedRectangle(null, new Pen(Mat.S(mix(0x50FFFFFF, 0x24FFFFFF)), 1), knob, r - 3, r - 3);
        // sun, ring, moon: one disc with another before it that moves aside
        double x = kx, open = S(.56, .97, p), ring = S(.26, .42, p), R = 11.5 + 3 * open; var gold = Mix(C(0xFFF0B45A), Colors.White, open); if (ring > 0 && open < 1) g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(120 * ring * (1 - open)), 0xFF, 0xB0, 0x50), Color.FromArgb(0, 0xFF, 0xB0, 0x50)), null, new Point(x, cy), 30, 30);
        if (open < .98) Sun(g, x, cy, R * .96, Mat.S(Mix(C(0xFF1E1A18), C(0xFF050505), night)), Mix(C(0xFF1E1A18), gold, ring), 1 - S(.24, .46, p)); if (ring > 0) { g.PushOpacity(ring); if (open < .02) g.DrawEllipse(null, new Pen(Mat.S(gold), 1.9), new Point(x, cy), R, R); else g.DrawGeometry(Mat.S(gold), null, Moon(x, cy, R, open)); g.Pop(); } g.Pop();
    }
    static Geometry Moon(double x, double y, double r, double open) { return Geometry.Combine(new EllipseGeometry(new Point(x, y), r, r), new EllipseGeometry(new Point(x + r * .52 * open, y - r * .42 * open), r * (.9 - .02 * open), r * (.9 - .02 * open)), GeometryCombineMode.Exclude, null); }
    // rays: 1 long, 0 gone into the disc
    static void Sun(DrawingContext g, double x, double y, double r, Brush core, Color line, double rays) { if (rays > .02) for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4, c = Math.Cos(a), s = Math.Sin(a), r0 = r + 1 + 4 * rays, r1 = r0 + .4 + 5.4 * rays * r / 11; g.DrawLine(new Pen(Mat.S(line), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(x + c * r0, y + s * r0), new Point(x + c * r1, y + s * r1)); } g.DrawEllipse(core, core == null ? new Pen(Mat.S(line), 1.7) : null, new Point(x, y), r, r); }
}
