using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// The yellow plough that clears the snow at the bottom of the screen: a wedge of snow grows in front of its blade, the ground behind it is clean, and snowmen in its way are pushed along.
partial class Season
{
    // the scenes of the other seasons, side by side
    internal static void Pictures(string file)
    {
        var all = new DrawingVisual(); using (var g = all.RenderOpen()) for (int n = 1; n < 7; n++) { var u = new World(n, 1536, 864, 1, false); u.Tops(Edges(new List<Tuple<IntPtr, Rect>> { Tuple.Create(new IntPtr(1), new Rect(420, 420, 620, 300)) }, 1536, 864)); for (int i = 0; i < 480; i++) u.Step(.04, new Point(n == 3 ? 560 : 20, n == 3 ? 800 : 300)); if (n == 2) { u.Strike(700); u.Step(.01, new Point(20, 300)); } using (var f = new Flurry(new System.Drawing.Rectangle(0, 0, 1920, 1080))) { f.Begin(); u.Fall(f, 1.25); var b = System.Windows.Media.Imaging.BitmapSource.Create(1920, 1080, 96, 96, PixelFormats.Pbgra32, null, f.Page, 1920 * 4); var at = new Rect((n - 1) % 2 * 960, (n - 1) / 2 * 540, 956, 536); g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(26, 34, 66), Color.FromRgb(70, 84, 128), 90), null, at); g.DrawImage(b, at); } }
        var o = new System.Windows.Media.Imaging.RenderTargetBitmap(1920, 1620, 96, 96, PixelFormats.Pbgra32); o.Render(all); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(o)); using (var s = System.IO.File.Create(file)) e.Save(s);
    }
    // the snow, its lights, the plough and a large snowman, without a window: for looking at
    internal static void Picture(string file)
    {
        var u = new World(0, 1536, 864, 1, true); u.Tops(Edges(new List<Tuple<IntPtr, Rect>> { Tuple.Create(new IntPtr(1), new Rect(560, 610, 700, 400)) }, 1536, 864)); u.plan = 1e9; u.iceAt = new Rect(560, 0, 270, 40); var far = new Point(20, 300); for (int i = 0; i < 700; i++) u.Step(.04, far); foreach (var z in new[] { new[] { 700, 14.5 }, new[] { 960, 32.0 } }) { var q = new World.Toy { X = z[0], Y = 480, Done = true, Air = true }; q.R.AddRange(new[] { z[1], z[1] * .72, z[1] * .54 }); u.toys.Add(q); }
        u.Send(); for (int i = 0; i < 130; i++) u.Step(.04, far); { using (var f0 = new Flurry(new System.Drawing.Rectangle(0, 0, 400, 100))) u.Fall(f0, 1.25); for (int i = 0; i < 380; i++) u.Step(.04, far); } u.Pose(); using (var f = new Flurry(new System.Drawing.Rectangle(0, 0, 1920, 1080))) { f.Begin(); u.Fall(f, 1.25); var b = System.Windows.Media.Imaging.BitmapSource.Create(1920, 1080, 96, 96, PixelFormats.Pbgra32, null, f.Page, 1920 * 4); var v = new DrawingVisual(); using (var g = v.RenderOpen()) { g.DrawRectangle(Mat.S(Color.FromRgb(40, 48, 84)), null, new Rect(0, 0, 1920, 1080)); g.DrawImage(b, new Rect(0, 0, 1920, 1080)); } var o = new System.Windows.Media.Imaging.RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32); o.Render(v); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(o)); using (var s = System.IO.File.Create(file)) e.Save(s); }
    }
    // sent out now, over a fresh layer of snow
    public static void Plough() { if (open == null || open.kind != 0) { Osd.Show("\uE9CA", "The plough comes when it snows", -1); return; } open.world.Send(); }
    internal partial class World
    {
        internal class Truck { public double X, Load, Turn, Hum; public int Way; } internal Truck truck; internal double ploughAt = 75;
        Shelf_ Floor { get { Shelf_ s; return shelves.TryGetValue(IntPtr.Zero, out s) ? s : null; } }
        internal void Send() { var s = Floor; if (s == null || truck != null) return; for (int i = 0; i < s.Heap.Length; i++) s.Heap[i] = Math.Max(s.Heap[i], 5.5 + 1.4 * Math.Sin(i * .13) + .9 * Math.Sin(i * .41)); ploughAt = 0; }
        void Drive(double dt)
        {
            var s = Floor; if (s == null || dt <= 0) return;
            if (truck == null) { if (t < ploughAt) return; double deep = s.Heap.Average(); if (deep < 3.4) { ploughAt = t + 8; return; } truck = new Truck { Way = r.Next(2) == 0 ? 1 : -1 }; truck.X = truck.Way > 0 ? -70 : w + 70; }
            var c = truck; double pace = 82 - Math.Min(26, c.Load * .02), blade = c.X + c.Way * 31, go = pace * dt; c.X += c.Way * go; c.Turn += c.Way * go / 5.2 * 57.3; c.Hum += dt; double now = c.X + c.Way * 31;
            int a = (int)(Math.Min(blade, now) / Cell), b = (int)Math.Ceiling(Math.Max(blade, now) / Cell); for (int i = Math.Max(0, a); i <= b && i < s.Heap.Length; i++) { double take = Math.Max(0, s.Heap[i] - .8); s.Heap[i] -= take; c.Load += take; }
            if (r.Next(9) == 0 && now > 0 && now < w) all.Add(new Bit { X = now + c.Way * 8 * r.NextDouble(), Y = h - Wedge * (.4 + .5 * r.NextDouble()), U = c.Way * (30 + 60 * r.NextDouble()), V = -50 - 60 * r.NextDouble(), S = 1 + 1.4 * r.NextDouble(), P = r.NextDouble() * 6, Loose = true, Heavy = true });
            foreach (var q in toys) if (!q.Held && !q.Air && q.On == IntPtr.Zero) { double front = now + c.Way * (Wedge * .5 + q.Wide); if ((front - q.X) * c.Way > 0 && (q.X - c.X) * c.Way > 0) { q.Goal = q.Jump = double.NaN; double by = front - q.X; q.Dx += by; if (q.R.Count == 1) { q.A += by / q.R[0] * 57.3; q.W = 0; q.R[0] = Math.Min(25, q.R[0] + Math.Abs(by) * .01); } else q.W += c.Way * 40 * dt; } }
            toys.RemoveAll(q => q.On == IntPtr.Zero && !q.Held && !q.Air && (q.X < -30 || q.X > w + 30)); if (c.X < -130 || c.X > w + 130) { truck = null; ploughAt = t + 150 + r.Next(90); }
        }
        // how high the snow stands in front of the blade
        double Wedge { get { return truck == null ? 0 : Math.Min(46, 5 + Math.Sqrt(truck.Load) * 1.35); } }

        // the snow that lies, on windows and on the ground: columns, straight into the picture's memory
        void Ground(Flurry f, double k)
        {
            foreach (var s in shelves.Values) { var a = s.Heap; double x0 = s.T.L * k, step = 1 / (k * Cell); Func<int, double> high = x => { double at = Math.Max(0, (x - x0) * step); int i = Math.Min(a.Length - 1, (int)at), j = Math.Min(a.Length - 1, i + 1); return (a[i] + (a[j] - a[i]) * (at - (int)at)) * k; }; int foot = (int)Math.Round((s.T.Y + (s.T.H == IntPtr.Zero ? 0 : 1)) * k); foreach (var p in s.T.Seen) f.Columns((int)Math.Round(p[0] * k), (int)Math.Round(p[1] * k), foot, high); }
        }
        void Truck_(Flurry f, double k)
        {
            if (truck == null) return; var c = truck; int way = c.Way, tall = (int)Wedge, blink = c.Hum * 2.4 % 1 < .5 ? 1 : 0; double hop = .5 * Math.Sin(c.Hum * 21);
            f.Put(Of(-52000 - tall * 2 - (way > 0 ? 1 : 0), 62, k, g => { g.PushTransform(new ScaleTransform(way, 1)); g.DrawGeometry(new LinearGradientBrush(Colors.White, Color.FromRgb(206, 222, 244), 90), P(0x40FFFFFF, 1), G(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M-1 0 L1 {0} Q6 {1} 12 {2} Q26 {3} {4} 0 Z", -tall, -tall - 2, -tall * .72, -tall * .2, 16 + tall * .9))); g.Pop(); }), (c.X + way * 33) * k, h * k, 1);
            f.Put(Of(-51000 - blink * 2 - (way > 0 ? 1 : 0), 44, k, g =>
            {
                g.PushTransform(new ScaleTransform(way, 1)); var dark = S(0xFF2B2F38); if (blink == 1) g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xB0, 0xFF, 0x9A, 0x20), Color.FromArgb(0, 0xFF, 0x9A, 0x20)), null, new Point(-4, -34), 13, 13); g.DrawRoundedRectangle(S(blink == 1 ? 0xFFFFC04A : 0xFFE07A1A), null, new Rect(-7, -36, 6, 4), 1.6, 1.6);
                g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xD2, 0x3A), Color.FromRgb(0xF0, 0xA8, 0x12), 90), null, G("M-17 -13 L-14 -31 Q-13.6 -33 -11 -33 L4 -33 Q6.4 -33 7.4 -31 L13 -20 L13 -13 Z")); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xC8, 0xEA, 0xFF), Color.FromRgb(0x7F, 0xB8, 0xE6), 60), P(0x50303840, 1), G("M-10.6 -20 L-8.8 -29.6 L3.4 -29.6 L8.4 -20 Z"));
                g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0xFF, 0xCE, 0x2E), Color.FromRgb(0xE2, 0x98, 0x08), 90), null, new Rect(-22, -18, 44, 10), 3, 3); g.DrawRectangle(S(0x50FFFFFF), null, new Rect(-20, -17, 40, 1.4)); g.DrawRoundedRectangle(S(0xFFFFF3C0), null, new Rect(18.4, -16.4, 3.4, 3.6), 1, 1); g.DrawLine(P(0xFF5A606C, 2.6), new Point(20, -9), new Point(31, -8)); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xF4, 0x5B, 0x3C), Color.FromRgb(0xB8, 0x33, 0x1E), 90), P(0x40000000, .8), G("M30 -20 Q34.6 -9 32 0 L35.4 0 Q38 -10 33 -20 Z")); g.DrawRoundedRectangle(dark, null, new Rect(-23, -11, 46, 11), 5.5, 5.5); g.Pop();
            }), c.X * k, (h + hop * .4) * k, 1);
            int turn = (int)Math.Round((c.Turn % 72 + 72) % 72 / 9) % 8; for (int i = 0; i < 4; i++) f.Put(Of(-50000 - turn, 6, k, g => { g.DrawEllipse(S(0xFFB9C0CC), P(0xFF14161B, 1.2), new Point(), 4.4, 4.4); g.PushTransform(new RotateTransform(turn * 9)); for (int q = 0; q < 5; q++) { g.PushTransform(new RotateTransform(q * 72)); g.DrawLine(P(0xFF5A606C, 1.1), new Point(0, 0), new Point(0, -3.4)); g.Pop(); } g.Pop(); g.DrawEllipse(S(0xFF2B2F38), null, new Point(), 1.2, 1.2); }), (c.X - 16.5 + i * 11) * k, (h - 5.4) * k, 1);
        }
    }
}
