using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Frost all round the notch in the snow season: a crust along its whole edge, thick at the corners, with crystals that reach in over the glass.
// Drawn once for each size and kept as a picture; while the notch springs from size to size it steps aside, then it freezes over again.
class IceEdge : FrameworkElement
{
    const double M = 44; double w, h, seen; string look = ""; bool floats, on; ImageSource pic; readonly DispatcherTimer still = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(170) }; readonly SpringRun run;
    public IceEdge() { IsHitTestVisible = false; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Top; still.Tick += (s, e) => { still.Stop(); Freeze(); }; run = new SpringRun(dt => { seen = Math.Min(1, seen + dt / 1.1); InvalidateVisual(); return seen < 1; }); }
    public void Fit(double width, double height, bool floating, bool snow)
    {
        if (snow == on && Math.Abs(width - w) < .5 && Math.Abs(height - h) < .5 && floats == floating) return; w = width; h = height; floats = floating; on = snow; Width = w + 2 * M; Height = h + M; seen = 0; pic = null; mask = null; warm.Clear(); drops.Clear(); InvalidateVisual(); still.Stop(); if (on && w > 60 && h > 12) still.Start();
    }
    void Freeze() { try { pic = Draw(w, h, floats, Scr.K); } catch (Exception e) { App.Log("frost: " + e.Message); on = false; return; } if (Motions.Any) run.Go(); else { seen = 1; InvalidateVisual(); } }
    protected override void OnRender(DrawingContext g)
    {
        if (pic != null && seen > 0) { var all = new Rect(0, 0, w + 2 * M, h + M); g.PushOpacity(seen * seen * (3 - 2 * seen)); if (mask != null) g.PushOpacityMask(mask); g.DrawImage(pic, all); if (mask != null) g.Pop(); g.Pop(); }
        foreach (var d in drops) { double o = Math.Min(1, (M - (d.Y - h)) / 16), s = d.S, tall = s * (1.2 + Math.Min(1.2, d.V / 160)); if (o <= 0) continue; g.PushOpacity(o); g.DrawEllipse(UI.B(0x7FBFE4FF), null, new Point(d.X + M, d.Y), s, tall); g.DrawEllipse(UI.B(0xE6FFFFFF), null, new Point(d.X + M - s * .3, d.Y - tall * .3), s * .35, s * .45); g.Pop(); }
    }

    // ---- the warm hand: where the cursor rubs, the frost melts away and runs off in drops; after a while it freezes over again ----
    internal class Warm { public double X, Y, Age; } class Wet { public double X, Y, V, S, Hang; }
    readonly List<Warm> warm = new List<Warm>(); readonly List<Wet> drops = new List<Wet>(); Brush mask; WriteableBitmap thaw; SpringRun melt; double sinceMask; readonly Random dice = new Random(); const double Cell = 4, Reach = 20, Stays = 2.2, Back = 3.8;
    // how much frost is left at a place, 0 to 1
    internal static double Left(List<Warm> warm, double x, double y) { return warm.Aggregate(1.0, (left, q) => left * One(q, x, y)); }
    static double One(Warm q, double x, double y) { double dx = q.X - x, dy = q.Y - y, d = dx * dx + dy * dy; if (d > Reach * Reach) return 1; double near = 1 - Math.Sqrt(d) / Reach, held = Math.Min(1, q.Age / .12) * Math.Max(0, Math.Min(1, 1 - (q.Age - Stays) / Back)); return 1 - Math.Min(1, near * 1.7) * held; }
    public void Rub(Point p)
    {
        if (pic == null || seen < .6 || !Motions.Full || Math.Min(Math.Min(p.X, w - p.X), Math.Min(p.Y, h - p.Y)) > 18) return; if (warm.Count > 0) { var l = warm[warm.Count - 1]; if (Math.Abs(l.X - p.X) + Math.Abs(l.Y - p.Y) < 8) { if (l.Age > .2 && l.Age < Stays) l.Age = .2; return; } }
        if (warm.Count >= 40) warm.RemoveAt(0); warm.Add(new Warm { X = p.X, Y = p.Y }); if (drops.Count < 14 && dice.Next(3) != 0) drops.Add(new Wet { X = Math.Max(8, Math.Min(w - 8, p.X + (dice.NextDouble() - .5) * 14)), Y = p.Y > h - 20 ? h - 1 : p.Y, S = 1.3 + 1.2 * dice.NextDouble(), Hang = .15 + .5 * dice.NextDouble() }); if (melt == null) { melt = new SpringRun(Melt); Unloaded += (s, e) => melt.Stop(); } melt.Go();
    }
    bool Melt(double dt)
    {
        dt = Math.Min(.05, dt); foreach (var q in warm) q.Age += dt; warm.RemoveAll(q => q.Age > Stays + Back); for (int i = drops.Count - 1; i >= 0; i--) { var d = drops[i]; d.Hang -= dt; if (d.Hang > 0) continue; d.V += (d.Y < h ? 90 : 620) * dt; d.Y += d.V * dt; if (d.Y > h + M) drops.RemoveAt(i); }
        sinceMask += dt; if (sinceMask > .045) { sinceMask = 0; Thaw(); } InvalidateVisual(); if (warm.Count + drops.Count > 0) return true; mask = null; return false;
    }
    void Thaw()
    {
        if (warm.Count == 0 || w < 1) { mask = null; return; } int cw = (int)Math.Ceiling((w + 2 * M) / Cell), ch = (int)Math.Ceiling((h + M) / Cell); if (thaw == null || thaw.PixelWidth != cw || thaw.PixelHeight != ch) thaw = new WriteableBitmap(cw, ch, 96, 96, PixelFormats.Pbgra32, null); var left = new double[cw * ch]; for (int i = 0; i < left.Length; i++) left[i] = 1; foreach (var q in warm) { int x0 = (int)((q.X + M - Reach) / Cell), x1 = (int)((q.X + M + Reach) / Cell), y0 = (int)((q.Y - Reach) / Cell), y1 = (int)((q.Y + Reach) / Cell); for (int y = Math.Max(0, y0); y <= y1 && y < ch; y++) for (int x = Math.Max(0, x0); x <= x1 && x < cw; x++) left[y * cw + x] *= One(q, (x + .5) * Cell - M, (y + .5) * Cell); } var px = left.Select(q => (int)(255 * q) * 0x01010101).ToArray();
        thaw.WritePixels(new Int32Rect(0, 0, cw, ch), px, cw * 4, 0); if (mask == null) mask = new ImageBrush(thaw) { Stretch = Stretch.Fill };
    }

    // how near a place on the outline is to a corner: 1 in the bend, 0 a little way off
    internal static double Corner(double x, double y, double w, double h, double r) { double dx = Math.Min(x, w - x), dy = h - y, reach = r * 1.7; return Math.Max(0, Math.Min(1, 1.25 - Math.Sqrt(dx * dx + dy * dy) / reach)); }
    static double Noise(double x) { double i = Math.Floor(x), f = x - i; f = f * f * (3 - 2 * f); Func<double, double> n = q => { double s = Math.Sin(q * 127.1 + 11.7) * 43758.5453; return s - Math.Floor(s); }; return n(i) + (n(i + 1) - n(i)) * f; }
    internal static BitmapSource Draw(double w, double h, bool floats, double k)
    {
        double small = h > 60 ? 1 : .5, r = Math.Min(h / 2, h > 60 ? 26 : 24), top = floats ? 0 : -4; var rnd = new Random((int)(w * 7 + h)); var line = new List<Point>(); var outw = new List<Vector>(); Action<double, double, double, double> put = (x, y, nx, ny) => { line.Add(new Point(x, y)); outw.Add(new Vector(nx, ny)); }; const double Step = 2.4;
        Action<double, double, double, double> bend = (cx, cy, a0, a1) => { int n = Math.Max(4, (int)(r * Math.Abs(a1 - a0) / Step)); for (int i = 0; i <= n; i++) { double a = a0 + (a1 - a0) * i / n; put(cx + r * Math.Cos(a), cy + r * Math.Sin(a), Math.Cos(a), Math.Sin(a)); } };
        if (floats) { bend(r, r, -Math.PI / 2, -Math.PI); } for (double y = floats ? r : top; y < h - r; y += Step) put(0, y, -1, 0); bend(r, h - r, Math.PI, Math.PI / 2); for (double x = r; x < w - r; x += Step) put(x, h, 0, 1); bend(w - r, h - r, Math.PI / 2, 0); for (double y = h - r; y > (floats ? r : top); y -= Step) put(w, y, 1, 0); if (floats) { bend(w - r, r, 0, -Math.PI / 2); for (double x = w - r; x > r; x -= Step) put(x, 0, 0, -1); }
        int N = line.Count; var outer = new Point[N]; var inner = new Point[N]; var near = new double[N]; for (int i = 0; i < N; i++)
        {
            var p = line[i]; double c = Math.Max(Corner(p.X, p.Y, w, h, r), floats ? .75 * Corner(p.X, h - p.Y, w, h, r) : 0), ends = floats ? 1 : Math.Min(1, (p.Y - top) / 10 + .2), n1 = Noise(i * .11), n2 = Noise(i * .15 + 50); near[i] = c; outer[i] = p + outw[i] * ends * (1.2 + 2.2 * n1 + 2.8 * c * (.4 + .6 * n2)); inner[i] = p - outw[i] * ends * small * (2.4 + 5 * n2 + 13 * c * (.4 + .6 * n1));
        }
        Func<uint, Brush> S = a => UI.B(a); var v = new DrawingVisual(); using (var g = v.RenderOpen())
        {
            g.PushTransform(new ScaleTransform(k, k)); g.PushTransform(new TranslateTransform(M, 0)); int last = floats ? N : N - 1;
            // the crust: soft layers, thin where it reaches in and thick at the rim
            Func<double, Geometry> ring = q => { var s = new StreamGeometry { FillRule = FillRule.EvenOdd }; using (var o = s.Open()) { if (floats) { o.BeginFigure(outer[0], true, true); o.PolyLineTo(outer.Skip(1).ToArray(), true, true); var ins = Enumerable.Range(0, N).Select(n => outer[n] + (inner[n] - outer[n]) * q).ToArray(); o.BeginFigure(ins[0], true, true); o.PolyLineTo(ins.Skip(1).ToArray(), true, true); } else { o.BeginFigure(outer[0], true, true); o.PolyLineTo(outer.Skip(1).Concat(Enumerable.Range(0, N).Reverse().Select(n => outer[n] + (inner[n] - outer[n]) * q)).ToArray(), true, true); } } s.Freeze(); return s; };
            var cold = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xF4, 0xFB, 0xFF), 0), new GradientStop(Color.FromRgb(0xA9, 0xD6, 0xF5), .5), new GradientStop(Color.FromRgb(0xE2, 0xF4, 0xFF), 1) }, 55); for (int n = 1; n <= 9; n++) { g.PushOpacity(.085 + .016 * (9 - n)); g.DrawGeometry(cold, null, ring(n / 9.0)); g.Pop(); }
            // broken planes in the ice, large and faint, each catching the light its own way
            for (int i = 0; i < last - 9; i += 3 + rnd.Next(4)) { int a = i, c1 = i + 3 + rnd.Next(6), mid = (a + c1) / 2; if (c1 >= N) break; double d1 = .25 + .6 * rnd.NextDouble(), d2 = .5 + .5 * rnd.NextDouble(); var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(outer[a] + (inner[a] - outer[a]) * (d1 * .3), true, true); o.PolyLineTo(new[] { outer[c1] + (inner[c1] - outer[c1]) * (d1 * .2), inner[mid] + (outer[mid] - inner[mid]) * (1 - d2) }, true, true); } s.Freeze(); bool lit = rnd.NextDouble() < .55; g.DrawGeometry(Mat.S(lit ? Color.FromArgb((byte)(30 + rnd.Next(58)), 255, 255, 255) : Color.FromArgb((byte)(18 + rnd.Next(40)), 0x4C, 0x8F, 0xC8)), null, s); if (rnd.NextDouble() < .4) g.DrawLine(new Pen(S(0x58FFFFFF), .6), outer[a], inner[mid] + (outer[mid] - inner[mid]) * (1 - d2)); }
            // crystals growing in from the crust, longest at the corners
            for (int i = 0; i < last; i += 2) { double c = near[i]; if (rnd.NextDouble() > .26 + .5 * c) continue; double len = small * (3 + 6 * rnd.NextDouble() + 7 * c * rnd.NextDouble()); var way = -outw[i]; double lean = (rnd.NextDouble() - .5) * 1.1; way = new Vector(way.X * Math.Cos(lean) - way.Y * Math.Sin(lean), way.X * Math.Sin(lean) + way.Y * Math.Cos(lean)); var a = inner[i]; var b = a + way * len; var pen = new Pen(S(c > .3 ? 0x88EAF7FFu : 0x60DDF0FFu), .7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; g.DrawLine(pen, a, b);
                for (int s = 1; s <= 3; s++) { var at = a + way * len * (.22 * s + .1); double t = len * (.34 - .08 * s); foreach (int side in new[] { -1, 1 }) { double t0 = side * .95; var u = new Vector(way.X * Math.Cos(t0) - way.Y * Math.Sin(t0), way.X * Math.Sin(t0) + way.Y * Math.Cos(t0)); g.DrawLine(new Pen(S(0x50E8F6FF), .5), at, at + u * t); } } }
            // light on the outer rim, and small glints
            for (int i = 0; i < last; i++) { int j = (i + 1) % N; double lit = .35 + .6 * Noise(i * .09 + 9); g.DrawLine(new Pen(Mat.S(Color.FromArgb((byte)(255 * lit), 255, 255, 255)), 1.1), outer[i], outer[j]); }
            for (int i = 3; i < last; i += 9 + rnd.Next(14)) { var p = outer[i] + (inner[i] - outer[i]) * rnd.NextDouble(); double z = .5 + .9 * rnd.NextDouble(); g.DrawEllipse(Brushes.White, null, p, z, z); if (z > 1.2 && small == 1) { var pen = new Pen(S(0xC0FFFFFF), .6); g.DrawLine(pen, new Point(p.X - 4, p.Y), new Point(p.X + 4, p.Y)); g.DrawLine(pen, new Point(p.X, p.Y - 4), new Point(p.X, p.Y + 4)); } }
            g.Pop(); g.Pop();
        }
        var bmp = new RenderTargetBitmap((int)Math.Ceiling((w + 2 * M) * k), (int)Math.Ceiling((h + M) * k), 96, 96, PixelFormats.Pbgra32); bmp.Render(v); bmp.Freeze(); return bmp;
    }
}
