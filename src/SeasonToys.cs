using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// What you can take hold of in the snow: roll a ball along it and it grows, put three on each other and it is a snowman, throw him and he bursts. And the string of lights along the top, a real rope that swings.
partial class Season
{
    internal class Grab { public Rect R; public bool Bare, Tree; }   // Bare: only where the desktop itself is under the cursor
    static volatile Grab[] grabs = new Grab[0]; static bool eaten;
    // on the mouse hook's thread. True: the app under the cursor doesn't get this one
    public static bool Mouse(int msg, int x, int y, Func<bool> desktop, int wheel)
    {
        if (msg == 0x202 && eaten) { eaten = false; App.UI.BeginInvoke(new Action(() => { if (open != null) open.world.Let(); })); return true; } double px = x / Scr.K - Scr.L, py = y / Scr.K - Scr.T; if (msg != 0x201) return TreeMouse(msg, px, py, wheel, desktop); eaten = false; var all = grabs; if (all.Length == 0) return false;
        foreach (var g in all) if (g.R.Contains(px, py) && (!g.Bare || desktop())) { eaten = true; App.UI.BeginInvoke(new Action(() => { if (open != null) open.world.Take(new Point(px, py)); })); return true; } return false;
    }

    internal partial class World
    {
        // a ball, two on each other, or a whole snowman; X, Y is the middle of it
        internal class Toy { public double X, Y, U, V, A, W, Pop = 1, Vp, Age, Lie; public List<double> R = new List<double>(); public bool Held, Air, Done, Thrown; public IntPtr On; public double Dx, Goal = double.NaN, Grow, Jump = double.NaN; public double Half { get { return Done ? 30 * Size : R.Sum() * .86; } } public double Size { get { return Math.Max(.75, Math.Min(3.2, R.Sum() / 33)); } } public double Wide { get { return Done ? 14 * Size : R.Max(); } } }
        class Piece { public double X, Y, U, V, A, W, Age; public int K; public double S; } class Ring { public double X, Y, Age, Far; }
        internal readonly List<Toy> toys = new List<Toy>(); readonly List<Piece> pieces = new List<Piece>(); readonly List<Ring> rings = new List<Ring>(); double shake; Point hand0; double hu, hv; Toy mine; internal double plan = 14; int step; IntPtr site; double spot;
        public bool Lively { get { return mine != null || held || TreeMoves || sky.Any(s => Math.Abs(s.U) + Math.Abs(s.V) > 170) || Light(kind) && all.Any(b => b.V < 0 || b.V > 160) || pieces.Any(p => p.K < 6) || rings.Count > 0 || toys.Any(q => q.Air || !double.IsNaN(q.Goal) || Math.Abs(q.Vp) > .02); } }
        double Top(Shelf_ s, double x) { return s.T.Y - s.Heap[Math.Max(0, Math.Min(s.Heap.Length - 1, (int)((x - s.T.L) / Cell)))] * .7; }
        Shelf_ Under(double x, double y0, double y1, double reach) { Shelf_ best = null; foreach (var s in shelves.Values) if (x > s.T.L && x < s.T.R && Seen(s.T, x)) { double top = Top(s, x); if (y0 <= top + reach && y1 >= top && (best == null || top < Top(best, x))) best = s; } return best; }

        public void Take(Point p)
        {
            if (kind != 0) { Hold(p); return; } if (mine != null || Festival(p)) return; mine = toys.Where(q => Math.Abs(q.X - p.X) < q.Wide + 7 && Math.Abs(q.Y - p.Y) < q.Half + 8).OrderBy(q => Math.Abs(q.X - p.X)).FirstOrDefault();
            if (mine == null) { var s = shelves.Values.FirstOrDefault(q => p.X > q.T.L && p.X < q.T.R && Seen(q.T, p.X) && p.Y > q.T.Y - 46 && p.Y < q.T.Y + 4); if (s == null || toys.Count > 14) return; mine = new Toy { X = p.X, Y = Top(s, p.X) - 6 }; mine.R.Add(6); toys.Add(mine); Puff(p.X, s.T.Y - 6, 7, 90); Dig(s, p.X, .35); }
            mine.Held = true; mine.Air = false; mine.On = IntPtr.Zero; mine.Goal = mine.Jump = double.NaN; mine.Lie = -1; hu = hv = 0; hand0 = p; mine.Vp = 3;
        }
        public void Let() { if (kind != 0) { Release(); return; } if (LetTree() || mine == null) return; var q = mine; mine = null; q.Held = false; q.Air = q.Thrown = true; double most = 2600, v = Math.Sqrt(hu * hu + hv * hv), k = v > most ? most / v : 1; q.U = hu * k; q.V = hv * k; q.W = q.U * .55; }
        void Dig(Shelf_ s, double x, double keep) { int i = (int)((x - s.T.L) / Cell); for (int d = -1; d <= 1; d++) if (i + d >= 0 && i + d < s.Heap.Length) s.Heap[i + d] *= keep + (d == 0 ? 0 : .2); }
        void Puff(double x, double y, int n, double far) { for (int i = 0; i < n && all.Count < 700; i++) { double a = r.NextDouble() * 6.283, f = far * (.25 + r.NextDouble()); all.Add(new Bit { X = x, Y = y, U = Math.Cos(a) * f, V = Math.Sin(a) * f * .8 - far * .3, S = 1.2 + 3.4 * r.NextDouble(), P = r.NextDouble() * 6, Loose = true, Heavy = true }); } }
        internal void Burst(Toy q)
        {
            double v = Math.Sqrt(q.U * q.U + q.V * q.V); Puff(q.X, q.Y, q.Done ? 110 : 26 + (int)q.R.Sum(), 220 + v * .24); rings.Add(new Ring { X = q.X, Y = q.Y, Far = q.Done ? 120 : 60 }); shake = Math.Min(1, shake + (q.Done ? .8 : .35)); foreach (double b in q.R) for (int i = 0; i < 3; i++) pieces.Add(new Piece { K = 0, S = b * (.3 + .3 * r.NextDouble()), X = q.X, Y = q.Y, U = (r.NextDouble() - .5) * 620 - q.U * .25, V = -120 - 420 * r.NextDouble(), W = (r.NextDouble() - .5) * 700 });
            if (q.Done) for (int k = 1; k <= 5; k++) pieces.Add(new Piece { K = k, S = q.Size, X = q.X, Y = q.Y - 14, U = (r.NextDouble() - .5) * 560 - q.U * .15, V = -260 - 380 * r.NextDouble(), W = (r.NextDouble() - .5) * 1100 }); toys.Remove(q); if (mine == q) mine = null; if (q.Done) plan = Math.Max(plan, t + 25);
        }
        // two snowmen become one bigger one, and a ball makes him grow; the large ones wear a crown
        void Merge(Toy low, Toy q)
        {
            double a = low.R.Sum(x => x * x * x), b = q.R.Sum(x => x * x * x), k = Math.Min(3.2 * 33 / low.R.Sum(), Math.Pow((a + b) / a, 1 / 3.0) * (q.Done ? 1.08 : 1.02)); low.R = low.R.Select(x => x * k).ToList(); toys.Remove(q); low.Pop = .6; low.Vp = q.Done ? 10 : 6; double foot = low.Y; low.Done = true; Puff(low.X, foot, q.Done ? 60 : 18, 190); rings.Add(new Ring { X = low.X, Y = foot, Far = q.Done ? 130 : 60 });
            if (q.Done) { shake = Math.Min(1, shake + .3); for (int i = 0; i < 18; i++) pieces.Add(new Piece { K = 6 + r.Next(4), S = 1, X = low.X, Y = low.Y - 30, U = (r.NextDouble() - .5) * 620, V = -240 - 360 * r.NextDouble(), W = (r.NextDouble() - .5) * 900 }); }
        }
        void Join(Toy low, Toy q) { low.R.AddRange(q.R); low.R = low.R.OrderByDescending(x => x).Take(3).ToList(); toys.Remove(q); low.Vp = -5; Puff(low.X, low.Y - low.Half * .4, 14, 130); if (low.R.Count == 3) { low.Done = true; low.Pop = .55; low.Vp = 9; rings.Add(new Ring { X = low.X, Y = low.Y, Far = 90 }); Puff(low.X, low.Y, 34, 230); for (int i = 0; i < 14; i++) pieces.Add(new Piece { K = 6 + r.Next(4), S = 1, X = low.X, Y = low.Y - 20, U = (r.NextDouble() - .5) * 520, V = -200 - 330 * r.NextDouble(), W = (r.NextDouble() - .5) * 900 }); } }

        void Play_(double dt)
        {
            if (dt <= 0) return; shake = Math.Max(0, shake - dt * 3); for (int i = rings.Count - 1; i >= 0; i--) if ((rings[i].Age += dt) > .5) rings.RemoveAt(i);
            for (int i = pieces.Count - 1; i >= 0; i--) { var p = pieces[i]; p.Age += dt; p.V += 1250 * dt; p.X += p.U * dt; p.Y += p.V * dt; p.A += p.W * dt; if (p.K < 6 && p.V > 0) { var s = Under(p.X, p.Y - p.V * dt - 2, p.Y + 3, 4); if (s != null && p.Age > .15) { if (p.K == 0) { Drop(s, p.X, p.S * 1.6, s.T.H == IntPtr.Zero ? Full * 1.7 : Full); pieces.RemoveAt(i); continue; } p.Y = Top(s, p.X) - 3; p.V *= -.35; p.U *= .55; p.W *= .4; } } if (p.Y > h + 40 || p.Age > (p.K < 6 ? 3.2 : 1.5)) pieces.RemoveAt(i); }
            hu += ((hand.X - hand0.X) / dt - hu) * Math.Min(1, dt * 22); hv += ((hand.Y - hand0.Y) / dt - hv) * Math.Min(1, dt * 22); double moved = hand.X - hand0.X; hand0 = hand;
            foreach (var q in toys.ToList())
            {
                if (!toys.Contains(q)) continue; q.Age += dt; q.Vp += ((1 - q.Pop) * 320 - q.Vp * 13) * dt; q.Pop += q.Vp * dt;
                if (q.Held)
                {
                    double tx = hand.X, ty = hand.Y; if (q.R.Count == 1) { double foot = ty + q.R[0]; var s = shelves.Values.Where(z => !z.T.Low && tx > z.T.L && tx < z.T.R && Seen(z.T, tx) && foot > Top(z, tx) - 5 && foot < Top(z, tx) + 64).OrderBy(z => Math.Abs(Top(z, tx) - foot)).FirstOrDefault(); if (s != null) { ty = Top(s, tx) - q.R[0] * .9; double d = Math.Abs(moved), deep = s.Heap[Math.Max(0, Math.Min(s.Heap.Length - 1, (int)((tx - s.T.L) / Cell)))]; q.A += moved / q.R[0] * 57.3; if (deep > 1.2 && d > .5) { q.R[0] = Math.Min(25, q.R[0] + d * .032 * Math.Min(1, deep / 8)); Dig(s, tx, Math.Max(.4, 1 - d * .03)); if (r.Next(3) == 0) Puff(tx, Top(s, tx), 1, 60); } } } else ty += q.Half * .8;
                    q.X += (tx - q.X) * Math.Min(1, dt * 26); q.Y += (ty - q.Y) * Math.Min(1, dt * 26); if (q.R.Count > 1) { double lean = Math.Max(-62, Math.Min(62, hu * .055)); q.W += ((lean - q.A) * 95 - q.W * 7) * dt; q.A += q.W * dt; } continue;
                }
                if (q.Air)
                {
                    double y0 = q.Y + q.Half; q.V += 1500 * dt; q.X += q.U * dt; q.Y += q.V * dt; q.A += q.W * dt; double speed = Math.Sqrt(q.U * q.U + q.V * q.V); if (q.X < q.Wide && q.U < 0 || q.X > w - q.Wide && q.U > 0 || q.Y < q.Half && q.V < 0) { bool side = q.Y >= q.Half; if (Math.Abs(side ? q.U : q.V) > 260) { q.X = Math.Max(4, Math.Min(w - 4, q.X)); q.Y = Math.Max(4, q.Y); Burst(q); continue; } if (side) q.U *= -.4; else q.V *= -.4; }
                    var pal = toys.FirstOrDefault(z => z != q && z.Done && !z.Held && !z.Air && Math.Abs(z.X - q.X) < (z.Wide + q.Wide) * .85 && Math.Abs(z.Y - q.Y) < z.Half + q.Half * .8);
                    if (Struck(q)) { Burst(q); continue; }
                    if (pal != null) { if (speed < 900) Merge(pal, q); else { if (q.Done) Burst(pal); else { pal.Vp -= 6; pal.W += Math.Sign(q.U) * 260; } Burst(q); } continue; }
                    if (q.V <= 0) continue; var low = toys.FirstOrDefault(z => z != q && !z.Air && !z.Held && !z.Done && z.R.Count + q.R.Count <= 3 && !q.Done && Math.Abs(z.X - q.X) < (z.R.Max() + q.R.Max()) * .62 && q.Y + q.Half > z.Y - z.Half && y0 - 30 < z.Y - z.Half + 16); if (low != null && double.IsNaN(low.Goal)) { Join(low, q); continue; }
                    var s = Under(q.X, y0 - 4, q.Y + q.Half, 5); if (s == null) { if (q.Y > h + 80) toys.Remove(q); continue; } if (speed > (q.Done ? 620 : 900)) { q.Y = Top(s, q.X) - q.Half; Burst(q); continue; }
                    q.Y = Top(s, q.X) - q.Half; if (q.V > 190) { q.V *= -.28; q.U *= .6; q.W *= .5; q.Vp -= 2.5; Puff(q.X, q.Y + q.Half, 5, 70); continue; } q.Air = q.Thrown = false; q.On = s.T.H; q.Dx = q.X - s.T.L; q.U = q.V = 0; q.W = 0; continue;
                }
                Shelf_ on; if (!shelves.TryGetValue(q.On, out on) || !Seen(on.T, q.X)) { q.Air = true; q.U = (r.NextDouble() - .5) * 260; q.V = -90; q.W = q.U; continue; }
                q.X = on.T.L + q.Dx; if (!double.IsNaN(q.Goal)) { double way = q.Goal - q.Dx, go = Math.Sign(way) * Math.Min(Math.Abs(way), 118 * dt); q.Dx += go; q.A += go / q.R[0] * 57.3; q.R[0] = Math.Min(q.Grow, q.R[0] + Math.Abs(go) * .07); if (r.Next(5) == 0) Puff(q.X, on.T.Y - 3, 1, 50); if (Math.Abs(way) < 1.5) { q.Goal = double.NaN; if (!double.IsNaN(q.Jump)) { double far = q.Jump - q.Dx, up = 520, time = .62; q.Air = true; q.V = -up; q.U = far / time; q.W = q.U * 2; q.Jump = double.NaN; } } }
                double upright = q.R.Count > 1 ? 0 : q.A; q.W += ((upright - q.A) * 80 - q.W * 8) * dt; q.A += q.W * dt; q.Y = Top(on, q.X) - q.Half + 1;
            }
            // left alone, a snowman builds himself: three balls roll up, the second and the third jump
            if (t > plan && mine == null) { if (step == 0) { var s = shelves.Values.Where(z => !z.T.Low && z.T.Y > 110 && z.Heap.Max() > Full * .4 && !toys.Any(q => q.On == z.T.H && q.Done)).SelectMany(z => z.T.Seen.Select(p => new { z, p })).Where(z => z.p[1] - z.p[0] > 420).OrderByDescending(z => z.z.T.H == IntPtr.Zero ? 1 : 2 + z.p[1] - z.p[0]).FirstOrDefault(); if (s == null || toys.Any(q => q.Done)) { plan = t + 6; return; } site = s.z.T.H; spot = s.p[0] + 190 + (s.p[1] - s.p[0] - 380) * r.NextDouble() - s.z.T.L; }
                Shelf_ at; if (!shelves.TryGetValue(site, out at)) { step = 0; plan = t + 4; return; } double side = step == 1 ? -1 : 1; double[] want = { 14.5, 10.5, 7.8 }; var ball = new Toy { On = site, Dx = spot + side * (step == 0 ? 165 : 178), Goal = step == 0 ? spot : spot + side * 62, Grow = want[step], Jump = step == 0 ? double.NaN : spot }; ball.R.Add(4); ball.X = at.T.L + ball.Dx; toys.Add(ball); step = (step + 1) % 3; plan = t + (step == 0 ? 120 + r.Next(90) : 2.6); }
            var g = new List<Grab>(); if (kind == 0) { FestiveGrabs(g); foreach (var q in toys) g.Add(new Grab { R = new Rect(q.X - q.Wide - 6, q.Y - q.Half - 7, 2 * q.Wide + 12, 2 * q.Half + 12) }); foreach (var s in shelves.Values) if (!s.T.Low && s.Heap.Max() > 5) foreach (var p in s.T.Seen) g.Add(new Grab { R = new Rect(p[0], s.T.Y - 17, p[1] - p[0], 17), Bare = s.T.H == IntPtr.Zero }); } grabs = g.ToArray();
        }

        // ---- drawing them ----
        static void Ball_(DrawingContext g, double q) { g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Colors.White, .2), new GradientStop(Color.FromRgb(226, 238, 252), .72), new GradientStop(Color.FromRgb(176, 200, 232), 1) }) { GradientOrigin = new Point(.34, .28), Center = new Point(.42, .4) }, null, new Point(), q, q); foreach (var d in new[] { new[] { .3, -.2, .16 }, new[] { -.4, .25, .12 }, new[] { .1, .5, .1 } }) g.DrawEllipse(Mat.S(Color.FromArgb(0x40, 150, 178, 214)), null, new Point(q * d[0], q * d[1]), q * d[2], q * d[2] * .7); }
        void Bits(DrawingContext g, int k, double s) { var red = S(0xFFE23B4B); switch (k) { case 1: g.DrawRoundedRectangle(S(0xFF1C2230), null, new Rect(-5 * s, -6 * s, 10 * s, 10 * s), 1.4, 1.4); g.DrawLine(P(0xFF1C2230, 2.2 * s), new Point(-8 * s, 4 * s), new Point(8 * s, 4 * s)); break; case 2: g.DrawGeometry(S(0xFFFF8A2B), null, Geometry.Parse("M-4 -2 L5 0 L-4 2 Z")); break; case 3: g.DrawRoundedRectangle(red, null, new Rect(-9 * s, -2.2 * s, 18 * s, 4.4 * s), 2, 2); break; default: g.DrawLine(P(0xFF7A5232, 2 * s), new Point(-8 * s, 0), new Point(8 * s, 0)); g.DrawLine(P(0xFF7A5232, 1.6 * s), new Point(3 * s, 0), new Point(7 * s, -4 * s)); break; } }
        void Rings_(Flurry f, double k) { foreach (var q in rings) { int u = (int)(q.Age / .5 * 14.9); double v = (u + .5) / 15, far = q.Far; f.Put(Of(-40000 - (int)far * 16 - u, far + 8, k, g => { g.DrawEllipse(null, P(0xFFFFFFFF, 7 * (1 - v) + .5), new Point(), far * (1 - Math.Pow(1 - v, 3)), far * (1 - Math.Pow(1 - v, 3)) * .8); }), q.X * k, q.Y * k, (1 - v) * .75); } }
        void Toys_(Flurry f, double k)
        {
            double jx = shake > 0 ? Math.Sin(t * 95) * shake * 7 : 0, jy = shake > 0 ? Math.Cos(t * 83) * shake * 5 : 0;
            Rings_(f, k);
            foreach (var q in toys)
            {
                double x = (q.X + jx) * k, y = (q.Y + jy) * k; int pop = Math.Max(4, Math.Min(32, (int)Math.Round(q.Pop * 20)));
                if (q.Done) { int turn = (int)Math.Round(((q.A % 360) + 360) % 360 / 5) % 72, big = (int)Math.Round(q.Size * 20), part = q.Air || q.Held ? 0 : (int)((t / 4.6 % 1) * 24); double z = big / 20.0; f.Put(Of(-1000000 - (((big * 72 + turn) * 33 + pop) * 24 + part), 46 * z + 6, k, g => { g.PushTransform(new RotateTransform(turn * 5 + (turn == 0 ? 1.8 * Math.Sin(part / 24.0 * 6.2832) : 0), 0, turn == 0 ? 30 * z : 0)); g.PushTransform(new TranslateTransform(0, 30 * z)); g.PushTransform(new ScaleTransform(z * (2 - pop / 20.0), z * pop / 20.0)); Snowman_(g, part / 24.0, z > 1.8); g.Pop(); g.Pop(); g.Pop(); }), x, y, 1); }
                else { double c = Math.Cos(q.A / 57.3), s = Math.Sin(q.A / 57.3), at = q.Half; for (int i = 0; i < q.R.Count; i++) { int z = (int)Math.Round(q.R[i] * 2); at -= q.R[i] * .86; double oy = q.R.Count == 1 ? 0 : at; at -= q.R[i] * .86; int turn = (int)Math.Round(((q.A % 360) + 360) % 360 / 15) % 24; double rr = z / 2.0; f.Put(Of(-30000 - z * 24 - turn, rr + 2, k, g => { g.PushTransform(new RotateTransform(turn * 15)); Ball_(g, rr); g.Pop(); }), x + (q.R.Count == 1 ? 0 : -s * oy) * k, y + (q.R.Count == 1 ? 0 : c * oy) * k, 1); } }
            }
            foreach (var p in pieces) { int turn = (int)Math.Round(((p.A % 360) + 360) % 360 / 15) % 24, z = Math.Max(1, (int)Math.Round(p.S * 2)); double fade = Math.Min(1, ((p.K < 6 ? 3.2 : 1.5) - p.Age) * 2); int kk = p.K; double s = z / 2.0; f.Put(kk == 0 ? Of(-30000 - z * 24 - turn, s + 2, k, g => { g.PushTransform(new RotateTransform(turn * 15)); Ball_(g, s); g.Pop(); }) : kk < 6 ? Of(-60000 - (kk * 40 + z) * 24 - turn, 13 * s + 2, k, g => { g.PushTransform(new RotateTransform(turn * 15)); Bits(g, kk, s); g.Pop(); }) : Of(-90000 - kk * 24 - turn, 7, k, g => { uint[] c = { 0xFFFFD166, 0xFF7FD8FF, 0xFFFF7AC6, 0xFFFFFFFF }; g.PushTransform(new RotateTransform(turn * 15)); g.DrawGeometry(S(c[kk - 6]), null, G("M0 -5 Q.6 -.6 5 0 Q.6 .6 0 5 Q-.6 .6 -5 0 Q-.6 -.6 0 -5 Z")); g.Pop(); }), p.X * k, p.Y * k, fade); }
        }

        // ---- the lights: a rope of small weights that hang on each other ----
        const int Per = 7, Spans = 6; double[] rx, ry, ox, oy; double lit0;
        void Rope(double dt)
        {
            int n = Per * Spans + 1; double span = w / Spans, seg = span / Per * 1.018; if (rx == null) { rx = new double[n]; ry = new double[n]; ox = new double[n]; oy = new double[n]; for (int i = 0; i < n; i++) { rx[i] = ox[i] = i * w / (n - 1); ry[i] = oy[i] = -90 - 60 * Math.Sin(i * 1.7); } lit0 = t; }
            double wind = 34 * Math.Sin(t * .7) * Math.Sin(t * .23 + 1); double keep = Math.Pow(.25, dt); for (int i = 0; i < n; i++) { double vx = (rx[i] - ox[i]) * keep, vy = (ry[i] - oy[i]) * keep; ox[i] = rx[i]; oy[i] = ry[i]; double dx = rx[i] - hand.X, dy = ry[i] + 8 - hand.Y, d = Math.Sqrt(dx * dx + dy * dy), push = d < 46 && d > 1 ? (1 - d / 46) * 5200 : 0; rx[i] += vx + (wind * (.6 + .4 * Math.Sin(i * .9)) + (d > 1 ? dx / d * push : 0)) * dt * dt; ry[i] += vy + (900 + (d > 1 ? dy / d * push : 0)) * dt * dt; }
            for (int go = 0; go < 9; go++) { for (int i = 0; i + 1 < n; i++) { double dx = rx[i + 1] - rx[i], dy = ry[i + 1] - ry[i], d = Math.Max(.01, Math.Sqrt(dx * dx + dy * dy)), k = (d - seg) / d * .5; if (d < seg) continue; rx[i] += dx * k; ry[i] += dy * k; rx[i + 1] -= dx * k; ry[i + 1] -= dy * k; } for (int i = 0; i < n; i += Per) { rx[i] = i * w / (n - 1); ry[i] = Math.Min(1, -90 + (t - lit0) * 190); } }
        }
        // how bright bulb i is: four quiet ways that melt into each other
        internal static double Dance(int mode, int i, double t, int n) { switch (mode) { case 0: return .35 + .5 * Math.Pow(.5 + .5 * Math.Sin(t * 1.1 + i * 2.4), 2); case 1: return .25 + .65 * Math.Pow(.5 + .5 * Math.Sin(t * 1.3 - i * .34), 2); case 2: { double p = (t * 9) % (n + 30) - 15; return .3 + .65 * Math.Exp(-(i - p) * (i - p) / 26); } default: return .3 + .5 * (.5 + .5 * Math.Sin(t * .9 + (i % 2) * 3.14)); } }
        void Lights_(Flurry f, double px)
        {
            int n = rx.Length; Rect box; double round_; bool floats; if (!Notch.Shape(out box, out round_, out floats)) box = Rect.Empty; else { box.Offset(-Scr.L, -Scr.T); box.Inflate(9, 12); }   // the cord goes behind the notch
            for (int i = 0; i + 1 < n; i++) if (!box.Contains(rx[i], Math.Max(0, ry[i])) && !box.Contains(rx[i + 1], Math.Max(0, ry[i + 1]))) f.Line(rx[i] * px, ry[i] * px, rx[i + 1] * px, ry[i + 1] * px, unchecked((int)0xD0183020)); int bulbs = n - 1 - Spans, b = 0; double turn = t / 16, mix = Math.Max(0, (turn % 1 - .75) / .25); int mode = (int)turn % 4, then = (mode + 1) % 4; var heard = Media.Playing ? Beat.Now : null; double song = 0;   // while a song plays they dance to it: bass in the middle, high notes at the ends
            uint[] tones = { 0xFF4D4D, 0xFFC83D, 0x4DD07A, 0x4DA6FF, 0xFF7AC6 };
            for (int i = 1; i < n - 1; i++)
            {
                if (i % Per == 0) continue; if (heard != null) { double at = Math.Abs(b - bulbs / 2.0) / (bulbs / 2.0) * (heard.Length - 1); int lo = (int)at, hi = Math.Min(heard.Length - 1, lo + 1); song = .12 + 1.1 * (heard[lo] + (heard[hi] - heard[lo]) * (at - lo)); } double wake = Math.Max(0, Math.Min(1, (t - lit0 - .7 - b * .022) * 5)), v = (Dance(mode, b, t, bulbs) * (1 - mix) + Dance(then, b, t, bulbs) * mix) * wake; if (song > 0) v = Math.Min(1, song) * wake; int level = Math.Max(0, Math.Min(11, (int)(v * 11.9))), tone = b % 5; double lean = Math.Atan2(rx[i + 1] - rx[i - 1], 1) * 0 + (rx[i] - ox[i]) * 9; int tilt = Math.Max(-6, Math.Min(6, (int)Math.Round(lean))) + 6; b++;
                if (!box.Contains(rx[i], Math.Max(0, ry[i]))) f.Put(Of(-200000 - ((tone * 12 + level) * 13 + tilt), 25, px, g => { uint z = tones[tone]; double a = (level + .5) / 12; Color c = Color.FromRgb((byte)(z >> 16), (byte)(z >> 8), (byte)z), hot = Color.FromRgb((byte)(c.R + (255 - c.R) * a * .75), (byte)(c.G + (255 - c.G) * a * .75), (byte)(c.B + (255 - c.B) * a * .75)); g.PushTransform(new RotateTransform((tilt - 6) * 7)); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(130 * a), c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(0, 9), 17, 17); g.DrawRoundedRectangle(S(0xFF24402E), null, new Rect(-2.4, -1, 4.8, 5), 1, 1); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb((byte)(c.R * (.4 + .6 * a)), (byte)(c.G * (.4 + .6 * a)), (byte)(c.B * (.4 + .6 * a))), hot, 90), null, G("M-2.6 3.6 C-6 8 -4.4 14.6 0 17 C4.4 14.6 6 8 2.6 3.6 Z")); g.DrawEllipse(Mat.S(Color.FromArgb((byte)(70 + 150 * a), 255, 255, 255)), null, new Point(-1.5, 8), 1, 2); g.Pop(); }), rx[i] * px, ry[i] * px, 1);
            }
        }
    }
}
