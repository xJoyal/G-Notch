using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// What your hand can do in the other seasons: gather petals, leaves and hearts and toss them, catch fireflies in a jar, open an umbrella in the rain, let a paper lantern rise.
partial class Season
{
    internal partial class World
    {
        class Sky { public double X, Y, U, V, Age; } readonly List<Sky> sky = new List<Sky>(); bool held; double jar, marked;
        internal Point Some { get { var b = all.First(q => q.Y > 60 && q.Y < h - 200 && q.X > 60 && q.X < w - 500); return new Point(b.X, b.Y); } }   // where one of them is
        internal int Caught { get { return all.Count(b => b.Caught); } } internal int Aloft { get { return sky.Count; } }
        static bool Light(int kind) { return kind == 1 || kind == 4 || kind == 5; }   // things that lie down, and that a hand can throw

        void Hold(Point p)
        {
            if (Touch_(p)) return;
            held = true; hand = hand0 = p; hu = hv = 0; if (!Light(kind)) return;
            foreach (var s in shelves.Values) { double y = s.T.Y; if (Math.Abs(y - p.Y) > 60) continue; foreach (var l in s.On.Where(l => Math.Abs(s.T.L + l.X - p.X) < 150 && Seen(s.T, s.T.L + l.X)).ToList()) { s.On.Remove(l); all.Add(new Bit { X = s.T.L + l.X, Y = y - 4, S = l.S, A = l.A, K = l.K, P = r.NextDouble() * 6, W = (r.NextDouble() - .5) * 400, V = -60, Loose = true, Caught = true }); } }
            var one = kind == 5 ? all.Where(b => !b.Loose && Math.Abs(b.X - p.X) < 14 && Math.Abs(b.Y - p.Y) < 14).FirstOrDefault() : null; if (one == null) return;
            rings.Add(new Ring { X = one.X, Y = one.Y, Far = 40 }); for (int i = 0; i < 10; i++) { double a = i * .628; all.Add(new Bit { X = one.X, Y = one.Y, U = Math.Cos(a) * 260, V = Math.Sin(a) * 260, S = 3 + 2 * r.NextDouble(), K = r.Next(4), P = a, W = 200, Loose = true }); } all.Remove(one);
        }
        void Release()
        {
            if (!held) return; held = false; double v = Math.Sqrt(hu * hu + hv * hv), k = v > 1500 ? 1500 / v : 1;
            foreach (var b in all.Where(b => b.Caught)) { double a = r.NextDouble() * 6.283, f = 90 + 230 * r.NextDouble(); b.Caught = false; b.U = hu * k + Math.Cos(a) * f; b.V = hv * k + Math.Sin(a) * f - 80; }
            if (kind == 2 || kind == 6) { sky.Add(new Sky { X = hand.X, Y = hand.Y, U = hu * k * .4, V = hv * k * .4 }); if (sky.Count > 24) sky.RemoveAt(0); }
        }
        void Play2(double dt)
        {
            if (dt <= 0) return; SceneStep(dt); hu += ((hand.X - hand0.X) / dt - hu) * Math.Min(1, dt * 22); hv += ((hand.Y - hand0.Y) / dt - hv) * Math.Min(1, dt * 22); hand0 = hand; jar += ((held ? 1 : 0) - jar) * Math.Min(1, dt * 9);
            for (int i = rings.Count - 1; i >= 0; i--) if ((rings[i].Age += dt) > .5) rings.RemoveAt(i);
            if (kind == 3 || Light(kind)) foreach (var b in all)
            {
                double dx = hand.X - b.X, dy = hand.Y - (kind == 3 ? 4 : 0) - b.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)); if (held && (kind == 3 || d < 230)) b.Caught = true; else if (!b.Caught) { if (Light(kind)) b.V += (30 + b.S * 4.2 - b.V) * Math.Min(1, dt * 1.6); continue; }
                double part = b.P * 7.3 % 1, ring = kind == 3 ? 3 + 11 * part : 20 + 62 * part, round = kind == 3 ? 40 : 230 + 90 * part, pull = Math.Max(-900, Math.Min(900, (d - ring) * 7)), k = Math.Min(1, dt * 11); dx /= d; dy /= d; b.U += (dx * pull - dy * round + hu * .7 - b.U) * k; b.V += (dy * pull + dx * round + hv * .7 - b.V) * k;
            }
            foreach (var s in sky) { s.Age += dt; double up = kind == 2 ? -95 : -44; s.V += (up - s.V) * Math.Min(1, dt * 1.7); s.U += (Math.Sin(s.Age * 1.1 + s.X * .002) * (kind == 2 ? 70 : 14) - s.U) * Math.Min(1, dt * 1.7); s.X += s.U * dt; s.Y += s.V * dt; } sky.RemoveAll(s => s.Y < -90);
            if (kind == 2 && (held || sky.Count > 0)) for (int i = 0; i < all.Count; i++) { var b = all[i]; if (!(held && Dry(hand.X, hand.Y, b)) && !sky.Any(s => Dry(s.X, s.Y, b))) continue; if (r.Next(2) == 0) splashes.Add(new Bit { X = b.X, Y = b.Y, S = 3 }); all[i] = New(-14); }
            if (t < marked) return; marked = t + .1; var g = new List<Grab>(); bool falls = kind == 3 || Light(kind); SceneGrabs(g);
            if (falls) foreach (var b in all) g.Add(new Grab { R = new Rect(b.X - 12, b.Y - 12, 24, 24), Bare = true });
            foreach (var s in shelves.Values) { bool floor = s.T.H == IntPtr.Zero; if (s.T.Low) continue; if (falls) foreach (var l in s.On) { if (Seen(s.T, s.T.L + l.X)) g.Add(new Grab { R = new Rect(s.T.L + l.X - 12, s.T.Y - 15, 24, 15), Bare = floor }); } else foreach (var p in s.T.Seen) g.Add(new Grab { R = new Rect(p[0], s.T.Y - 24, p[1] - p[0], 24), Bare = true }); } grabs = g.ToArray();
        }
        // under the umbrella whose handle is at x, y
        static bool Dry(double x, double y, Bit b) { double dx = (b.X - x) / 62; return Math.Abs(dx) < 1 && b.Y > y - 62 - 40 * Math.Sqrt(1 - dx * dx) && b.Y < y - 30; }

        void Hands_(Flurry f, double k)
        {
            Scene_(f, k); Rings_(f, k); if (kind == 3 && jar > .03) f.Put(Of(-3000, 42, k, g => { var glass = new LinearGradientBrush(Color.FromArgb(0x50, 255, 255, 255), Color.FromArgb(0x14, 200, 230, 255), 0); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x60, 0xE9, 0xFF, 0x8A), Color.FromArgb(0, 0xE9, 0xFF, 0x8A)), null, new Point(0, 2), 40, 40); g.DrawRoundedRectangle(glass, P(0x90FFFFFF, 1.4), new Rect(-20, -20, 40, 48), 11, 11); g.DrawRoundedRectangle(S(0xFF9A7B4F), P(0x60FFFFFF, 1), new Rect(-15, -28, 30, 8), 2.5, 2.5); g.DrawLine(P(0xA0FFFFFF, 2.2), new Point(-14, -9), new Point(-14, 12)); }), hand.X * k, hand.Y * k, Math.Min(1, jar));
            if (kind != 2 && kind != 6) return; if (held) Aloft_(f, k, hand.X, hand.Y, hu, Math.Min(1, jar)); foreach (var s in sky) Aloft_(f, k, s.X, s.Y, s.U, Math.Min(1, (s.Y + 90) / 200));
        }
        void Aloft_(Flurry f, double k, double x, double y, double lean, double seen)
        {
            int tilt = Math.Max(-6, Math.Min(6, (int)Math.Round(lean * .03))) + 6; if (kind == 2) f.Put(Of(-4000 - tilt, 116, k, g =>
            {
                g.PushTransform(new RotateTransform((tilt - 6) * 4)); var a = Theme.Accent; g.DrawLine(P(0xFFDDE3EC, 2.4), new Point(0, -100), new Point(0, -4)); g.DrawGeometry(null, P(0xFF8A5A34, 4), G("M0 -10 L0 2 C0 11 12 11 12 2")); var dome = G("M-62 -62 C-60 -116 60 -116 62 -62 Q51 -72 41 -62 Q31 -72 20.6 -62 Q10 -72 0 -62 Q-10 -72 -20.6 -62 Q-31 -72 -41 -62 Q-51 -72 -62 -62 Z");
                g.DrawGeometry(new RadialGradientBrush(a, Color.FromRgb((byte)(a.R * .55), (byte)(a.G * .55), (byte)(a.B * .55))) { GradientOrigin = new Point(.35, .15), Center = new Point(.45, .3), RadiusX = .8, RadiusY = 1 }, P(0x50FFFFFF, 1), dome); g.DrawGeometry(null, P(0x40000000, 1), G("M0 -102 C-14 -96 -21 -78 -20.6 -62 M0 -102 C14 -96 21 -78 20.6 -62 M0 -102 C-32 -98 -42 -78 -41 -62 M0 -102 C32 -98 42 -78 41 -62")); g.Pop();
            }), x * k, y * k, seen);
            else f.Put(Of(-4100 - tilt, 74, k, g =>
            {
                g.PushTransform(new RotateTransform((tilt - 6) * 3)); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x78, 0xFF, 0xA0, 0x38), Color.FromArgb(0, 0xFF, 0xA0, 0x38)), null, new Point(0, 4), 72, 72); g.DrawGeometry(new LinearGradientBrush(Color.FromArgb(0xF0, 0xE8, 0x6A, 0x2C), Color.FromArgb(0xFA, 0xFF, 0xD9, 0x8A), 90), P(0x70FFE9C0, 1), G("M-15 24 L-23 -14 C-22 -34 22 -34 23 -14 L15 24 Z")); g.DrawGeometry(null, P(0x38A04010, 1), G("M-6 24 L-9 -28 M6 24 L9 -28")); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xFF, 0xFF, 0xFA, 0xDC), Color.FromArgb(0, 0xFF, 0xE0, 0x90)), null, new Point(0, 17), 13, 15); g.DrawLine(P(0xFF8A4A20, 2), new Point(-15, 24), new Point(15, 24)); g.Pop();
            }), x * k, y * k, seen * (.9 + .1 * Math.Sin(t * 7 + x)));
        }
    }
}
