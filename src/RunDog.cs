using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// Germu from the side, the whole dog: legs with joints that gallop, a back that bends and stretches with every leap, ears and tongue in the wind.
// 0,0 is the ground under her hips, she looks to the right and is about 75 long and 56 high.
static class RunDog
{
    static readonly Color fur = C(0xE0A05A), pale = C(0xF8E2C4), back = C(0x4A3226), line = C(0x38231A), shade = C(0xB67A40); static Color C(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static readonly Brush furB = F(new LinearGradientBrush(C(0xEDB26C), C(0xD18F49), 90)), paleB = Mat.S(pale), backB = Mat.S(back), lineB = Mat.S(line), shadeB = Mat.S(shade), tongueB = Mat.S(C(0xFF7F92)), innerB = Mat.S(C(0x74533F)); static Brush F(Brush b) { b.Freeze(); return b; }
    static readonly Pen ink = P(line, 3.4), fine = P(line, 1.5); static Pen P(Color c, double w) { var p = new Pen(Mat.S(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static double S(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); } static double L(double a, double b, double k) { return a + (b - a) * k; } static Point L(Point a, Point b, double k) { return new Point(L(a.X, b.X, k), L(a.Y, b.Y, k)); }
    // where a paw is in the gallop, from its root: half the round it stands and is carried back, the other half it swings forward through the air
    internal static Point Paw(double q, double reach, double lift) { return new Point(Math.Cos(q) * reach, -Math.Max(0, -Math.Sin(q)) * lift); }
    // the joint of a leg between root and paw, always bent backwards; the paw comes no further than the leg is long
    internal static Point Joint(Point root, ref Point paw, double a, double b) { double dx = paw.X - root.X, dy = paw.Y - root.Y, d = Math.Sqrt(dx * dx + dy * dy), most = a + b - .4; if (d > most) { paw = new Point(root.X + dx / d * most, root.Y + dy / d * most); dx = paw.X - root.X; dy = paw.Y - root.Y; d = most; } d = Math.Max(d, Math.Abs(a - b) + .4); double along = (a * a - b * b + d * d) / (2 * d), out_ = Math.Sqrt(Math.Max(0, a * a - along * along)); return new Point(root.X + dx / d * along - dy / d * out_, root.Y + dy / d * along + dx / d * out_); }
    static Geometry G(Action<StreamGeometryContext> a) { var g = new StreamGeometry(); using (var c = g.Open()) a(c); g.Freeze(); return g; }
    // a limb that gets thinner: two strokes, first the ink round it
    static void Limb(DrawingContext d, Point a, Point j, Point b, double w0, double w1, Brush f, bool outline)
    {
        double o = outline ? 3 : 0; var g1 = G(c => { c.BeginFigure(a, false, false); c.LineTo(j, true, true); }); var g2 = G(c => { c.BeginFigure(j, false, false); c.LineTo(b, true, true); }); d.DrawGeometry(null, new Pen(f, w0 + o) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g1); d.DrawGeometry(null, new Pen(f, w1 + o) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g2);
    }

    // over Christmas she wears a red hat; its tip flies behind her
    internal static bool Hat(DateTime now) { return now.Month == 12 && now.Day >= 24 && now.Day <= 26; }
    static void Cap(DrawingContext d, double wind, double t)
    {
        double a = (200 + Math.Min(26, wind) - 14 + 5 * Math.Sin(t * 13)) * Math.PI / 180, x = 1 + 19 * Math.Cos(a), y = -15 + 19 * Math.Sin(a) * .55 - 3; var cap = G(c => { c.BeginFigure(new Point(-5, -11), true, true); c.QuadraticBezierTo(new Point(-4, -25), new Point(x, y), true, true); c.QuadraticBezierTo(new Point(6, -27), new Point(8, -9.5), true, true); });
        d.DrawGeometry(null, ink, cap); d.DrawGeometry(F(new LinearGradientBrush(C(0xF2473F), C(0xB9202A), 90)), null, cap); d.DrawEllipse(lineB, null, new Point(x, y), 4.6, 4.6); d.DrawEllipse(Brushes.White, null, new Point(x, y), 3.2, 3.2); d.DrawLine(P(line, 7.4), new Point(-5, -10.5), new Point(8, -9.4)); d.DrawLine(P(C(0xFFFFFF), 4.8), new Point(-5, -10.5), new Point(8, -9.4));
    }

    // run: the gallop's round in radians; air: 0 on the ground to 1 in a jump; v: up or down speed, -1 to 1; going: she runs; hurt: she bumped into something; joy: she got a bone; t: the clock
    public static void Draw(DrawingContext d, double run, double air, double v, bool going, bool hurt, bool joy, double t)
    {
        double go = going && !hurt ? 1 - air : 0, e = Math.Cos(run) * go + air * .9, bob = Math.Sin(run) * go, rest = going || air > 0 ? 0 : 1, breath = Math.Sin(t * 3.2) * .7 * (1 - go) * (1 - air);
        var hip = new Point(-1 - 3 * e, -28 - 2.6 * bob - breath * .4); var chest = new Point(33 + 3 * e, -30 + 2.8 * bob - breath); if (hurt) chest.Y += 2;
        Func<double, bool, Point> paw = (off, fore) => { var root = fore ? chest : hip; var p = Paw(run + off, fore ? 17 : 18, fore ? 13 : 12); var still = new Point(fore ? off > 3.3 ? 5 : 0 : off > .2 ? -3 : 2, 0); var jump = fore ? new Point(L(15, 19, S(-v)) - (off > 3.3 ? 4 : 0), L(-17, -5, S(-v))) : new Point(L(-17, -6, S(-v)) + (off > .2 ? 4 : 0), L(-5, -15, S(-v))); double k = go, x = still.X * (1 - k) + p.X * k, y = still.Y * (1 - k) + p.Y * k; return new Point(root.X + (fore ? 1 : -1) + L(x, jump.X, air), L(y, jump.Y, air) - 2.6); };
        Action<double, bool, Brush, Brush> leg = (off, fore, f, foot) =>
        {
            var root = fore ? new Point(chest.X - 1, chest.Y + 6) : new Point(hip.X - 1, hip.Y + 4); var end = paw(off, fore); double a = fore ? 12.5 : 14, b = fore ? 13.5 : 14.5; var j = Joint(root, ref end, a, b); Limb(d, root, j, end, fore ? 8.5 : 11, 6, lineB, true); d.DrawEllipse(lineB, null, new Point(end.X + 2, end.Y + .4), 6, 4.2); Limb(d, root, j, end, fore ? 8.5 : 11, 6, f, false); d.DrawEllipse(foot, null, new Point(end.X + 2, end.Y + .3), 4.5, 2.8);
        };
        leg(.55, false, shadeB, shadeB); leg(3.55, true, shadeB, shadeB);

        // tail: it streams behind her, waves as she runs and wags when she is glad or waits
        double wag = Math.Sin(t * (joy ? 26 : rest > 0 ? 11 : 15)) * (hurt ? 0 : joy ? 9 : rest > 0 ? 7 : 4); var t0 = new Point(hip.X - 9, hip.Y - 4); var t1 = new Point(t0.X - 9, t0.Y - (hurt ? -4 : 9 + 5 * rest)); var t2 = new Point(t0.X - 15 + 3 * rest - wag * .3, t0.Y - (hurt ? -13 : 15 + 7 * rest) + wag); Func<double, Point> tail = u => L(L(t0, t1, u), L(t1, t2, u), u);
        for (int i = 0; i <= 12; i++) { double u = i / 12.0, w = 4.6 - 1.6 * u; d.DrawEllipse(lineB, null, tail(u), w + 1.5, w + 1.5); } for (int i = 0; i <= 12; i++) { double u = i / 12.0, w = 4.6 - 1.6 * u; d.DrawEllipse(u > .72 ? paleB : backB, null, tail(u), w, w); }

        // the body in one line: rump, back, withers, neck, chest, belly and the narrow waist
        double arch = 5 * Math.Max(0, -e) - 2.2 * Math.Max(0, e); var neck = new Point(chest.X + 14, chest.Y - 15); Func<Geometry> trunk = () => G(c =>
        {
            c.BeginFigure(new Point(hip.X - 10, hip.Y + 1), true, true); c.BezierTo(new Point(hip.X - 10, hip.Y - 9), new Point(hip.X - 2, hip.Y - 11), new Point(hip.X + 7, hip.Y - 10 - arch * .5), true, true); c.BezierTo(new Point(hip.X + 15, hip.Y - 9 - arch), new Point(chest.X - 13, chest.Y - 9 - arch), new Point(chest.X - 1, chest.Y - 12), true, true); c.QuadraticBezierTo(new Point(chest.X + 6, chest.Y - 14), new Point(neck.X - 5, neck.Y - 5), true, true);
            c.LineTo(new Point(neck.X + 6, neck.Y + 4), true, true); c.QuadraticBezierTo(new Point(chest.X + 14, chest.Y - 4), new Point(chest.X + 12, chest.Y + 3), true, true); c.QuadraticBezierTo(new Point(chest.X + 7, chest.Y + 13), new Point(chest.X - 6, chest.Y + 12), true, true); c.BezierTo(new Point(chest.X - 14, chest.Y + 10), new Point(hip.X + 14, hip.Y + 6), new Point(hip.X + 7, hip.Y + 9), true, true); c.QuadraticBezierTo(new Point(hip.X - 9, hip.Y + 12), new Point(hip.X - 10, hip.Y + 1), true, true);
        });
        var body = trunk(); d.DrawGeometry(null, ink, body); d.DrawGeometry(furB, null, body); d.PushClip(body); d.DrawGeometry(backB, null, G(c => { c.BeginFigure(new Point(hip.X - 14, hip.Y - 3), true, true); c.BezierTo(new Point(hip.X + 4, hip.Y + 1), new Point(chest.X - 16, chest.Y + 2 - arch * .5), new Point(chest.X + 1, chest.Y - 6), true, true); c.LineTo(new Point(neck.X - 2, neck.Y), true, true); c.LineTo(new Point(neck.X - 4, neck.Y - 20), true, true); c.LineTo(new Point(hip.X - 14, hip.Y - 24), true, true); })); d.DrawEllipse(paleB, null, new Point(chest.X + 11, chest.Y + 5), 9, 11); d.Pop();
        leg(0, false, furB, paleB); leg(3.0, true, furB, paleB);

        // the head leads: it stays steadier than the body, as a dog's does
        var h = new Point(neck.X + 6, neck.Y - 9 - bob * 1.1); d.PushTransform(new TranslateTransform(h.X, h.Y)); d.PushTransform(new RotateTransform(hurt ? 14 : -v * air * 11 + Math.Sin(run + .6) * 3.5 * go + (joy ? -7 : 0)));
        double wind = hurt ? 34 : go * (24 + 9 * Math.Sin(run * 2)) + air * (26 - 20 * v) + rest * 2 * Math.Sin(t * 1.7);   // ears: they hang, and fly behind her in the wind
        Action<double, double, Brush, bool> ear = (x, y, f, near) => { d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new RotateTransform(Math.Max(4, Math.Min(96, wind * 2.1)))); var g = G(c => { c.BeginFigure(new Point(-4.6, -1.5), true, true); c.QuadraticBezierTo(new Point(-9.5, 11), new Point(-4, 18), true, true); c.QuadraticBezierTo(new Point(1.6, 21), new Point(4.4, 12), true, true); c.QuadraticBezierTo(new Point(6.6, 4), new Point(4.4, -1.5), true, true); }); d.DrawGeometry(null, ink, g); d.DrawGeometry(f, null, g); if (near) d.DrawGeometry(innerB, null, G(c => { c.BeginFigure(new Point(-2.6, 1), true, true); c.QuadraticBezierTo(new Point(-6.2, 10), new Point(-3, 15), true, true); c.QuadraticBezierTo(new Point(.4, 16), new Point(2, 10), true, true); c.QuadraticBezierTo(new Point(3.2, 4), new Point(2, 1), true, true); })); d.Pop(); d.Pop(); };
        ear(1.5, -8.5, shadeB, false); double pant = hurt ? 0 : go > .3 || air > .3 || joy ? 1 : .35 + .1 * Math.Sin(t * 6), flap = Math.Sin(run * 2 + 1) * 2.4 * go;
        // open mouth and tongue lie under the snout
        if (pant > .1) { var jaw = G(c => { c.BeginFigure(new Point(6, 4), true, true); c.QuadraticBezierTo(new Point(10, 6 + 5.5 * pant), new Point(17, 5 + 3.4 * pant), true, true); c.QuadraticBezierTo(new Point(18.5, 4 + 1.5 * pant), new Point(17, 3), true, true); }); d.DrawGeometry(null, ink, jaw); d.DrawGeometry(Mat.S(C(0x8A3A3E)), null, jaw); var tongue = G(c => { c.BeginFigure(new Point(9, 5.5), true, true); c.BezierTo(new Point(12, 7 + 5 * pant), new Point(10 - 3 * go, 12 * pant + 3 + flap), new Point(8 - 5 * go, 12.5 * pant + 2 + flap), true, true); c.BezierTo(new Point(4 - 3 * go, 10 * pant + 2 + flap * .6), new Point(5.5, 7), new Point(7, 5), true, true); }); d.DrawGeometry(null, fine, tongue); d.DrawGeometry(tongueB, null, tongue); }
        var skull = G(c => { c.BeginFigure(new Point(-11, 1), true, true); c.BezierTo(new Point(-12, -10), new Point(-3, -13), new Point(4, -10.5), true, true); c.BezierTo(new Point(8, -9), new Point(9, -5), new Point(13, -4), true, true); c.BezierTo(new Point(19, -3.4), new Point(23, -2.5), new Point(22.5, 1.5), true, true); c.BezierTo(new Point(22, 5), new Point(15, 5.6), new Point(9, 5.8), true, true); c.BezierTo(new Point(4, 10), new Point(-10, 11), new Point(-11, 1), true, true); });
        d.DrawGeometry(null, ink, skull); d.DrawGeometry(furB, null, skull); d.PushClip(skull); d.DrawEllipse(paleB, null, new Point(16, 4.5), 11, 6); d.DrawEllipse(paleB, null, new Point(3, 9), 8, 5); d.DrawEllipse(backB, null, new Point(-6, -12), 9, 6); d.Pop();
        if (Hat(DateTime.Now)) Cap(d, wind * .5 + (hurt ? 30 : 0), t);
        ear(-4.5, -7.5, backB, true); d.DrawEllipse(lineB, null, new Point(21.6, -1.6), 3.3, 2.7); d.DrawEllipse(UI.B(0xA0FFFFFF), null, new Point(20.8, -2.7), 1, .7);
        if (hurt) { foreach (int q in new[] { -1, 1 }) d.DrawLine(P(line, 1.9), new Point(3.6, -3 - 2.6 * q), new Point(8.4, -3 + 2.6 * q)); }
        else if (joy) d.DrawGeometry(null, P(line, 2), G(c => { c.BeginFigure(new Point(2.6, -2), false, false); c.QuadraticBezierTo(new Point(5.8, -6.5), new Point(9, -2.4), true, true); }));
        else { bool blink = t % 3.7 < .11; if (blink) d.DrawLine(P(line, 1.8), new Point(3, -2.6), new Point(8.4, -2.6)); else { d.DrawEllipse(lineB, null, new Point(5.6, -3), 2.7, 3.4); d.DrawEllipse(Brushes.White, null, new Point(6.500, -4.300), 1.1, 1.2); d.DrawEllipse(UI.B(0x90FFFFFF), null, new Point(4.8, -1.6), .6, .6); } d.DrawEllipse(paleB, null, new Point(5, -8.4), 2.3, 1.3); }
        d.DrawEllipse(UI.B(0x55FF7F6A), null, new Point(4, 3.2), 3.4, 2); d.Pop(); d.Pop();
        // collar with a tag that swings
        var n0 = new Point(neck.X - 7.5, neck.Y - 1); var n1 = new Point(neck.X + 5.5, neck.Y + 6.5); d.DrawLine(P(line, 6.4), n0, n1); d.DrawLine(P(C(0xE8473F), 4), n0, n1); var tag = new Point(n1.X + 1 + Math.Sin(run * 2) * 2 * go, n1.Y + 4.5); d.DrawEllipse(lineB, null, tag, 3.9, 3.9); d.DrawEllipse(Mat.S(C(0xFFD25A)), null, tag, 2.7, 2.7);
        if (hurt) for (int i = 0; i < 3; i++) { double a = t * 4 + i * 2.094; var p = new Point(h.X + 3 + 17 * Math.Cos(a), h.Y - 21 + 5 * Math.Sin(a)); d.DrawGeometry(Mat.S(C(0xFFE27A)), null, G(c => { for (int k = 0; k < 10; k++) { double b = k * Math.PI / 5 - Math.PI / 2, r = k % 2 == 0 ? 4.2 : 1.8; var q = new Point(p.X + r * Math.Cos(b), p.Y + r * Math.Sin(b)); if (k == 0) c.BeginFigure(q, true, true); else c.LineTo(q, true, true); } })); }
    }
    // the gallop and the poses side by side, for looking at them
    internal class Film : FrameworkElement
    {
        public Film() { Width = 1200; Height = 420; }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawRectangle(Mat.S(C(0x9CCBE8)), null, new Rect(0, 0, 1200, 420)); Action<int, int, Action> at = (x, y, a) => { g.PushTransform(new TranslateTransform(60 + x * 145, 120 + y * 135)); g.PushTransform(new ScaleTransform(1.35, 1.35)); g.DrawLine(P(C(0x5D8F4A), 2), new Point(-30, 1), new Point(72, 1)); a(); g.Pop(); g.Pop(); };
            for (int i = 0; i < 16; i++) { double q = i / 16.0 * 6.2832; at(i % 8, i / 8, () => Draw(g, q, 0, 0, true, false, false, 1 + q * .1)); } at(0, 2, () => Draw(g, 0, 0, 0, false, false, false, 1)); at(1, 2, () => { g.PushTransform(new TranslateTransform(0, -14)); Draw(g, 1, 1, 1, true, false, false, 1); g.Pop(); }); at(2, 2, () => { g.PushTransform(new TranslateTransform(0, -20)); Draw(g, 1, 1, 0, true, false, false, 1); g.Pop(); }); at(3, 2, () => { g.PushTransform(new TranslateTransform(0, -14)); Draw(g, 1, 1, -1, true, false, false, 1); g.Pop(); }); at(4, 2, () => Draw(g, 2, 0, 0, true, false, true, 1)); at(5, 2, () => Draw(g, 0, 0, 0, true, true, false, 1));
        }
    }
}
