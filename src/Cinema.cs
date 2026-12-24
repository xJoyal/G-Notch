using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The large pictures of Christmas: Santa's flight before the moon with a trail of gold, a tree painted needle by needle that sways in the wind, and real ice under the notch.
partial class Season
{
    internal partial class World
    {
        // ---- the flight: a curve from far away, close past you, and up again ----
        const double Flight = 10.5; readonly List<double[]> been = new List<double[]>(); double moon, gust, swirl = -9; static readonly double[][] Course = { new[] { -.16, .50, .36 }, new[] { -.04, .44, .40 }, new[] { .20, .17, .62 }, new[] { .43, .29, 1.02 }, new[] { .66, .15, 1.26 }, new[] { .92, .26, 1.08 }, new[] { 1.24, .02, .80 }, new[] { 1.4, -.1, .7 } };
        double[] Curve(double s) { double u = Math.Max(0, Math.Min(.9999, s)) * (Course.Length - 3); int i = (int)u; u -= i; var o = new double[3]; for (int n = 0; n < 3; n++) { double a = Course[i][n], b = Course[i + 1][n], c = Course[i + 2][n], d = Course[i + 3][n]; o[n] = .5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u * u * u); } return o; }
        Point At(double s) { var c = Curve(s); return new Point(c[0] * w, c[1] * h + 5 * Math.Sin(t * 2.1)); }
        // the point this far ahead on the curve, and how it slopes there
        Point Ahead(double s, double far, out double slope) { var a = At(s); double z = s, left = far; for (int i = 0; i < 260 && left > 0 && z < 1; i++) { z += .0022; var b = At(z); left -= (b - a).Length; a = b; } var c = At(z + .004); slope = Math.Atan2(c.Y - a.Y, c.X - a.X); return a; }
        void Moon_(Flurry f, double k)
        {
            double seen = S01(0, .14, sleigh) * (1 - S01(.86, 1, sleigh)); if (seen <= 0) return; f.Put(Of(-650000, 190, k, g =>
            {
                g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(120, 0xFF, 0xF2, 0xCC), .28), new GradientStop(Color.FromArgb(46, 0xC8, 0xDC, 0xFF), .5), new GradientStop(Color.FromArgb(0, 0xA0, 0xC0, 0xFF), 1) }), null, new Point(), 188, 188); g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xFF, 0xFD, 0xF2), 0), new GradientStop(Color.FromRgb(0xFF, 0xF1, 0xC8), .72), new GradientStop(Color.FromRgb(0xF2, 0xD6, 0x9C), 1) }) { GradientOrigin = new Point(.38, .34), Center = new Point(.45, .45) }, null, new Point(), 74, 74);
                foreach (var c in new[] { new[] { -22.0, -18, 15, 11 }, new[] { 18.0, 8, 19, 14 }, new[] { -8.0, 30, 12, 8 }, new[] { 30.0, -28, 9, 7 }, new[] { -40.0, 12, 8, 7 } }) g.DrawEllipse(Mat.S(Color.FromArgb(40, 0xB8, 0x94, 0x58)), null, new Point(c[0], c[1]), c[2], c[3]);
            }), .60 * w * k, .185 * h * k, seen * .94);
        }
        void Sleigh_(Flurry f, double k)
        {
            double size = Curve(sleigh)[2], tilt; var here = Ahead(sleigh, 0, out tilt); foreach (var q in been) { double z = q[2] / 1.9, a = (1 - z) * (1 - z), sway = (4 + 26 * z) * q[4]; for (int side = -1; side < 2; side += 2) { double y = q[1] + side * sway * Math.Sin(q[3] * 1.1 + z * 5) + 18 * z * z; f.Put(Glow_(side < 0 ? 0 : 1, 3 + 7 * (1 - z) * q[4]), q[0] * k, y * k, a * .8); } if (((int)(q[3] * 10) & 3) == 0) f.Put(Glow_(2, 2.4 + 2.6 * Math.Abs(Math.Sin(t * 9 + q[3]))), (q[0] + 9 * Math.Sin(q[3] * 7)) * k, (q[1] + 22 * z * Math.Cos(q[3] * 5)) * k, a); }
            var pts = new List<Point>(); for (int i = 3; i >= 0; i--) { double slope; var p = Ahead(sleigh, (92 + i * 56) * size, out slope); int run = (int)((t * 2.3 + i * .23) % 1 * 10); bool first = i == 3; pts.Add(p); f.Turn(Of(-630000 - run * 2 - (first ? 1 : 0), 40, k * 1.35, g => Deer(g, run / 10.0 * 6.2832, first)), p.X * k, (p.Y + 4 * size * Math.Sin(t * 13 + i * 1.4)) * k, slope, size / 1.35, size / 1.35, 1); if (first) f.Put(Glow_(3, 15 * size), (p.X + 28 * size) * k, (p.Y - 13 * size) * k, .5 + .3 * Math.Sin(t * 6)); }
            pts.Add(here); for (int i = 0; i + 1 < pts.Count; i++) f.Line(pts[i].X * k, (pts[i].Y + 2 * size) * k, (pts[i + 1].X + (i == pts.Count - 2 ? 30 * size : 0)) * k, (pts[i + 1].Y + 4 * size) * k, unchecked((int)0xB0E8C060)); int wave = (int)((.5 + .5 * Math.Sin(t * 7)) * 5.9); f.Turn(Of(-640000 - wave, 58, k * 1.35, g => Sleigh__(g, wave / 5.0)), here.X * k, here.Y * k, tilt, size / 1.35, size / 1.35, 1);
        }
        // small round lights: 0 gold, 1 rose gold, 2 white, 3 red, 4 to 8 the colours of the bulbs
        Flurry.Sprite Glow_(int c, double size) { int n = Math.Max(1, (int)(size * 1.5)); Color q = c == 0 ? Color.FromRgb(0xFF, 0xC8, 0x50) : c == 1 ? Color.FromRgb(0xFF, 0x9E, 0x6A) : c == 2 ? Color.FromRgb(0xFF, 0xF6, 0xE0) : c == 3 ? Color.FromRgb(0xFF, 0x46, 0x38) : tones[c - 4]; return Of(-660000 - n * 9 - c, n / 1.5 + 1, Scr.K, g => g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(240, (byte)((q.R + 510) / 3), (byte)((q.G + 510) / 3), (byte)((q.B + 510) / 3)), 0), new GradientStop(Color.FromArgb(170, q.R, q.G, q.B), .22), new GradientStop(Color.FromArgb(46, q.R, q.G, q.B), .55), new GradientStop(Color.FromArgb(0, q.R, q.G, q.B), 1) }), null, new Point(), n / 1.5, n / 1.5)); }
        static double S01(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }

        // a snowball that flies into Santa, the tree or the notch
        double soon; internal int Hits;
        bool Struck(Toy q)
        {
            if (q.Done || !q.Thrown || t < soon) return false; if (!double.IsNaN(sleigh)) { double size = Curve(sleigh)[2]; var p = At(sleigh); if (Math.Abs(q.X - p.X) < 46 * size && Math.Abs(q.Y - p.Y) < 34 * size) { soon = t + .5; Hits++; for (int i = 0; i < 3; i++) gifts.Add(new Gift { X = p.X + (i - 1) * 16, Y = p.Y + 24, U = (i - 1) * 90 + 60, V = -120 - 60 * r.NextDouble(), W = (r.NextDouble() - .5) * 400, C = r.Next(4) }); if (App.UI != null && !App.Shooting) Osd.Show("\uE76E", "Ho ho ho! Three more presents", -1); return true; } }
            if (TreeOn && !double.IsNaN(treeX) && Math.Abs(q.U) + Math.Abs(q.V) > 240 && OnTree(new Point(q.X, q.Y))) { soon = t + .4; Hits++; gust = 1; for (int i = 0; i < 40 && all.Count < 700; i++) { double up = 40 + 230 * r.NextDouble(), half = TreeHalf(up); all.Add(new Bit { X = treeX + (r.NextDouble() * 2 - 1) * half, Y = h - up, S = 1.4 + 2.4 * r.NextDouble(), V = 20 + 40 * r.NextDouble(), U = (r.NextDouble() - .5) * 60, Loose = true, Heavy = true }); } return true; }
            if (icicles.Count > 0 && q.Y < iceY + 26 && Math.Abs(q.X - iceX) < iceWide / iceK / 2 + 12) { soon = t + .4; Hits++; foreach (var i in icicles) if (i.State < 2 && i.G > .25) { i.State = 2; i.Wait = .05 + Math.Abs(i.X / iceK - (q.X - iceX)) / 420; } return true; } return false;
        }
        void Magic(double dt)
        {
            for (int i = been.Count - 1; i >= 0; i--) if ((been[i][2] += dt) > 1.9) been.RemoveAt(i); if (!double.IsNaN(sleigh)) { var p = At(sleigh); double z = Curve(sleigh)[2]; been.Add(new[] { p.X - 34 * z, p.Y + 14 * z, 0, t * 9, z }); }
            Frost(dt); gust = Math.Max(0, gust - dt * .55); swirl += dt; if (swirl > 15) swirl = 0; if (TreeOn && r.Next(60) == 0) { double up = 40 + 220 * r.NextDouble(), half = TreeHalf(up); all.Add(new Bit { X = treeX + (r.Next(2) * 2 - 1) * half * .9, Y = h - up, S = 1.4 + 1.6 * r.NextDouble(), V = 26, U = 8, Loose = true }); }
        }

        // ---- the tree ----
        const int Tiers = 9; static double TierUp(int i) { return 34 + i * 27; }
        // one ring of branches, painted stroke by stroke: the dark ones first, then the lit ones, then the snow on their tips
        static void Tier(DrawingContext g, int i)
        {
            var q = new Random(40 + i); if (i == Tiers - 1) for (int j = 0; j < 34; j++) { double u = j / 33.0, a = (q.NextDouble() - .5) * 2; g.DrawLine(new Pen(Mat.S(j > 26 ? Color.FromRgb(0xEE, 0xF6, 0xFF) : Mix(Color.FromRgb(0x10, 0x50, 0x40), Color.FromRgb(0x4E, 0xC4, 0x92), q.NextDouble() * .5 + u * .4)), 2.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(a * 13 * (1 - .3 * u), 4 - 6 * u), new Point(a * 2.4, -34 + 9 * q.NextDouble())); } double half = 116 * Math.Pow(1 - i / 9.6, .92) + 9, deep = 30 - i * 1.3; for (int layer = 0; layer < 4; layer++) { int n = (int)((layer == 3 ? 26 : 74) * (half / 116) + 12); for (int j = 0; j < n; j++) { double a = -1 + 2 * (j + q.NextDouble()) / n, reach = (.62 + .38 * q.NextDouble()) * (1 - layer * .05), x1 = a * half * reach, y1 = deep * (.42 + .58 * Math.Sqrt(Math.Max(0, 1 - a * a)) * (.7 + .5 * q.NextDouble())) + 6 * Math.Abs(a), x0 = x1 * (.30 + .30 * q.NextDouble()), y0 = y1 * .34 - 12 + 4 * layer * .4, lit = .5 - .42 * a + .3 * (q.NextDouble() - .5);
                    Color c = layer == 0 ? Color.FromRgb(0x08, 0x2C, 0x2C) : layer == 1 ? Mix(Color.FromRgb(0x0E, 0x4A, 0x3C), Color.FromRgb(0x16, 0x62, 0x4C), lit) : layer == 2 ? Mix(Color.FromRgb(0x1C, 0x74, 0x50), Color.FromRgb(0x4E, 0xC4, 0x92), lit) : Mix(Color.FromRgb(0xC2, 0xDC, 0xF4), Color.FromRgb(0xFF, 0xFF, 0xFF), lit); var pen = new Pen(Mat.S(Color.FromArgb((byte)(layer == 3 ? 235 : 255), c.R, c.G, c.B)), layer == 3 ? 2.6 + 2.4 * q.NextDouble() : 3.4 - layer * .7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; double bx = (x0 + x1) / 2, by = (y0 + y1) / 2 - 5; if (layer == 3) { double s = .62 + .3 * q.NextDouble(); x0 = x0 + (x1 - x0) * s; y0 = y0 + (y1 - y0) * s - 2; bx = (x0 + x1) / 2; by = (y0 + y1) / 2 - 1.5; } var path = new StreamGeometry(); using (var o = path.Open()) { o.BeginFigure(new Point(x0, y0), false, false); o.QuadraticBezierTo(new Point(bx, by), new Point(x1, y1 + (layer == 3 ? -1.6 : 0)), true, false); } g.DrawGeometry(null, pen, path);
                    if (layer == 2 && j % 2 == 0) for (int m = 0; m < 3; m++) { double z = .45 + m * .2, px = x0 + (x1 - x0) * z, py = y0 + (y1 - y0) * z; g.DrawLine(new Pen(Mat.S(Color.FromArgb(190, c.R, c.G, c.B)), 1.1), new Point(px, py), new Point(px + Math.Sign(a) * 5, py + 6)); } } }
        }
        static Color Mix(Color a, Color b, double k) { k = Math.Max(0, Math.Min(1, k)); return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
        // how far the wind bends the tree at this height
        double Bend(double up) { double a = up / 300; return a * a * (9 * Math.Sin(t * .75) + 4 * Math.Sin(t * 1.9 + 1) + 26 * gust * Math.Sin(t * 9)); }
        Flurry.Sprite Wide_(int key, double hw, double hh, double k, Action<DrawingContext> draw) { Flurry.Sprite s; if (!made.TryGetValue(key, out s)) made[key] = s = Flurry.Make(hw, hh, k, draw); return s; }
        Flurry.Sprite Tier_(int i, double k) { Flurry.Sprite s; int key = -670000 - i; if (!made.TryGetValue(key, out s)) made[key] = s = Flurry.Make(130, 36, k, g => Tier(g, i)); return s; }
        void Tree_(Flurry f, double k)
        {
            Balls(); double flash = gust, warm = .55 + .10 * Math.Sin(t * 1.7) + .3 * flash; f.Put(Wide_(-671000, 188, 32, k, g => { g.PushTransform(new ScaleTransform(1, .16)); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 0xFF, 0xC0, 0x60), Color.FromArgb(0, 0xFF, 0xA0, 0x40)), null, new Point(), 186, 186); g.Pop(); }), treeX * k, (h - 7) * k, warm); f.Put(Wide_(-671001, 138, 172, k, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 0xFF, 0xC8, 0x78), Color.FromArgb(0, 0xFF, 0xA8, 0x58)), null, new Point(), 136, 170)), treeX * k, (h - 150) * k, warm);
            Swirl_(f, k, false); f.Put(Of(-671002, 34, k, g => g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x7A, 0x50, 0x34), Color.FromRgb(0x3A, 0x22, 0x18), 0), null, new Rect(-9, -26, 18, 60), 3, 3)), treeX * k, (h - 26) * k, 1);
            for (int i = 0; i < Tiers; i++)
            {
                double up = TierUp(i), x = treeX + Bend(up), lean = .05 * Math.Sin(t * 1.1 + i * .7) + .16 * gust * Math.Sin(t * 10 + i * .5), puff = 1 + .012 * Math.Sin(t * 1.6 + i); if (gust > .02) f.Turn(Tier_(i, k), x * k, (h - up - 8) * k, lean, puff, 1, 1, 0, -12 * k); else f.Lean(Tier_(i, k), x * k, (h - up + 4) * k, lean);
                for (int j = 0; j < 9; j++) { double a = (j + i * .37) * .698 + i * 2.1, z = Math.Cos(a); if (z < -.05) continue; double half = TreeHalf(up + 4) * .90, bx = x + Math.Sin(a) * half, by = h - up + 10 + 5 * z - 8 * Math.Abs(Math.Sin(a)) * lean; int c = (i * 3 + j) % 5; double on = Math.Min(1, .30 + .70 * Math.Pow(.5 + .5 * Math.Sin(t * 1.5 + i * .8 + j * 2.3), 2) + flash); f.Put(Glow_(4 + c, 5 + 7 * on), bx * k, by * k, .35 + .65 * on); if ((i + j) % 5 == 0) f.Put(Glow_(4 + c, 22), bx * k, by * k, .22 * on); }
                foreach (var b in balls) if (-b[1] >= up - 14 && (-b[1] < up + 13 || i == Tiers - 1) || i == 0 && -b[1] < up - 14) { int c = (int)b[2]; double swing = .22 * Math.Sin(t * 1.9 + b[0]) + .7 * gust * Math.Sin(t * 9 + b[0]); f.Turn(Of(-613000 - c, 15, k, g => Ball(g, c)), (treeX + b[0] + Bend(-b[1])) * k, (h + b[1] - 9) * k, swing, 1, 1, 1, 0, -9 * k); f.Put(Glow_(2, 3 + 2 * Math.Sin(t * 3 + b[0])), (treeX + b[0] + Bend(-b[1]) - 2.6) * k, (h + b[1] - 2.8) * k, .6); }
            }
            double sx = treeX + Bend(300), sy = h - 296, beat = .8 + .2 * Math.Sin(t * 2.4) + .5 * flash + (swirl > 5.4 && swirl < 6.6 ? .8 * (1 - (swirl - 5.4) / 1.2) : 0); if (beat > .5) f.Turn(Of(-672000, 92, k, g => { for (int i = 0; i < 8; i++) { g.PushTransform(new RotateTransform(i * 45)); g.DrawGeometry(new LinearGradientBrush(Color.FromArgb((byte)(i % 2 == 0 ? 150 : 80), 0xFF, 0xF0, 0xB8), Color.FromArgb(0, 0xFF, 0xD0, 0x60), new Point(.5, 1), new Point(.5, 0)), null, G(i % 2 == 0 ? "M-2.6 0 L0 -90 L2.6 0 Z" : "M-2 0 L0 -56 L2 0 Z")); g.Pop(); } }), sx * k, sy * k, t * .12, .6 + .4 * beat, .6 + .4 * beat, Math.Min(1, beat * .8)); f.Put(Glow_(0, 40), sx * k, sy * k, Math.Min(1, beat * .75));
            f.Turn(Of(-673000, 24, k * 1.4, g => { var star = G("M0 -21 L5.4 -7.2 L20 -6.5 L8.6 2.7 L12.4 17 L0 8.8 L-12.4 17 L-8.6 2.7 L-20 -6.5 L-5.4 -7.2 Z"); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xF8, 0xD0), Color.FromRgb(0xFF, 0xB4, 0x1E), 80), P(0xFFFFFBE6, 1), star); foreach (string s in new[] { "M0 -21 L0 0 L5.4 -7.2 Z", "M20 -6.5 L0 0 L8.6 2.7 Z", "M12.4 17 L0 0 L0 8.8 Z", "M-12.4 17 L0 0 L-8.6 2.7 Z", "M-20 -6.5 L0 0 L-5.4 -7.2 Z" }) g.DrawGeometry(S(0x38B86A00), null, G(s)); }), sx * k, sy * k, .10 * Math.Sin(t * 1.3), (1 + .06 * beat) / 1.4 * (.72 + .28 * Math.Abs(Math.Cos(t * .55))), (1 + .06 * beat) / 1.4, 1); Swirl_(f, k, true);
        }
        static void Ball(DrawingContext g, int c) { g.DrawLine(P(0xC0E8D8A0, .9), new Point(0, -9), new Point(0, -4)); g.DrawRoundedRectangle(S(0xFFE8C86A), null, new Rect(-2, -5, 4, 3), .8, .8); g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Colors.White, 0), new GradientStop(tones[c], .34), new GradientStop(Color.FromRgb((byte)(tones[c].R * .42), (byte)(tones[c].G * .42), (byte)(tones[c].B * .46)), .92), new GradientStop(Color.FromRgb((byte)(tones[c].R * .75), (byte)(tones[c].G * .75), (byte)(tones[c].B * .8)), 1) }) { GradientOrigin = new Point(.30, .26) }, null, new Point(0, 5), 7.4, 7.4); g.DrawEllipse(S(0x70FFFFFF), null, new Point(2.6, 9), 2.2, 1); }
        // a ribbon of gold dust that climbs round the tree and bursts at the star
        void Swirl_(Flurry f, double k, bool front) { if (swirl < 0 || swirl > 7) return; for (int i = 0; i < 74; i++) { double u = swirl / 5.4 - i * .0056; if (u < 0 || u > 1) continue; double up = 6 + 292 * u, a = u * 23, z = Math.Cos(a); if (z > 0 != front) continue; double tail = 1 - i / 74.0, half = Math.Max(10, TreeHalf(Math.Max(21, Math.Min(291, up)))) * 1.13 + 15, x = treeX + Bend(up) + Math.Sin(a) * half, y = h - up + z * 11 + 5 * Math.Sin(i * 1.7 + t * 4); f.Put(Glow_(i % 5 == 0 ? 2 : i & 1, (i < 3 ? 13 : 3 + 6 * tail) * (.8 + .2 * z)), x * k, y * k, tail * tail * (front ? 1 : .5)); } }

        // ---- the ice: a picture of real icicles (light traced through them), as wide as the notch ----
        // Each icicle grows, hangs, trembles, breaks off and shatters on what is below; then it grows again
        internal class Icicle { public double X, Len, G, Wait, Y, V, A, W, FX, FY; public int State; public Flurry.Sprite Pic; } class Shard { public double X, Y, U, V, A, W, Age, S; public int K; }
        static BitmapSource ice; Flurry.Sprite rim; int iceWide; internal readonly List<Icicle> icicles = new List<Icicle>(); readonly List<Shard> shards = new List<Shard>(); internal Rect? iceAt; double iceK = 1, iceX, iceY; internal int Broken;
        bool IceBox(out Rect box, out double inset) { double c; bool floats; box = Rect.Empty; inset = 0; if (iceAt.HasValue) { box = iceAt.Value; inset = 14; return true; } if (App.UI == null || !Notch.Shape(out box, out c, out floats) || box.Width < 70) return false; box.Offset(-Scr.L, -Scr.T); inset = Math.Min(24, c * .75); return true; }
        // where one icicle ends and the next begins: the columns that hang down least, at least so far apart
        internal static List<int> Cuts(int[] low, int least) { var o = new List<int> { 0 }; for (int x = 1; x + 1 < low.Length; x++) if (low[x] <= low[x - 1] && low[x] < low[x + 1] && x - o[o.Count - 1] >= least && low.Length - x >= least) o.Add(x); o.Add(low.Length); return o; }
        void Freeze(int wide, double k)
        {
            iceWide = wide; icicles.Clear(); rim = null; if (ice == null) ice = BitmapDecoder.Create(new Uri(System.IO.Path.Combine(Wallpaper.Root, "effects", "season", "ice.png")), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0]; double z = .34 * k / 1.25, zy = z * .5, need = wide / z;   // zy: short icicles, the frost round the notch is what counts
             var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var g = v.RenderOpen()) { g.PushTransform(new ScaleTransform(z, zy)); g.DrawImage(ice, new Rect(0, 0, 1600, 214)); if (need > 1590) { g.PushTransform(new ScaleTransform(-1, 1, 1598, 0)); g.DrawImage(ice, new Rect(0, 0, 1600, 214)); g.Pop(); } g.Pop(); }
            int high = (int)Math.Ceiling(214 * zy), edge = Math.Max(2, (int)(30 * zy)); var b = new RenderTargetBitmap(wide, high, 96, 96, PixelFormats.Pbgra32); b.Render(v); var px = new int[wide * high]; b.CopyPixels(px, wide * 4, 0); var low = new int[wide]; for (int x = 0; x < wide; x++) for (int y = high - 1; y >= 0; y--) if ((uint)px[y * wide + x] >> 24 > 40) { low[x] = y; break; }
            rim = new Flurry.Sprite { W = wide, H = edge, Px = px.Take(wide * edge).ToArray() }; var cuts = Cuts(low, 5); for (int n = 0; n + 1 < cuts.Count; n++) { int a = cuts[n], w1 = cuts[n + 1] - a, deep = 0; for (int x = a; x < a + w1; x++) deep = Math.Max(deep, low[x]); if (deep <= edge + 1) continue; int over = 2, hh = deep - edge + 2 + over; var s = new Flurry.Sprite { W = w1 + 2, H = hh, Px = new int[(w1 + 2) * hh] }; for (int y = 0; y < hh - 1; y++) for (int x = 0; x < w1; x++) { int yy = y + edge - over; if (yy >= 0 && yy < high) s.Px[y * s.W + x + 1] = px[yy * wide + a + x]; } icicles.Add(new Icicle { X = a + w1 / 2.0 - wide / 2.0, Len = deep - edge, Pic = s, FY = edge - over, Wait = 1.2 * r.NextDouble() + 2.5 * r.NextDouble() }); }
        }
        void Frost(double dt)
        {
            Rect box; double inset; if (!IceBox(out box, out inset)) { return; } double k = iceK; iceX = box.X + box.Width / 2; iceY = box.Bottom - 3.5; grown = Math.Min(1, grown + dt * .4);
            foreach (var q in icicles)
            {
                q.Wait -= dt; switch (q.State)
                {
                    case 0: if (q.Wait > 0) break; q.G += dt / (5 + q.Len * .16); if (q.G >= 1) { q.G = 1; q.State = 1; q.Wait = 7 + 26 * r.NextDouble(); } break;
                    case 1: if (q.Wait <= 0 && q.Len > 5 * k) { q.State = 2; q.Wait = .75; } break;
                    case 2: if (q.Wait > 0) break; q.State = 3; q.FX = iceX + q.X / k; q.Y = iceY + q.FY / k; q.V = 20; q.A = 0; q.W = (r.NextDouble() - .5) * 1.1; for (int i = 0; i < 4; i++) Splinter(q.FX + (r.NextDouble() - .5) * 8, q.Y, 60, 1.6); break;
                    case 3: { double foot = q.Y + q.Len / k; q.V += 1350 * dt; q.Y += q.V * dt; q.A += q.W * dt; var s = Under(q.FX, foot - 6, q.Y + q.Len / k, 6); if (s == null && q.Y < h) break; q.State = 0; q.G = 0; q.Wait = 2.5 + 6 * r.NextDouble(); if (s == null) break; Broken++; double at = Top(s, q.FX); rings.Add(new Ring { X = q.FX, Y = at - 3, Far = 26 }); int n = 6 + (int)(q.Len / k / 3); for (int i = 0; i < n; i++) Splinter(q.FX + (r.NextDouble() - .5) * 7, at - 4, 130 + 200 * r.NextDouble(), 1.8 + 3.2 * r.NextDouble()); Puff(q.FX, at - 3, 5, 70); break; }
                }
            }
            for (int i = shards.Count - 1; i >= 0; i--) { var q = shards[i]; q.Age += dt; double was = q.Y; q.V += 900 * dt; q.X += q.U * dt; q.Y += q.V * dt; q.A += q.W * dt; if (q.V > 0 && q.Age > .06) { var s = Under(q.X, was - 3, q.Y + 2, 3); if (s != null) { q.Y = Top(s, q.X) - 2; q.V *= -.36; q.U *= .55; q.W *= .5; } } if (q.Age > 1.9 || q.Y > h + 30) shards.RemoveAt(i); }
        }
        void Splinter(double x, double y, double speed, double size) { if (shards.Count > 160) return; double a = -Math.PI * (.08 + .84 * r.NextDouble()); shards.Add(new Shard { X = x, Y = y, U = Math.Cos(a) * speed, V = Math.Sin(a) * speed * .9, W = (r.NextDouble() - .5) * 18, A = r.NextDouble() * 6, S = size, K = r.Next(4) }); }
        void Ice_(Flurry f, double k)
        {
            Rect box; double inset; if (grown < 0 || !IceBox(out box, out inset)) return; iceK = k; int wide = (int)((box.Width - 2 * inset) * k / 6) * 6; if (wide < 40) return; if (rim == null || Math.Abs(wide - iceWide) > 5) try { Freeze(wide, k); } catch (Exception e) { App.Log("ice: " + e.Message); grown = -1e9; return; }
            double x = iceX * k, y = iceY * k; if (iceX == 0) return; foreach (var q in icicles) { if (q.State == 3) { f.Turn(q.Pic, q.FX * k, q.Y * k, q.A, 1, 1, 1, 0, -q.Pic.H / 2.0); continue; } if (q.G <= 0) continue; double g = q.G * (2 - q.G), shake = q.State == 2 ? 1.3 * Math.Sin(t * 85) * (1 - q.Wait / .75) : 0; f.Turn(q.Pic, x + q.X + shake, y + q.FY, 0, .55 + .45 * g, g, Math.Min(1, q.G * 3), 0, -q.Pic.H / 2.0); if (q.State == 0 && q.G > .1) f.Put(Glow_(2, 1.8), x + q.X, y + q.FY + q.Len * g, .45 + .35 * Math.Sin(t * 3 + q.X)); }
            f.Turn(rim, x, y, 0, 1, grown, 1, 0, -rim.H / 2.0);
            foreach (var q in shards) f.Turn(Of(-690000 - q.K, 7, k, g => { string[] cut = { "M-5 2 L-1 -5 L5 -1 L2 4 Z", "M-3 5 L-2 -5 L3 -3 L2 4 Z", "M-5 -1 L1 -4 L5 1 L0 3 Z", "M0 -6 L3 1 L0 5 L-3 0 Z" }; g.DrawGeometry(new LinearGradientBrush(Color.FromArgb(235, 0xF6, 0xFC, 0xFF), Color.FromArgb(120, 0x86, 0xC2, 0xF4), 50), P(0xC0FFFFFF, .7), G(cut[q.K])); }), q.X * k, q.Y * k, q.A, q.S / 5, q.S / 5, Math.Min(1, (1.9 - q.Age) * 2));
            for (int i = 0; i < 3; i++) { double p = (t * .19 + i * .37) % 1, a = Math.Sin(p * Math.PI); int n = (int)(t * .19 + i * .37) * 7 + i * 13; double u = Math.Sin(n * 12.9898) * 43758.5; u -= Math.Floor(u); f.Put(Glow_(2, 2 + 5 * a * a), x + (u - .5) * wide * .94, y + (3 + 9 * u) * k, a * a * a); }
        }
        double grown;
    }
}
