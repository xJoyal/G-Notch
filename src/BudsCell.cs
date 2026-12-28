using System;
using System.Windows;
using System.Windows.Media;

// Headphones have connected: they drop in and bounce, sound runs out of both cups, and the ring round them fills to their battery.
class BudsCell : FrameworkElement
{
    const double D = 42, Long = 2.6; readonly double left; readonly Color c; double t = 9, y, v; readonly SpringRun run; bool played;
    public BudsCell(int percent)   // under 0: they don't tell
    {
        left = percent < 0 ? 1 : Math.Max(.03, Math.Min(1, percent / 100.0)); c = percent >= 0 && percent <= 20 ? Color.FromRgb(0xFF, 0xA2, 0x2E) : Color.FromRgb(0x3D, 0xE0, 0x80); Width = Height = D; IsHitTestVisible = false; run = new SpringRun(Step); Loaded += (s, e) => { if (!played && Motions.Full) { played = true; Begin(); run.Go(); } }; Unloaded += (s, e) => run.Stop();
    }
    internal void Begin() { t = 0; y = -26; v = 0; } internal bool Step(double dt) { t += dt; Notch.Step(ref y, ref v, 0, dt, 210, 10); if (t >= Long) { t = 9; y = 0; } InvalidateVisual(); return t < Long; }
    // how much of the ring is drawn at t: a little too far, then back
    internal static double Ring(double t, double left) { double u = Math.Max(0, Math.Min(1, (t - .35) / 1.1)), e = 1 - Math.Pow(1 - u, 3); return left * (e + .10 * Math.Sin(u * Math.PI) * u); }
    protected override void OnRender(DrawingContext g)
    {
        var m = new Point(D / 2, D / 2); double r = D / 2 - 3, part = Math.Min(.9999, Ring(t, left)); Func<Color, double, double, Pen> pen = (q, a, w) => new Pen(Mat.S(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), q.R, q.G, q.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        bool ink = LoopMark.Ink != Brushes.White; g.DrawEllipse(null, pen(ink ? Colors.Black : Colors.White, .14, 3), m, r, r); if (part > .005) { double a = part * 2 * Math.PI; var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(m.X, m.Y - r), false, false); o.ArcTo(new Point(m.X + r * Math.Sin(a), m.Y - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, true); } s.Freeze(); g.DrawGeometry(null, pen(c, .28, 6), s); g.DrawGeometry(null, pen(c, 1, 3), s); }
        g.PushClip(new EllipseGeometry(m, r - 2.5, r - 2.5)); g.PushTransform(new TranslateTransform(0, y)); var lit = ink ? new LinearGradientBrush(Color.FromRgb(0x4A, 0x46, 0x52), Color.FromRgb(0x1E, 0x1A, 0x22), 90) : new LinearGradientBrush(Colors.White, Color.FromRgb(0xB9, 0xC0, 0xCE), 90); var band = new StreamGeometry(); using (var o = band.Open()) { o.BeginFigure(new Point(m.X - 8.500, m.Y + 2), false, false); o.ArcTo(new Point(m.X + 8.500, m.Y + 2), new Size(8.500, 9.500), 0, false, SweepDirection.Clockwise, true, true); } band.Freeze(); g.DrawGeometry(null, new Pen(lit, 2.200) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, band);
        double beat = t > 4 ? 0 : Math.Max(0, Math.Sin((t - .5) * 9)) * Math.Exp(-1.1 * Math.Max(0, t - .5)) * (t > .5 ? 1 : 0); foreach (int side in new[] { -1, 1 }) { double x = m.X + side * 8.200; g.DrawRoundedRectangle(lit, null, new Rect(x - 2.700 - beat * .5, m.Y + 1, 5.400 + beat, 8.500), 2.500, 2.500); }
        g.Pop(); g.Pop(); if (t > 4) return; for (int i = 0; i < 3; i++) { double u = (t - .45 - i * .32) / .8; if (u <= 0 || u >= 1) continue; g.DrawEllipse(null, pen(c, .5 * (1 - u), 1.600), m, r + 1 + 9 * u, r + 1 + 9 * u); }
    }
}
