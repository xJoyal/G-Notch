using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Christmas in the snow: Santa's sleigh that drops presents on your windows, a tree you decorate yourself, and icicles under the notch.
partial class Season
{
    public static void Santa() { if (open == null || open.kind != 0) { Osd.Show("\uE9C8", "Santa comes when it snows", -1); return; } open.world.Fetch(); }
    public static void Tree() { bool on = !World.TreeOn; Settings.Set("season.tree", on); if (on && (open == null || open.kind != 0)) Osd.Show("\uE9C8", "The tree stands in the snow season", -1); }
    static IEnumerable<Orders.Order> SayFestive(string q)
    {
        if (Regex.IsMatch(q, "^(santa|sleigh|ho ho ho|merry christmas|merry xmas)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F385, Text = "Send Santa over", Kind = "He drops a present on one of your windows", Act = Santa };
        if (Regex.IsMatch(q, "^(christmas |xmas )?tree$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F384, Text = World.TreeOn ? "Put the tree away" : "Christmas tree", Kind = "Click it to hang a ball, drag it to move it", Act = Tree }; if (World.TreeOn && Regex.IsMatch(q, "^(clear|bare) (the )?tree$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F384, Text = "Take the balls off the tree", Act = () => Settings.Set("tree.balls", "") };
    }

    internal partial class World
    {
        class Gift { public double X, Y, U, V, A, W, Age, Open; public bool Air = true; public IntPtr On; public double Dx; public int C; } readonly List<Gift> gifts = new List<Gift>(); double sleigh = double.NaN, high, dropAt; bool dropped; double santaAt = 40; double drip;
        internal static bool TreeOn { get { return Settings.Bool("season.tree", DateTime.Now.Month == 12 && DateTime.Now.Day >= 24 && DateTime.Now.Day <= 26); } } bool pulling, pulled; Point pressed; double treeX = double.NaN; string hung; readonly List<double[]> balls = new List<double[]>();
        internal int Presents { get { return gifts.Count; } } internal bool Coming { get { return !double.IsNaN(sleigh); } }
        internal void Fetch() { if (!double.IsNaN(sleigh)) return; sleigh = -430; high = 86 + 50 * r.NextDouble(); dropped = false; dropAt = w * (.2 + .6 * r.NextDouble()); var s = shelves.Values.Where(z => !z.T.Low && z.T.Y > 190).SelectMany(z => z.T.Seen.Where(p => p[1] - p[0] > 120)).OrderBy(z => r.Next()).FirstOrDefault(); if (s != null) dropAt = s[0] + 60 + (s[1] - s[0] - 120) * r.NextDouble(); }
        static bool Eve(DateTime d) { return d.Month == 12 && d.Day >= 24 && d.Day <= 26; }

        // everything at once, for a picture
        internal void Pose() { sleigh = 330; high = 190; treeX = 210; hung = Settings.Get("tree.balls", ""); balls.Clear(); balls.AddRange(new[] { new[] { -20.0, -50, 0 }, new[] { 14.0, -72, 1 }, new[] { 0.0, -104, 2 }, new[] { -9.0, -134, 3 }, new[] { 26.0, -40, 4 } }); gifts.Add(new Gift { X = 780, Y = 420, A = 24, C = 0 }); gifts.Add(new Gift { X = 860, Y = 420, C = 2, Open = .22 }); }
        void Feast(double dt)
        {
            if (double.IsNaN(sleigh)) { if (festive && t > santaAt && Eve(DateTime.Now)) Fetch(); }
            else { sleigh += 235 * dt; if (!dropped && sleigh + 34 > dropAt) { dropped = true; gifts.Add(new Gift { X = dropAt, Y = high + 40, U = 60, V = -60, W = 130, C = r.Next(4) }); } if (r.Next(3) == 0 && pieces.Count < 70) pieces.Add(new Piece { K = 6 + r.Next(4), S = 1, X = sleigh + 10, Y = Way(sleigh) + 26, U = -40 - 60 * r.NextDouble(), V = -20 + 50 * r.NextDouble(), W = 260, Age = .3 }); if (sleigh > w + 460) { sleigh = double.NaN; santaAt = t + 1500 + r.Next(900); } }
            foreach (var g in gifts.ToList())
            {
                g.Age += dt; if (g.Open > 0) { g.Open += dt; if (g.Open > 1.1) gifts.Remove(g); continue; } if (!g.Air) { Shelf_ on; if (!shelves.TryGetValue(g.On, out on) || !Seen(on.T, g.X)) { g.Air = true; g.V = -60; g.W = 60; } else { g.X = on.T.L + g.Dx; g.Y = Top(on, g.X) - 11; g.A += (0 - g.A) * Math.Min(1, dt * 9); if (g.Age > 900) gifts.Remove(g); continue; } }
                double y0 = g.Y + 11; g.V = Math.Min(330, g.V + 620 * dt); g.U *= Math.Pow(.4, dt); g.X += g.U * dt; g.Y += g.V * dt; g.A += g.W * dt; var s = g.V > 0 ? Under(g.X, y0 - 4, g.Y + 11, 5) : null; if (s != null) { g.Air = false; g.On = s.T.H; g.Dx = g.X - s.T.L; g.A = ((g.A % 360) + 540) % 360 - 180; Puff(g.X, g.Y + 11, 8, 80); } else if (g.Y > h + 60) gifts.Remove(g);
            }
            if ((drip -= dt) < 0) { drip = 4 + 7 * r.NextDouble(); Rect box; double c; bool f; if (Notch.Shape(out box, out c, out f)) all.Add(new Bit { X = box.X - Scr.L + box.Width * (.15 + .7 * r.NextDouble()), Y = box.Bottom - Scr.T + 12, S = 1.6, V = 40, Loose = true, Heavy = true }); }
            if (pulling) { if ((hand - pressed).Length > 7) pulled = true; if (pulled) { treeX = Math.Max(70, Math.Min(w - 70, treeX + (hand.X - pressed.X))); pressed = hand; } }
        }
        double Way(double x) { return high + 16 * Math.Sin(x / 150) - 22 * Math.Sin(Math.Max(0, Math.Min(1, x / w)) * Math.PI); }
        // a click on a present or on the tree; true when it was one
        bool Festival(Point p)
        {
            var g = gifts.FirstOrDefault(q => q.Open <= 0 && Math.Abs(q.X - p.X) < 20 && Math.Abs(q.Y - p.Y) < 20); if (g != null) { Unwrap(g); return true; }
            if (TreeOn && OnTree(p)) { pulling = true; pulled = false; pressed = p; return true; } return false;
        }
        void Unwrap(Gift g)
        {
            g.Open = .001; rings.Add(new Ring { X = g.X, Y = g.Y, Far = 90 }); for (int i = 0; i < 34; i++) pieces.Add(new Piece { K = 6 + r.Next(4), S = 1, X = g.X, Y = g.Y - 8, U = (r.NextDouble() - .5) * 520, V = -240 - 380 * r.NextDouble(), W = (r.NextDouble() - .5) * 900 });
            if (App.Shooting || App.UI == null) return; switch (r.Next(5)) { case 0: Osd.Show("\uE8C8", "Confetti for you", -1); Confetti.Throw(90); break; case 1: Osd.Show("\uE734", "A few stars, just for you", -1); EmojiRain.Start(0x2B50); break; case 2: Osd.Show("\uE753", "Fireworks!", -1); Fireworks.Start(9); break; case 3: Osd.Show("\uE9C8", "A plough, and the drive is clear", -1); Send(); break; default: Osd.Show("\uE76E", "A snowman. He wanted to meet you", -1); var q = new Toy { X = g.X, Y = g.Y - 60, Done = true, Air = true, V = -300 }; q.R.AddRange(new[] { 17, 12.4, 9.2 }); toys.Add(q); break; }
        }
        bool LetTree() { if (!pulling) return false; pulling = false; if (pulled) { Settings.Set("tree.x", Math.Round(treeX)); return true; } balls.Add(new[] { pressed.X - treeX, pressed.Y - h, r.Next(5) }); if (balls.Count > 40) balls.RemoveAt(0); Settings.Set("tree.balls", string.Join(";", balls.Select(b => string.Format(CultureInfo.InvariantCulture, "{0:0},{1:0},{2:0}", b[0], b[1], b[2])))); hung = Settings.Get("tree.balls", ""); rings.Add(new Ring { X = pressed.X, Y = pressed.Y, Far = 22 }); return true; }
        // half as wide as the tree is there, this far above the ground; under 0 where there is none
        internal static double TreeHalf(double up) { if (up < 18 || up > 178) return -1; double k = (178 - up) / 160, saw = (k * 3.4) % 1; return 6 + 50 * k - 11 * (1 - saw) * (k > .12 ? 1 : 0); }
        bool OnTree(Point p) { return Math.Abs(p.X - treeX) < TreeHalf(h - p.Y); }
        void Balls() { string s = Settings.Get("tree.balls", ""); if (double.IsNaN(treeX)) treeX = Settings.Num("tree.x", 150, 60, 4000); if (s == hung) return; hung = s; balls.Clear(); foreach (string b in s.Split(';')) { var v = b.Split(','); double x, y, c; if (v.Length == 3 && double.TryParse(v[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && double.TryParse(v[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && double.TryParse(v[2], NumberStyles.Float, CultureInfo.InvariantCulture, out c)) balls.Add(new[] { x, y, Math.Max(0, Math.Min(4, c)) }); } }
        void FestiveGrabs(List<Grab> g) { foreach (var q in gifts) if (q.Open <= 0) g.Add(new Grab { R = new Rect(q.X - 15, q.Y - 15, 30, 28) }); if (!TreeOn) return; Balls(); for (int up = 20; up < 176; up += 26) { double half = TreeHalf(up + 13); if (half > 0) g.Add(new Grab { R = new Rect(treeX - half, h - up - 26, 2 * half, 26), Bare = true }); } }

        // ---- drawing ----
        static readonly Color[] tones = { Color.FromRgb(0xE8, 0x3A, 0x48), Color.FromRgb(0xFF, 0xC8, 0x3D), Color.FromRgb(0x4D, 0xA6, 0xFF), Color.FromRgb(0xB9, 0x7A, 0xFF), Color.FromRgb(0x5B, 0xE0, 0x9A) };
        void Festive_(Flurry f, double k)
        {
            Rect box; double round_; bool floats; if (Notch.Shape(out box, out round_, out floats) && box.Width > 60) { int n = (int)(box.Width / 17); for (int i = 0; i < n; i++) { double z = Math.Sin(i * 12.9898) * 43758.5; z -= Math.Floor(z); int len = 6 + (int)(15 * z * (.55 + .45 * Math.Sin(i * 1.3) * Math.Sin(i * 1.3))); f.Put(Of(-600000 - len, 26, k, g => { g.DrawGeometry(new LinearGradientBrush(Color.FromArgb(0xE6, 0xF4, 0xFB, 0xFF), Color.FromArgb(0x90, 0xA8, 0xD4, 0xFF), 90), P(0x70FFFFFF, .6), G(string.Format(CultureInfo.InvariantCulture, "M-4 -3 L4 -3 Q1.6 {0} 0 {1} Q-1.8 {0} -4 -3 Z", len * .45, len))); g.DrawLine(P(0xA0FFFFFF, .8), new Point(-1.2, 0), new Point(-.4, len * .6)); }), (box.X - Scr.L + (i + .5) * box.Width / n) * k, (box.Bottom - Scr.T) * k, 1); } }
            if (TreeOn) Tree_(f, k); foreach (var g in gifts) Gift_(f, k, g); if (!double.IsNaN(sleigh)) Sleigh_(f, k);
        }
        void Tree_(Flurry f, double k)
        {
            Balls(); f.Put(Of(-610000, 100, k, g =>
            {
                g.PushTransform(new TranslateTransform(0, 96)); g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x8A, 0x5A, 0x36), Color.FromRgb(0x4E, 0x30, 0x1C), 0), null, new Rect(-7, -24, 14, 24), 2, 2);
                for (int i = 0; i < 4; i++) { double y = -20 - i * 38, half = 56 - i * 12.5, top = y - 58; var part = G(string.Format(CultureInfo.InvariantCulture, "M0 {0} Q{1} {2} {3} {4} Q{5} {6} 0 {4} Q-{5} {6} -{3} {4} Q-{1} {2} 0 {0} Z", top, half * .34, y - 16, half, y, half * .5, y + 9)); g.DrawGeometry(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0x3E, 0xA8, 0x6A), 0), new GradientStop(Color.FromRgb(0x1E, 0x74, 0x48), .55), new GradientStop(Color.FromRgb(0x0E, 0x48, 0x30), 1) }, 90), P(0x40B8FFD8, 1), part); g.DrawGeometry(null, P(0xE6F6FBFF, 3.4), G(string.Format(CultureInfo.InvariantCulture, "M-{0} {1} Q-{2} {3} -{4} {5} M{4} {5} Q{2} {3} {0} {1}", half * .92, y - 1, half * .5, y + 7, half * .16, y + 4))); }
                g.Pop();
            }), treeX * k, (h - 96) * k, 1);
            int glow = (int)((.5 + .5 * Math.Sin(t * 2.2)) * 5.9); f.Put(Of(-611000 - glow, 34, k, g => { double v = glow / 6.0; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(120 + 90 * v), 0xFF, 0xD8, 0x60), Color.FromArgb(0, 0xFF, 0xD8, 0x60)), null, new Point(), 32, 32); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xF3, 0xB0), Color.FromRgb(0xFF, 0xB7, 0x20), 90), null, G("M0 -12 L3.2 -4 L11.6 -3.8 L5 1.6 L7.4 9.8 L0 5 L-7.4 9.8 L-5 1.6 L-11.6 -3.8 L-3.2 -4 Z")); }), treeX * k, (h - 196) * k, 1);
            for (int i = 0; i < 18; i++) { double up = 30 + i * 8.0, half = TreeHalf(up) - 5; if (half < 2) continue; double x = Math.Sin(i * 1.25) * half, v = Dance(i % 4 == 0 ? 0 : 1, i, t, 18); int lv = Math.Max(0, Math.Min(7, (int)(v * 7.9))), c = i % 5; f.Put(Of(-612000 - c * 8 - lv, 13, k, g => { double u = (lv + .5) / 8; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(200 * u), tones[c].R, tones[c].G, tones[c].B), Color.FromArgb(0, tones[c].R, tones[c].G, tones[c].B)), null, new Point(), 11, 11); g.DrawEllipse(Mat.S(Color.FromArgb(230, (byte)(tones[c].R + (255 - tones[c].R) * u * .7), (byte)(tones[c].G + (255 - tones[c].G) * u * .7), (byte)(tones[c].B + (255 - tones[c].B) * u * .7))), null, new Point(), 2, 2); }), (treeX + x) * k, (h - up) * k, 1); }
            foreach (var b in balls) { int c = (int)b[2]; f.Put(Of(-613000 - c, 11, k, g => { g.DrawRectangle(S(0xFFE8C86A), null, new Rect(-1.6, -8.6, 3.2, 2.6)); g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Colors.White, 0), new GradientStop(tones[c], .38), new GradientStop(Color.FromRgb((byte)(tones[c].R * .45), (byte)(tones[c].G * .45), (byte)(tones[c].B * .45)), 1) }) { GradientOrigin = new Point(.32, .28) }, null, new Point(), 6.4, 6.4); }), (treeX + b[0]) * k, (h + b[1]) * k, 1); }
        }
        void Gift_(Flurry f, double k, Gift q)
        {
            int c = q.C, turn = (int)Math.Round(((q.A % 360) + 360) % 360 / 10) % 36; double pop = q.Open > 0 ? Math.Max(0, 1 - q.Open * 1.6) : 1; if (pop > 0) f.Put(Of(-620000 - c * 36 - turn, 22, k, g => { g.PushTransform(new RotateTransform(turn * 10)); g.DrawRoundedRectangle(new LinearGradientBrush(tones[c], Color.FromRgb((byte)(tones[c].R * .6), (byte)(tones[c].G * .6), (byte)(tones[c].B * .6)), 70), P(0x40FFFFFF, .8), new Rect(-12, -7, 24, 18), 2, 2); g.DrawRectangle(S(0xFFFFF4D6), null, new Rect(-2.4, -7, 4.8, 18)); g.Pop(); }), q.X * k, q.Y * k, pop);
            double up = q.Open * 210; f.Put(Of(-621000 - c * 36 - turn, 22, k, g => { g.PushTransform(new RotateTransform(turn * 10)); g.DrawRoundedRectangle(Mat.S(tones[c]), P(0x50FFFFFF, .8), new Rect(-13.4, -11, 26.8, 6), 1.6, 1.6); g.DrawRectangle(S(0xFFFFF4D6), null, new Rect(-2.4, -11, 4.8, 6)); g.DrawGeometry(S(0xFFFFF4D6), P(0x50C89A40, .7), G("M0 -11 C-3 -19 -11 -18 -8.6 -13.4 C-7.4 -11 -3 -10.6 0 -11 C3 -10.6 7.4 -11 8.6 -13.4 C11 -18 3 -19 0 -11 Z")); g.Pop(); }), (q.X + q.Open * 40) * k, (q.Y - up + 330 * q.Open * q.Open * .5) * k, q.Open > 0 ? Math.Max(0, 1 - q.Open) : 1);
        }
        void Sleigh_(Flurry f, double k)
        {
            for (int i = 3; i >= 0; i--) { double x = sleigh + 92 + i * 58; int run = (int)((t * 2.2 + i * .23) % 1 * 10); bool first = i == 3; f.Put(Of(-630000 - run * 2 - (first ? 1 : 0), 40, k, g => Deer(g, run / 10.0 * 6.2832, first)), x * k, (Way(x) + 5 * Math.Sin(t * 13 + i * 1.4)) * k, 1); f.Line((x - 30) * k, (Way(x - 30) + 2) * k, (x + 8) * k, (Way(x) + 1) * k, unchecked((int)0xC0E8C060)); }
            f.Line((sleigh + 34) * k, (Way(sleigh) + 8) * k, (sleigh + 70) * k, (Way(sleigh + 66) + 3) * k, unchecked((int)0xC0E8C060)); int wave = (int)((.5 + .5 * Math.Sin(t * 7)) * 5.9); f.Put(Of(-640000 - wave, 58, k, g => Sleigh__(g, wave / 5.0)), sleigh * k, (Way(sleigh) + 2) * k, 1);
        }
        static void Deer(DrawingContext g, double a, bool first)
        {
            var coat = new LinearGradientBrush(Color.FromRgb(0xB8, 0x80, 0x50), Color.FromRgb(0x7C, 0x4E, 0x2C), 90); foreach (double q in new[] { -11.0, -8, 9, 12 }) { double s = Math.Sin(a + q * .21 + (q > 0 ? 2.2 : 0)) * 9; g.DrawLine(P(0xFF6B4226, 2.6), new Point(q, 6), new Point(q + s * .55, 13)); g.DrawLine(P(0xFF5A361E, 2), new Point(q + s * .55, 13), new Point(q + s * 1.25, 20 - Math.Abs(s) * .25)); }
            g.DrawEllipse(coat, null, new Point(0, 2), 17, 7.6); g.DrawGeometry(coat, null, G("M9 0 L16 -13 L22 -11 L17 5 Z")); g.DrawEllipse(coat, null, new Point(21.5, -14), 7, 4.6); g.DrawEllipse(coat, null, new Point(14.6, -17), 3.4, 1.8); foreach (string s in new[] { "M17 -18 C15 -25 13 -27 9 -30 M15.6 -23 L19 -28 M13 -27 L13.6 -32", "M19 -18 C20 -25 22 -27 25 -31 M20.4 -24 L17 -28 M23 -28.4 L27.4 -28" }) g.DrawGeometry(null, P(0xFFD9B384, 1.7), G(s)); g.DrawEllipse(S(0xFF1A1410), null, new Point(22.6, -15.4), 1, 1); g.DrawEllipse(S(0xFFF4E8D8), null, new Point(-17, 0), 2.6, 2.2); g.DrawRoundedRectangle(S(0xFFD8343F), null, new Rect(-7, -5.8, 13, 7.6), 2, 2); g.DrawLine(P(0xFFF0C860, 1.6), new Point(11, -3), new Point(18, 1));
            if (first) g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xD0, 0xFF, 0x50, 0x40), Color.FromArgb(0, 0xFF, 0x50, 0x40)), null, new Point(28, -13), 11, 11); g.DrawEllipse(S(first ? 0xFFFF4B3A : 0xFF2A1A10), null, new Point(28, -13.4), first ? 2.5 : 1.7, first ? 2.5 : 1.6);
        }
        static void Sleigh__(DrawingContext g, double w)
        {
            g.DrawGeometry(null, P(0xFFF2C75C, 3), G("M-42 25 L30 25 C44 25 46 14 39 10")); foreach (double q in new[] { -26.0, 14 }) g.DrawLine(P(0xFFD9A93C, 2.4), new Point(q, 24), new Point(q + 2, 15)); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xA8, 0x74, 0x48), Color.FromRgb(0x68, 0x40, 0x24), 80), P(0x40FFFFFF, 1), G("M-40 2 C-46 -22 -30 -30 -20 -26 C-10 -30 -4 -14 -8 4 Z")); g.DrawGeometry(S(0xFF4DA6FF), null, G("M-34 -22 L-24 -30 L-19 -22 L-29 -15 Z")); g.DrawGeometry(S(0xFF5BE09A), null, G("M-18 -25 L-10 -27 L-8 -18 L-16 -16 Z"));
            g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xE0, 0x38, 0x46), Color.FromRgb(0xA8, 0x18, 0x2C), 90), null, G("M-7 6 C-8 -12 0 -18 8 -17 C17 -16 20 -6 19 6 Z")); g.DrawLine(P(0xFFE0E6F0, 3.4), new Point(-6, 1), new Point(18, 1)); double a = -34 - 26 * w; g.DrawLine(P(0xFFD03040, 5), new Point(12, -9), new Point(25, a * .5)); g.DrawEllipse(S(0xFFF7F7FA), null, new Point(25.6, a * .5 - 1), 3.2, 3.2);
            g.DrawEllipse(S(0xFFF2C6A6), null, new Point(8, -22), 6.6, 6.6); g.DrawGeometry(S(0xFFFAFBFF), null, G("M1 -22 C1 -10 8 -7 13 -11 C16 -14 15 -19 14 -21 C11 -18 5 -18 1 -22 Z")); g.DrawEllipse(S(0xFF2A2020), null, new Point(10.8, -23.4), 1, 1); g.DrawEllipse(S(0xFFE89080), null, new Point(14, -21), 1.7, 1.5); g.DrawGeometry(S(0xFFD8303E), null, G("M1 -26 C2 -38 8 -39 15 -27 Z")); g.DrawGeometry(S(0xFFD8303E), null, G("M4 -34 C-3 -38 -8 -34 -9 -29 L-6 -28 C-4 -31 0 -31 5 -30 Z")); g.DrawRoundedRectangle(S(0xFFF7F9FF), null, new Rect(0, -29, 16, 4.6), 2.2, 2.2); g.DrawEllipse(S(0xFFF7F9FF), null, new Point(-8.6, -28), 2.8, 2.8);
            g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xF0, 0x44, 0x4E), Color.FromRgb(0x8E, 0x10, 0x22), 90), P(0xFFF2C75C, 1.6), G("M-44 -6 C-46 8 -40 17 -28 17 L18 17 C32 17 38 6 36 -8 C35 -14 28 -14 27 -8 C26 0 20 4 10 4 L-20 4 C-32 4 -36 0 -38 -7 C-39 -11 -44 -11 -44 -6 Z")); g.DrawGeometry(null, P(0xB0FFE9B0, 1.4), G("M-30 10 C-20 14 -14 6 -6 10 C2 14 8 6 18 10"));
        }
    }
}

// Rockets from the bottom of the screen: spheres, rings, hearts, stars and willows. At midnight on New Year's Eve by themselves, counted in.
static class Fireworks
{
    class Rocket { public double X, Y, U, V, Up; public int Kind; public Color A, B; } class Star { public double X, Y, U, V, Age, Life, Size, Drag; public Color C; } class Flash { public double X, Y, Age; public Color C; } static bool on; static double left; static DispatcherTimer night; static int counted;
    public static void Start() { night = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; night.Tick += (s, e) => { var n = DateTime.Now; if (!Due(n)) { night.Interval = TimeSpan.FromSeconds(n.Month == 12 && n.Day == 31 && n.Hour == 23 && n.Minute >= 58 ? .5 : 45); return; } if (counted == n.Year) return; counted = n.Year; if (!Settings.Enabled || !Settings.Bool("fireworks.newyear", true) || Native.ForegroundIsFullscreen()) return; CountIn.Start(Math.Max(1, 60 - n.Second), () => { Start(60); Osd.Show("\uE753", "Happy New Year " + DateTime.Now.Year, -1); }); }; night.Start(); }
    internal static bool Due(DateTime n) { return n.Month == 12 && n.Day == 31 && n.Hour == 23 && n.Minute == 59 && n.Second >= 50; }
    // where star i of n of a burst flies to: 0 sphere, 1 ring, 2 heart, 3 star, 4 willow
    internal static Vector Aim(int kind, int i, int n, double z) { double a = i * 6.28318 / n; switch (kind) { case 1: return new Vector(Math.Cos(a), Math.Sin(a) * .42); case 2: return new Vector(.062 * 16 * Math.Pow(Math.Sin(a), 3), -.062 * (13 * Math.Cos(a) - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a))); case 3: { double k = a * 5 / 6.28318 % 1, d = 1 - .55 * (1 - Math.Abs(k * 2 - 1)); return new Vector(Math.Sin(a) * d, -Math.Cos(a) * d); } default: { double g = i * 2.39996, d = Math.Sqrt((i + .5) / n) * (.94 + .06 * z); return new Vector(Math.Cos(g) * d, Math.Sin(g) * d); } } }
    public static void Start(double seconds)
    {
        left = Math.Max(left, seconds); if (on || App.Shooting || !Motions.Any) return; Flurry f; try { f = new Flurry(Scr.Px); f.Show(); } catch (Exception e) { App.Log("fireworks: " + e.Message); return; }
        on = true; var r = new Random(); double k = Scr.K, was = 0, next = 0, W = Scr.W, H = Scr.H; var up = new List<Rocket>(); var stars = new List<Star>(); var light = new List<Flash>(); var made = new Dictionary<int, Flurry.Sprite>(); var clock = System.Diagnostics.Stopwatch.StartNew(); Color[] tones = { Color.FromRgb(0xFF, 0x5A, 0x5F), Color.FromRgb(0xFF, 0xC2, 0x3D), Color.FromRgb(0x4D, 0xC8, 0xFF), Color.FromRgb(0xB6, 0x7C, 0xFF), Color.FromRgb(0x5B, 0xF0, 0xA0), Color.FromRgb(0xFF, 0x7A, 0xC8), Color.FromRgb(0xFF, 0xF0, 0xC8) };
        Func<Color, double, Flurry.Sprite> spot = (c, size) => { int z = Math.Max(1, Math.Min(12, (int)(size * 2))), key = c.R << 20 ^ c.G << 12 ^ c.B << 4 ^ z; Flurry.Sprite s; if (!made.TryGetValue(key, out s)) made[key] = s = Flurry.Make(z * 1.7 + 1, k, g => { double q = z / 2.0; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(130, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(), q * 3.2, q * 3.2); g.DrawEllipse(Mat.S(Color.FromRgb((byte)((c.R + 510) / 3), (byte)((c.G + 510) / 3), (byte)((c.B + 510) / 3))), null, new Point(), q * .8, q * .8); }); return s; };
        Action<Rocket> burst = q => { int n = q.Kind == 4 ? 90 : q.Kind == 0 ? 110 : 60; double v = 210 + 130 * r.NextDouble(), tilt = (r.NextDouble() - .5) * .7, cs = Math.Cos(tilt), sn = Math.Sin(tilt); for (int i = 0; i < n; i++) { var a = Aim(q.Kind, i, n, r.NextDouble()); double z = v * (q.Kind == 0 || q.Kind == 4 ? .55 + .5 * a.Length : 1.05); stars.Add(new Star { X = q.X, Y = q.Y, U = (a.X * cs - a.Y * sn) * z, V = (a.X * sn + a.Y * cs) * z, Life = (q.Kind == 4 ? 2.3 : 1.35) + .5 * r.NextDouble(), Size = 1.6 + 1.5 * r.NextDouble(), Drag = q.Kind == 4 ? .10 : .20, C = q.Kind == 4 ? tones[1] : i % 3 == 0 ? q.B : q.A }); } light.Add(new Flash { X = q.X, Y = q.Y, C = q.A }); if (Settings.Bool("fireworks.sound", true)) TypeSound.Note(Bang(), .8 + .4 * r.NextDouble(), .16, q.X / W); };
        var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) }; t.Tick += (s, e) =>
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.05, now - was); was = now; left -= dt; if (left > 0 && now > next && up.Count < 5) { next = now + .28 + .65 * r.NextDouble(); double x = W * (.12 + .76 * r.NextDouble()); up.Add(new Rocket { X = x, Y = H + 6, U = (W / 2 - x) * .10 + (r.NextDouble() - .5) * 60, V = -(640 + 190 * r.NextDouble()), Up = H * (.16 + .30 * r.NextDouble()), Kind = new[] { 0, 0, 1, 2, 3, 4 }[r.Next(6)], A = tones[r.Next(tones.Length)], B = tones[r.Next(tones.Length)] }); }
            f.Seen = 1; f.Begin(); for (int i = light.Count - 1; i >= 0; i--) { var q = light[i]; q.Age += dt; if (q.Age > .45) { light.RemoveAt(i); continue; } var c = q.C; int key = -(c.R << 16 | c.G << 8 | c.B) - 1; Flurry.Sprite p; if (!made.TryGetValue(key, out p)) made[key] = p = Flurry.Make(150, k, g => g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(230, 255, 255, 255), 0), new GradientStop(Color.FromArgb(120, c.R, c.G, c.B), .12), new GradientStop(Color.FromArgb(40, c.R, c.G, c.B), .45), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) }), null, new Point(), 150, 150)); f.Put(p, q.X * k, q.Y * k, 1 - q.Age / .45); }
            for (int i = up.Count - 1; i >= 0; i--) { var q = up[i]; q.V += 210 * dt; q.X += q.U * dt; q.Y += q.V * dt; for (int j = 0; j < 2; j++) stars.Add(new Star { X = q.X, Y = q.Y + 4 * j, U = (r.NextDouble() - .5) * 34, V = 40 * r.NextDouble(), Life = .35 + .3 * r.NextDouble(), Size = 1.2, Drag = .1, C = tones[1] }); if (q.Y < q.Up || q.V > -60) { up.RemoveAt(i); burst(q); } }
            for (int i = stars.Count - 1; i >= 0; i--) { var q = stars[i]; q.Age += dt; if (q.Age > q.Life) { stars.RemoveAt(i); continue; } double slow = Math.Pow(q.Drag, dt); q.U *= slow; q.V = q.V * slow + 95 * dt; q.X += q.U * dt; q.Y += q.V * dt; double a = 1 - q.Age / q.Life; if (a < .4 && r.Next(3) == 0) a *= .3; f.Put(spot(q.C, q.Size * (.55 + .45 * a)), q.X * k, q.Y * k, Math.Min(1, a * 1.7)); if (Math.Abs(q.U) + Math.Abs(q.V) > 90) f.Put(spot(q.C, q.Size * .5), (q.X - q.U * .035) * k, (q.Y - q.V * .035) * k, a * .5); }
            f.End(); if (left <= 0 && up.Count + stars.Count + light.Count == 0) { t.Stop(); f.Dispose(); on = false; }
        }; t.Start();
    }
    static float[] bang; static float[] Bang() { if (bang != null) return bang; var r = new Random(7); int n = 44100; var b = new float[n]; double lo = 0; for (int i = 0; i < n; i++) { double x = i / 44100.0, z = r.NextDouble() * 2 - 1; lo += (z - lo) * (.03 + .25 * Math.Exp(-x * 26)); b[i] = (float)(lo * 2.2 * Math.Exp(-x * 5.5) + z * .10 * Math.Exp(-Math.Pow((x - .45) * 5, 2)) * (r.NextDouble() < .06 ? 1 : 0)); } return bang = b; }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(fireworks?|celebrate|party|happy new year|new year)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F386, Text = "Fireworks", Kind = "Over your screen, for twenty seconds", Act = () => Start(20) }; }
}
