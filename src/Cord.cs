using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

// A timer by hand: press on the notch and pull. A cord comes out with a lamp on its end; the further down, the longer. Let go and the lamp
// flies back up and the time runs. Push it back up to the notch to call it off.
class Cord : Window
{
    const double W = 300, First = 44, Per = 21; readonly Face face; Cord() { UI.Overlay(this, true); IsHitTestVisible = false; Width = W; Content = face = new Face(this); SourceInitialized += (s, e) => Native.MakeClickThrough(new System.Windows.Interop.WindowInteropHelper(this).Handle); }
    // one by one to 10 minutes, by fives to an hour, then by quarters to three hours
    internal static int Minutes(double down) { int n = down < First ? 0 : (int)((down - First) / Per) + 1; return n <= 10 ? n : n <= 20 ? 10 + 5 * (n - 10) : Math.Min(180, 60 + 15 * (n - 20)); }
    public static Cord Begin(double x, double y) { var c = new Cord { Left = x - W / 2, Top = y - 4, Height = Math.Max(120, Scr.T + Scr.H - y + 4) }; c.Show(); c.face.Go(); return c; }
    public void To(double dx, double down) { face.Tx = Math.Max(-W / 2 + 30, Math.Min(W / 2 - 30, dx)); face.Ty = Math.Max(8, Math.Min(Height - 60, down)); face.Go(); }
    public int Now { get { return Minutes(face.Ty); } }
    public void LetGo(Action done) { face.Home(() => { Close(); if (done != null) done(); }); }

    class Face : FrameworkElement
    {
        public double Tx, Ty = 8; double x, y = 4, vx, vy, mx, mv, glow, bump; int said = -1; bool home; Action after; readonly SpringRun run; readonly Cord w;
        public Face(Cord w) { this.w = w; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); }
        public void Go() { run.Go(); } public void Home(Action then) { home = true; after = then; said = Minutes(Ty); if (!Motions.Full) { after = null; then(); return; } vy = Math.Max(vy, 260); run.Go(); }
        bool Step(double dt)
        {
            dt = Math.Min(.04, dt); InvalidateVisual(); double gx = home ? 0 : Tx, gy = home ? -14 : Ty; Notch.Step(ref x, ref vx, gx, dt, home ? 120 : 420, home ? 12 : 26); Notch.Step(ref y, ref vy, gy, dt, home ? 150 : 520, home ? 14 : 34); Notch.Step(ref mx, ref mv, x * .5, dt, 90, 5);
            int n = Minutes(Ty); if (!home && n != said) { said = n; bump = 1; } bump *= Math.Exp(-dt * 9); glow += ((home || n > 0 ? 1 : .15) - glow) * Math.Min(1, dt * 9);
            if (home && y < 0) { var a = after; after = null; if (a != null) Dispatcher.BeginInvoke(a); return false; } return home || Math.Abs(x - gx) + Math.Abs(y - gy) > .3 || Math.Abs(mv) + Math.Abs(vx) + Math.Abs(vy) > 2 || bump > .02 || Math.Abs(mx - x * .5) > .4;
        }
        static FormattedText T(string s, double size, Brush b, FontWeight weight) { return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, weight, FontStretches.Normal), size, b, 1.25); }
        protected override void OnRender(DrawingContext g)
        {
            var acc = Theme.Accent; var top = new Point(W / 2, 0); var end = new Point(W / 2 + x, Math.Max(2, y)); var mid = new Point(W / 2 + mx + (mx - x * .5) * 1.6, end.Y * .55); var warm = Mat.Mix(Color.FromRgb(0xFF, 0xD2, 0x7A), acc, .25);
            var rope = new StreamGeometry(); using (var o = rope.Open()) { o.BeginFigure(top, false, false); o.QuadraticBezierTo(mid, end, true, true); } rope.Freeze(); g.DrawGeometry(null, new Pen(UI.B(0x70000000), 4.4), rope); g.DrawGeometry(null, new Pen(Mat.S(Color.FromRgb(0x8C, 0x93, 0xA3)), 2.6), rope); g.DrawGeometry(null, new Pen(Mat.S(Color.FromRgb(0xE6, 0xEA, 0xF2)), 1.7) { DashStyle = new DashStyle(new[] { 1.6, 1.9 }, y * -.12) }, rope);
            // knots where the minutes change
            for (int n = 0; First + n * Per < end.Y - 14; n++) { double u = (First + n * Per) / Math.Max(1, end.Y), q = 1 - u, px = q * q * top.X + 2 * q * u * mid.X + u * u * end.X, py = 2 * q * u * mid.Y + u * u * end.Y; bool big = n == 9 || n == 19 || n == 4; g.DrawEllipse(Mat.S(big ? warm : Color.FromRgb(0xC8, 0xCE, 0xDA)), null, new Point(px, py), big ? 3.2 : 1.9, big ? 3.2 : 1.9); }
            double tilt = Math.Max(-35, Math.Min(35, Math.Atan2(end.X - mid.X, Math.Max(20, end.Y - mid.Y)) * -57.3)), z = 1 + .14 * bump; g.PushTransform(new TranslateTransform(end.X, end.Y)); g.PushTransform(new RotateTransform(tilt)); g.PushTransform(new ScaleTransform(z, z));
            var hb = new RadialGradientBrush(Color.FromArgb((byte)(150 * glow), warm.R, warm.G, warm.B), Color.FromArgb(0, warm.R, warm.G, warm.B)); g.DrawEllipse(hb, null, new Point(0, 18), 46, 46); g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x5A, 0x61, 0x70), Color.FromRgb(0x23, 0x27, 0x30), 0), null, new Rect(-6, -2, 12, 9), 2.5, 2.5);
            var bulb = new StreamGeometry(); using (var o = bulb.Open()) { o.BeginFigure(new Point(-5, 7), true, true); o.BezierTo(new Point(-16, 15), new Point(-13, 33), new Point(0, 34), true, true); o.BezierTo(new Point(13, 33), new Point(16, 15), new Point(5, 7), true, true); } bulb.Freeze();
            g.DrawGeometry(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Mat.Mix(Color.FromRgb(0x4A, 0x46, 0x44), Colors.White, glow), 0), new GradientStop(Mat.Mix(Color.FromRgb(0x3A, 0x38, 0x3C), warm, glow), .6), new GradientStop(Mat.Mix(Color.FromRgb(0x26, 0x26, 0x2C), Mat.Mix(warm, Colors.OrangeRed, .35), glow), 1) }) { GradientOrigin = new Point(.42, .5), Center = new Point(.5, .55), RadiusX = .62, RadiusY = .62 }, new Pen(UI.B(0x66FFFFFF), .8), bulb); g.DrawEllipse(UI.B(0xAAFFFFFF), null, new Point(-5, 16), 2, 4); g.Pop(); g.Pop(); g.Pop();
            if (home) return; int m = said; string more = m == 0 ? "Pull down" : m == 1 ? "minute" : m < 60 ? "minutes" : ""; string big_ = m == 0 ? "" : m < 60 ? m.ToString() : m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 : ""); var a1 = T(big_, 30, UI.White, FontWeights.Bold); var a2 = T(more, 12, UI.White, FontWeights.SemiBold); var a3 = T(m == 0 ? "for a timer" : FocusTimer.Active ? "instead of " + FocusTimer.Label() : "until " + DateTime.Now.AddMinutes(m).ToString("t"), 11, UI.Grey, FontWeights.Normal);
            double wide = Math.Max(a1.Width + (m > 0 && more.Length > 0 ? 6 + a2.Width : 0), Math.Max(a3.Width, m == 0 ? a2.Width : 0)) + 26, tall = m == 0 ? 42 : 62; bool left = end.X + 26 + wide > W; double bx = left ? end.X - 26 - wide : end.X + 26, by = end.Y + 18 - tall / 2; if (bx < 0) bx = 0; var box = new Rect(bx, Math.Max(2, by), wide, tall);
            g.DrawRoundedRectangle(UI.B(0xEB15171D), new Pen(new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(24, 255, 255, 255), 90), 1), box, 15, 15); if (m == 0) { g.DrawText(a2, new Point(box.X + 13, box.Y + 6)); g.DrawText(a3, new Point(box.X + 13, box.Y + 22)); } else { g.DrawText(a1, new Point(box.X + 13, box.Y + 2)); g.DrawText(a2, new Point(box.X + 19 + a1.Width, box.Y + 20)); g.DrawText(a3, new Point(box.X + 13, box.Y + 41)); }
        }
    }
}

partial class Notch
{
    Cord cord; Point cordFrom = new Point(double.NaN, 0);
    // pulling, not flicking or clicking: well down, and more down than across
    internal static bool Pulls(double dx, double dy) { return dy > 12 && dy > 1.4 * Math.Abs(dx); }
    void BuildCord()
    {
        pill.PreviewMouseLeftButtonDown += (s, e) => { var p = e.GetPosition(pill); cordFrom = NoteShowing || Reading || Caring || expanded && p.Y > 30 || !Settings.Bool("notch.cord", true) ? new Point(double.NaN, 0) : e.GetPosition(this); };
        pill.PreviewMouseMove += (s, e) =>
        {
            if (double.IsNaN(cordFrom.X)) return; if (e.LeftButton != MouseButtonState.Pressed) { CordEnd(false); return; } var p = e.GetPosition(this); if (cord == null) { if (!Pulls(p.X - cordFrom.X, p.Y - cordFrom.Y)) return; openTimer.Stop(); if (expanded) Expand(false); pill.CaptureMouse(); var at = PointToScreen(new Point(cordFrom.X, 0)); cord = Cord.Begin(at.X / Scr.K, at.Y / Scr.K + 34); }
            e.Handled = true; cord.To(p.X - cordFrom.X, p.Y - 34);
        };
        pill.PreviewMouseLeftButtonUp += (s, e) => { if (cord == null) { cordFrom.X = double.NaN; return; } e.Handled = true; CordEnd(true); }; pill.LostMouseCapture += (s, e) => { if (cord != null) CordEnd(false); };
    }
    void CordEnd(bool start) { var c = cord; cord = null; cordFrom.X = double.NaN; if (c == null) return; if (pill.IsMouseCaptured) pill.ReleaseMouseCapture(); int m = start ? c.Now : 0; c.LetGo(() => { if (m > 0) FocusTimer.StartTimer(m); }); }
}
