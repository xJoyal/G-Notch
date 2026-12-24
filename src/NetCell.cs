using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// The connection as a small scene. Back online: the arcs of the Wi-Fi sign spring up one after another and send a wave out. Gone: they
// break off and tumble down, and a red cross writes itself. VPN: a shield draws itself and its lock snaps shut, or springs open.
class NetCell : OsdAct
{
    public enum Kind { On, Off, Vpn, NoVpn } const double Room = 46, Long = 1.7; readonly TextBlock words; readonly Sign sign; readonly TranslateTransform wt = new TranslateTransform();
    public NetCell(Kind kind, string says) { Height = 40; IsHitTestVisible = false; sign = new Sign(kind, () => words.Foreground) { Width = Room, Height = 40 }; words = UI.Text(says, 13, UI.White, FontWeights.SemiBold); words.MaxWidth = 320; words.VerticalAlignment = VerticalAlignment.Center; words.RenderTransform = wt; words.Margin = new Thickness(2, 0, 0, 1); Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { sign, words } }); }
    public override double Wide { get { words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Room + words.DesiredSize.Width + 30; } } public override double Tall { get { return 40; } }
    public override void Go() { sign.Begin(); } public override void Gather() { } internal void At(double t) { sign.At(t); }
    internal static void Tell(Kind k, string says) { Osd.Play(new NetCell(k, says), 2600); }

    class Sign : FrameworkElement
    {
        readonly Kind kind; readonly Func<Brush> ink; double t = 9; readonly SpringRun run; public Sign(Kind kind, Func<Brush> ink) { this.kind = kind; this.ink = ink; run = new SpringRun(dt => { t += dt; InvalidateVisual(); return t < Long; }); Unloaded += (s, e) => run.Stop(); }
        public void Begin() { if (!Motions.Full) return; t = 0; run.Go(); } public void At(double at) { t = at; InvalidateVisual(); }
        static double Sp(double u, double w, double z) { return u <= 0 ? 0 : GermuShow.Sp(u, w, z); } static double S(double a, double b, double x) { double u = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return u * u * (3 - 2 * u); }
        static Pen P(Brush b, double w) { return new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
        static Geometry Arc(double r) { double a = Math.PI / 4; var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(-r * Math.Sin(a), -r * Math.Cos(a)), false, false); o.ArcTo(new Point(r * Math.Sin(a), -r * Math.Cos(a)), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); } s.Freeze(); return s; }
        protected override void OnRender(DrawingContext g)
        {
            var white = ink() ?? UI.White; double u = Math.Min(t, Long); var c = kind == Kind.Off ? Color.FromRgb(0xFF, 0x5B, 0x52) : kind == Kind.NoVpn ? Color.FromRgb(0xFF, 0xB0, 0x40) : Color.FromRgb(0x3D, 0xE0, 0x80); var lit = Mat.S(c); Func<double, Brush> halo = a => Mat.S(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B));
            if (kind == Kind.On || kind == Kind.Off)
            {
                g.PushTransform(new TranslateTransform(Room / 2, 29)); bool on = kind == Kind.On; double dot = on ? Sp(u, 16, .45) : 1; g.DrawEllipse(on ? lit : white, null, new Point(), 2.4 * dot, 2.4 * dot);
                for (int i = 0; i < 3; i++)
                {
                    double r = 7 + i * 5.2; g.PushOpacity(.22); g.DrawGeometry(null, P(white, 2.5), Arc(r)); g.Pop(); if (on) { double k = Sp(u - .14 - i * .15, 14, .42); if (k <= .02) continue; double flash = Math.Exp(-Math.Max(0, u - .3 - i * .15) * 5); g.PushOpacity(Math.Min(1, k * 1.5)); g.PushTransform(new ScaleTransform(k, k)); g.DrawGeometry(null, P(halo(.18 + .4 * flash), 6.5), Arc(r)); g.DrawGeometry(null, P(lit, 2.5), Arc(r)); g.Pop(); g.Pop(); }
                    else { double f = u - .12 - (2 - i) * .1; double fall = Math.Max(0, f), o = 1 - S(.12, .55, fall); if (o <= 0) continue; double shake = f < 0 ? Math.Sin(u * 70) * .8 : 0; g.PushOpacity(o); g.PushTransform(new TranslateTransform(shake + (i - 1) * 22 * fall, 95 * fall * fall - 8 * fall)); g.PushTransform(new RotateTransform((i % 2 == 0 ? 1 : -1) * 110 * fall)); g.DrawGeometry(null, P(white, 2.5), Arc(r)); g.Pop(); g.Pop(); g.Pop(); }
                }
                if (on) { double w = (u - .62) / .8; if (w > 0 && w < 1) g.DrawGeometry(null, P(halo(.7 * (1 - w)), 2.2 * (1 - w) + .4), Arc(17.4 + 13 * w)); }
                else { double k = Sp(u - .62, 15, .5); if (k > .02) { g.PushTransform(new TranslateTransform(9.5, -2)); g.PushTransform(new ScaleTransform(k, k)); g.DrawEllipse(halo(.22), null, new Point(), 9, 9); g.DrawEllipse(lit, null, new Point(), 6.4, 6.4); var x = P(Brushes.White, 1.7); g.DrawLine(x, new Point(-2.2, -2.2), new Point(2.2, 2.2)); g.DrawLine(x, new Point(2.2, -2.2), new Point(-2.2, 2.2)); g.Pop(); g.Pop(); } } g.Pop(); return;
            }
            bool shut = kind == Kind.Vpn; double full = Sp(u, 11, .55); g.PushTransform(new TranslateTransform(Room / 2, 20)); g.PushTransform(new ScaleTransform(Math.Max(.01, full), Math.Max(.01, full))); var shield = Geometry.Parse("M0 -14 C4 -11 8 -10 12 -10 C12.500 1 9 9.500 0 14 C-9 9.500 -12.500 1 -12 -10 C-8 -10 -4 -11 0 -14 Z"); double snap = shut ? Sp(u - .5, 22, .42) : 1 - Math.Min(1.15, Sp(u - .45, 14, .4)), glow = shut ? .16 + .5 * Math.Exp(-Math.Max(0, u - .6) * 4) * (u > .6 ? 1 : 0) : .1;
            g.DrawGeometry(null, P(halo(glow), 7), shield); g.DrawGeometry(halo(.2), P(lit, 1.9), shield); g.PushTransform(new TranslateTransform(0, -3.4 * (1 - snap))); g.PushTransform(new RotateTransform(shut ? 0 : -24 * (1 - snap), 3.4, 0)); g.DrawGeometry(null, P(white, 1.8), Geometry.Parse("M-3.4 -.6 V-3 A3.4 3.4 0 0 1 3.4 -3 V-.6")); g.Pop(); g.Pop(); g.DrawRoundedRectangle(white, null, new Rect(-5, -1, 10, 7.6), 2, 2); g.DrawEllipse(lit, null, new Point(0, 2.4), 1.3, 1.3);
            double sw = (u - .7) / .6; if (shut && sw > 0 && sw < 1) { g.PushClip(shield); g.PushTransform(new RotateTransform(20)); g.DrawRectangle(UI.B(0x70FFFFFF), null, new Rect(-24 + 44 * sw, -24, 5, 48)); g.Pop(); g.Pop(); } g.Pop(); g.Pop();
        }
    }
    internal static Window Film() { var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6 }; foreach (var q in new[] { Tuple.Create(Kind.On, "Back online"), Tuple.Create(Kind.Off, "No connection"), Tuple.Create(Kind.Vpn, "VPN on"), Tuple.Create(Kind.NoVpn, "VPN off") }) foreach (double at in new[] { .1, .3, .5, .7, .95, 1.7 }) { var d = new NetCell(q.Item1, q.Item2); d.At(at); g.Children.Add(Polished.Pill(d, d.Wide, d.Tall)); } return new Window { Content = g }; }
}
