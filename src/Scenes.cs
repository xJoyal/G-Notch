using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// Each season has its scene: a blossoming or an autumn branch that reaches in from the corner, a meadow at night whose grass bends away from your cursor, lightning in the rain, balloons in February, and fleets of lanterns at Diwali.
partial class Season
{
    internal partial class World
    {
        class Tuft { public double X, Y, P, S, A; public int K; } readonly List<Tuft> tufts = new List<Tuft>(); readonly List<double[]> limbs = new List<double[]>(); class Blade { public double X, H, B, V, P; public int K; } readonly List<Blade> grass = new List<Blade>(); class Bloom { public double X, Up, Open, P; public int C; } readonly List<Bloom> blooms = new List<Bloom>();
        class Balloon { public double X, Y, P, S; public int C; } readonly List<Balloon> balloons = new List<Balloon>(); double blow, nextGust = 9, nextBolt = 12, flash, nextBalloon = 6, nextFleet = 14; List<Point> bolt = new List<Point>(); double boltAge = 9; internal int Popped, Shaken;
        internal bool Dressed { get { return kind == 1 || kind == 4 ? tufts.Count > 20 : kind == 3 ? grass.Count > 60 : true; } } internal Point Tip { get { var q = tufts.OrderBy(z => z.X).First(); return Leafy(q); } } internal Point? Heart { get { return balloons.Count == 0 ? (Point?)null : new Point(balloons[0].X, balloons[0].Y); } }

        // the branch grows from the upper right corner: every limb in two, thinner and more bent each time. Places count from that corner
        void Grow(double x, double y, double a, double len, double thick, int deep, Random q)
        {
            double ex = x + Math.Cos(a) * len, ey = y + Math.Sin(a) * len, mx = (x + ex) / 2 + 9 * (q.NextDouble() - .5) * deep, my = (y + ey) / 2 + 9 * (q.NextDouble() - .5) * deep; limbs.Add(new[] { x, y, mx, my, ex, ey, thick }); if (deep <= 3) for (int i = 0; i < (deep == 0 ? 1 : 1 + q.Next(2)); i++) { double z = .3 + .7 * q.NextDouble(); tufts.Add(new Tuft { X = x + (ex - x) * z + (q.NextDouble() - .5) * 26, Y = y + (ey - y) * z + (q.NextDouble() - .5) * 22, P = q.NextDouble() * 6, S = .7 + .6 * q.NextDouble(), A = q.NextDouble() * 6.28, K = q.Next(3) }); }
            if (deep == 0) return; double turn = .40 + .30 * q.NextDouble(); Grow(ex, ey, a - turn, len * (.70 + .12 * q.NextDouble()), thick * .62, deep - 1, q); Grow(ex, ey, a + turn * .8, len * (.66 + .16 * q.NextDouble()), thick * .58, deep - 1, q);
        }
        void Plant()
        {
            var q = new Random(12); if (kind == 1 || kind == 4) { Grow(14, -12, 2.86, 168, 16, 5, q); return; } if (kind != 3) return; for (double x = -6; x < w + 6; x += 5.5 + 3 * q.NextDouble()) grass.Add(new Blade { X = x, H = 20 + 44 * Math.Pow(q.NextDouble(), 1.4) * (.6 + .4 * Math.Sin(x * .011)), P = q.NextDouble() * 6, K = q.Next(5) }); for (int i = 0; i < 17; i++) blooms.Add(new Bloom { X = w * (i + .2 + .6 * q.NextDouble()) / 17, Up = 30 + 34 * q.NextDouble(), P = q.NextDouble() * 6, C = i % 3 });
        }
        double Wind { get { return .022 * Math.Sin(t * .8) + .012 * Math.Sin(t * 1.9 + 1) + .07 * blow * Math.Sin(t * 7); } }
        Point Leafy(Tuft q) { double a = Wind * (1 + .4 * Math.Sin(q.P)), c = Math.Cos(a), s = Math.Sin(a); return new Point(w + q.X * c - q.Y * s + 1.5 * Math.Sin(t * 2 + q.P), q.X * s + q.Y * c + 1.5 * Math.Cos(t * 1.7 + q.P)); }

        bool scened; void SceneStep(double dt)
        {
            if (!scened) { scened = true; Plant(); } blow = Math.Max(0, blow - dt * .5);
            if (kind == 1 || kind == 4) { if ((nextGust -= dt) < 0) { nextGust = 14 + 20 * r.NextDouble(); blow = .8; Shower(16); } if (r.Next(26) == 0 && all.Count < 160 && tufts.Count > 0) Fly(tufts[r.Next(tufts.Count)], 20); }
            if (kind == 3) { foreach (var b in grass) { double dx = b.X - hand.X, near = hand.Y > h - 120 ? Math.Max(0, 1 - Math.Abs(dx) / 74) : 0, to = Math.Sign(dx == 0 ? 1 : dx) * near * .95 + .10 * Math.Sin(t * 1.1 + b.X * .012) + .05 * Math.Sin(t * 2.7 + b.P); b.V += ((to - b.B) * 90 - b.V * 9) * dt; b.B += b.V * dt; } foreach (var b in blooms) { double d = Math.Sqrt((b.X - hand.X) * (b.X - hand.X) + (h - b.Up - hand.Y) * (h - b.Up - hand.Y)); b.Open += ((d < 150 ? 1 : .22) - b.Open) * Math.Min(1, dt * 2.6); } }
            if (kind == 2) { flash = Math.Max(0, flash - dt * 2.6); boltAge += dt; if ((nextBolt -= dt) < 0) { nextBolt = 26 + 34 * r.NextDouble(); Strike(w * (.1 + .8 * r.NextDouble())); } }
            if (kind == 5) { if ((nextBalloon -= dt) < 0 && balloons.Count < 4) { nextBalloon = 9 + 10 * r.NextDouble(); balloons.Add(new Balloon { X = w * (.08 + .84 * r.NextDouble()), Y = h + 60, P = r.NextDouble() * 6, S = .8 + .6 * r.NextDouble(), C = r.Next(4) }); } foreach (var b in balloons) { b.Y -= 34 * dt * b.S; b.X += 14 * Math.Sin(t * .7 + b.P) * dt; } balloons.RemoveAll(b => b.Y < -90); }
            if (kind == 6 && (nextFleet -= dt) < 0) { nextFleet = 55 + 40 * r.NextDouble(); double x = w * (.15 + .7 * r.NextDouble()); for (int i = 0; i < 9; i++) sky.Add(new Sky { X = Math.Max(30, Math.Min(w - 30, x + (r.NextDouble() - .5) * 420)), Y = h + 40 + 260 * r.NextDouble(), V = -40, Age = -r.NextDouble() * 6 }); }
        }
        void Fly(Tuft q, double push) { var p = Leafy(q); all.Add(new Bit { X = p.X, Y = p.Y, U = -push * r.NextDouble() * 4, V = 20 + 30 * r.NextDouble(), S = kind == 4 ? 7 + r.NextDouble() * 5 : 5 + r.NextDouble() * 4, P = r.NextDouble() * 6, A = r.NextDouble() * 360, W = (r.NextDouble() - .5) * 160, K = r.Next(4), Loose = true, Age = .3 }); }
        void Shower(int n) { for (int i = 0; i < n && all.Count < 260 && tufts.Count > 0; i++) Fly(tufts[r.Next(tufts.Count)], 60); }
        internal void Strike(double x) { boltAge = 0; flash = 1; bolt.Clear(); double y = 0; bolt.Add(new Point(x, -4)); double end = h * (.34 + .3 * r.NextDouble()); while (y < end) { y += 12 + 26 * r.NextDouble(); x += (r.NextDouble() - .5) * 46; bolt.Add(new Point(x, y)); } int n = bolt.Count; for (int b = 0; b < 2; b++) { int at = 2 + r.Next(Math.Max(1, n - 4)); var p = bolt[at]; bolt.Add(new Point(double.NaN, 0)); double bx = p.X, by = p.Y, way = r.Next(2) * 2 - 1; bolt.Add(p); for (int i = 0; i < 5; i++) { bx += way * (8 + 20 * r.NextDouble()); by += 10 + 16 * r.NextDouble(); bolt.Add(new Point(bx, by)); } } }
        // a click on the branch, or on a balloon
        bool Touch_(Point p)
        {
            if (tufts.Any(q => { var z = Leafy(q); return Math.Abs(z.X - p.X) < 24 && Math.Abs(z.Y - p.Y) < 24; })) { blow = 1; Shaken++; Shower(46); return true; }
            var b = balloons.FirstOrDefault(q => Math.Abs(q.X - p.X) < 30 * q.S && Math.Abs(q.Y - p.Y) < 34 * q.S); if (b == null) return false; balloons.Remove(b); Popped++; rings.Add(new Ring { X = b.X, Y = b.Y, Far = 80 }); for (int i = 0; i < 26; i++) { double a = i * .2417; var v = Fireworks.Aim(2, i, 26, 0); all.Add(new Bit { X = b.X, Y = b.Y, U = v.X * 330, V = v.Y * 300, S = 4 + 3 * r.NextDouble(), K = r.Next(4), P = a, W = 200, Loose = true, Age = .3 }); } return true;
        }
        void SceneGrabs(List<Grab> g) { if (kind == 1 || kind == 4) foreach (var q in tufts) { var p = Leafy(q); g.Add(new Grab { R = new Rect(p.X - 18, p.Y - 18, 36, 36), Bare = true }); } foreach (var b in balloons) g.Add(new Grab { R = new Rect(b.X - 26 * b.S, b.Y - 30 * b.S, 52 * b.S, 58 * b.S), Bare = true }); }

        // ---- drawing ----
        void Scene_(Flurry f, double k)
        {
            if (!scened) return; if (kind == 1 || kind == 4)
            {
                double a = Wind; f.Turn(Limbs(k), w * k, 0, a, 1, 1, 1, limbW * k / 2, -limbH * k / 2 + 30 * k); foreach (var q in tufts) { var p = Leafy(q); int n = q.K; f.Turn(Of(-700000 - n - (kind == 4 ? 10 : 0), 30, k, g => { if (kind == 1) Cluster(g, n); else Maple(g, n); }), p.X * k, p.Y * k, q.A + .16 * Math.Sin(t * 1.6 + q.P) + .5 * blow * Math.Sin(t * 9 + q.P), q.S, q.S, 1); }
            }
            else if (kind == 3)
            {
                f.Put(Of(-710000, 120, k, g => { g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(110, 0xD8, 0xE8, 0xFF), .22), new GradientStop(Color.FromArgb(0, 0xB0, 0xCC, 0xFF), 1) }), null, new Point(), 118, 118); g.DrawGeometry(new LinearGradientBrush(Colors.White, Color.FromRgb(0xC8, 0xDC, 0xFF), 60), null, Geometry.Combine(new EllipseGeometry(new Point(), 27, 27), new EllipseGeometry(new Point(13, -8), 25, 25), GeometryCombineMode.Exclude, null)); }), w * .86 * k, 128 * k, .85); f.Put(Of(-710001, 60, k, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 0x60, 0xE0, 0xA8), Color.FromArgb(0, 0x40, 0xC0, 0x90)), null, new Point(), 58, 58)), hand.X * k, Math.Max(hand.Y, h - 30) * k, hand.Y > h - 160 ? .8 : .25);
                foreach (var b in blooms) { double sway = .10 * Math.Sin(t * 1.1 + b.X * .012), x = b.X + Math.Sin(sway) * b.Up, y = h - b.Up; f.Line(b.X * k, h * k, x * k, y * k, unchecked((int)0xD02E7A58)); int step = (int)Math.Round(b.Open * 8), c = b.C; f.Put(Of(-720000 - c * 9 - step, 26, k, g => Flower(g, c, step / 8.0)), x * k, y * k, 1); }
                foreach (var b in grass) { int n = b.K; f.Turn(Of(-730000 - n, 34, k, g => { Color lo = n < 2 ? Color.FromRgb(0x0A, 0x2C, 0x2A) : Color.FromRgb(0x10, 0x46, 0x38), hi = n < 2 ? Color.FromRgb(0x2A, 0x7C, 0x5C) : n < 4 ? Color.FromRgb(0x4A, 0xB8, 0x84) : Color.FromRgb(0x9A, 0xE8, 0xB0); g.DrawGeometry(new LinearGradientBrush(hi, lo, 90), null, G("M-2.6 32 C-2 10 -1 -14 3 -32 C2.6 -10 2.8 12 2.6 32 Z")); }), b.X * k, (h + 3) * k, b.B, 1, b.H / 64, 1, 0, 32 * k); }
            }
            else if (kind == 2 && boltAge < .55)
            {
                double on = boltAge < .06 ? 1 : boltAge < .12 ? .25 : Math.Max(0, 1 - (boltAge - .12) / .4); if (bolt.Count > 0) f.Put(Of(-740000, 300, k, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 0xC8, 0xD8, 0xFF), Color.FromArgb(0, 0xA0, 0xB8, 0xFF)), null, new Point(), 298, 298)), bolt[0].X * k, 60 * k, on * .8);
                if (on > .1) for (int i = 0; i + 1 < bolt.Count; i++) { if (double.IsNaN(bolt[i].X) || double.IsNaN(bolt[i + 1].X)) continue; var a = bolt[i]; var b = bolt[i + 1]; int n = (int)((b - a).Length / 5) + 1; for (int j = 0; j < n; j++) f.Put(Of(-740001, 9, k, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(130, 0xA8, 0xC0, 0xFF), Color.FromArgb(0, 0x90, 0xA8, 0xFF)), null, new Point(), 8.5, 8.5)), (a.X + (b.X - a.X) * j / n) * k, (a.Y + (b.Y - a.Y) * j / n) * k, on * .5); f.Line(a.X * k, a.Y * k, b.X * k, b.Y * k, (int)(255 * on) << 24 | 0xF6F9FF); }
            }
            else if (kind == 5) foreach (var b in balloons) { int c = b.C; f.Line(b.X * k, (b.Y + 24 * b.S) * k, (b.X + 5 * Math.Sin(t * 1.4 + b.P)) * k, (b.Y + 62 * b.S) * k, unchecked((int)0xA0E8D8E0)); f.Turn(Of(-750000 - c, 38, k * 1.3, g => { Color z = new[] { Color.FromRgb(0xFF, 0x3D, 0x6E), Color.FromRgb(0xFF, 0x7A, 0xA8), Color.FromRgb(0xE8, 0x2C, 0x4C), Color.FromRgb(0xB0, 0x5C, 0xFF) }[c]; g.PushTransform(new ScaleTransform(25, 25)); g.DrawGeometry(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Colors.White, 0), new GradientStop(z, .42), new GradientStop(Color.FromRgb((byte)(z.R * .5), (byte)(z.G * .4), (byte)(z.B * .5)), 1) }) { GradientOrigin = new Point(.3, .22), Center = new Point(.45, .4), RadiusX = .75, RadiusY = .8 }, null, heart); g.Pop(); g.DrawGeometry(Mat.S(z), null, G("M-3 27 L3 27 L0 21 Z")); g.DrawEllipse(S(0x80FFFFFF), null, new Point(-13, -13), 5, 3.4); }), b.X * k, b.Y * k, .07 * Math.Sin(t * 1.4 + b.P), b.S / 1.3, b.S / 1.3, 1); }
        }
        double limbW, limbH; Flurry.Sprite Limbs(double k)
        {
            Flurry.Sprite s; if (made.TryGetValue(-701000, out s)) return s; limbW = -limbs.Min(l => l[4]) + 24; limbH = limbs.Max(l => l[5]) + 54; made[-701000] = s = Flurry.Make(limbW / 2, limbH / 2, k, g => { g.PushTransform(new TranslateTransform(limbW / 2, -limbH / 2 + 30)); foreach (var l in limbs.OrderByDescending(z => z[6])) { var path = G(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M{0:0.0} {1:0.0} Q{2:0.0} {3:0.0} {4:0.0} {5:0.0}", l[0], l[1], l[2], l[3], l[4], l[5])); g.DrawGeometry(null, P(0xFF2E1E1C, l[6] + 1.6), path); g.DrawGeometry(null, P(kind == 1 ? 0xFF5C3E3A : 0xFF54382A, l[6]), path); g.PushTransform(new TranslateTransform(-.8, -l[6] * .22)); g.DrawGeometry(null, P((uint)(kind == 1 ? 0x70E8B8C0 : 0x70F0C080), Math.Max(.6, l[6] * .22)), path); g.Pop(); } g.Pop(); }); return s;
        }
        static void Cluster(DrawingContext g, int n)
        {
            var q = new Random(n + 3); for (int i = 0; i < 9; i++) { double x = (q.NextDouble() - .5) * 34, y = (q.NextDouble() - .5) * 32, s = 6.4 + 3.4 * q.NextDouble(), turn = q.NextDouble() * 72, deep = i / 9.0; g.PushTransform(new MatrixTransform(1, 0, 0, 1, x, y)); g.PushTransform(new RotateTransform(turn)); for (int j = 0; j < 5; j++) { g.PushTransform(new RotateTransform(j * 72)); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, (byte)(0xD0 + 40 * deep), (byte)(0xDE + 28 * deep)), Color.FromRgb((byte)(0xE8 + 16 * deep), (byte)(0x86 + 50 * deep), (byte)(0xA8 + 44 * deep)), 90), null, G(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M0 0 C{0} {1} {0} {2} {3} {4} L0 {5} L-{3} {4} C-{0} {2} -{0} {1} 0 0 Z", s * .58, -s * .3, -s * .8, s * .2, -s, -s * .84))); g.Pop(); } for (int j = 0; j < 5; j++) { g.PushTransform(new RotateTransform(j * 72 + 36)); g.DrawLine(P(0xC0D8506E, .7), new Point(), new Point(0, -s * .42)); g.DrawEllipse(S(0xFFFFD868), null, new Point(0, -s * .44), .8, .8); g.Pop(); } g.Pop(); g.Pop(); }
        }
        static void Maple(DrawingContext g, int n) { var q = new Random(n + 9); uint[] c = { 0xFFD8442A, 0xFFE8782C, 0xFFF2B03A, 0xFFB43224, 0xFFE05A28 }; for (int i = 0; i < 7; i++) { double x = (q.NextDouble() - .5) * 36, y = (q.NextDouble() - .5) * 34, s = 7 + 4.5 * q.NextDouble(); g.PushTransform(new MatrixTransform(1, 0, 0, 1, x, y)); g.PushTransform(new RotateTransform(q.NextDouble() * 360)); g.PushTransform(new ScaleTransform(s, s)); g.DrawGeometry(S(c[(i + n) % 5]), P(0x40401008, .06), leaf); g.DrawLine(P(0x70602010, .07), new Point(0, -.8), new Point(0, 1.3)); g.Pop(); g.Pop(); g.Pop(); } }
        static void Flower(DrawingContext g, int c, double open)
        {
            Color a = new[] { Color.FromRgb(0x8A, 0xD8, 0xFF), Color.FromRgb(0xD0, 0xA0, 0xFF), Color.FromRgb(0xFF, 0xD8, 0x8A) }[c]; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(40 + 150 * open), a.R, a.G, a.B), Color.FromArgb(0, a.R, a.G, a.B)), null, new Point(), 24, 24); for (int i = 0; i < 6; i++) { g.PushTransform(new RotateTransform((i - 2.5) * (12 + 48 * open))); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb((byte)((a.R + 255) / 2), (byte)((a.G + 255) / 2), (byte)((a.B + 255) / 2)), Color.FromRgb((byte)(a.R * .7), (byte)(a.G * .7), (byte)(a.B * .85)), 90), null, G("M0 1 C4.4 -3 4 -10 0 -13 C-4 -10 -4.4 -3 0 1 Z")); g.Pop(); } g.DrawEllipse(S(0xFFFFF6C8), null, new Point(), 1.4 + 1.6 * open, 1.4 + 1.6 * open);
        }
    }
}
