using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// "pick pizza, burger or dosa": a wheel of fortune that decides. Which one it will be is drawn first, with real chance; the spin only shows it.
class LuckWheel : DropPanel
{
    internal const int Most = 24; readonly List<string> all; readonly TextBlock says = UI.Text("", 22, UI.White, FontWeights.SemiBold); readonly StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 2) }; Wheel wheel; readonly Grid room = new Grid(); int won = -1;
    public LuckWheel(IEnumerable<string> names) : base(420)
    {
        all = names.Select(n => n.Trim()).Where(n => n.Length > 0).Take(Most).ToList(); Title = "Wheel"; Body.Children.Add(Kit.Title("Let the wheel decide")); Body.Children.Add(room); says.HorizontalAlignment = HorizontalAlignment.Center; says.TextTrimming = TextTrimming.CharacterEllipsis; says.Margin = new Thickness(0, 12, 0, 0); Body.Children.Add(says); acts.MinHeight = 34; Body.Children.Add(acts);
        Focusable = true; Loaded += (s, e) => { Focus(); Spin(); }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Space) { e.Handled = true; if (!e.IsRepeat) Spin(); } }; Fresh();
    }
    void Fresh() { won = -1; room.Children.Clear(); wheel = new Wheel(all); wheel.MouseLeftButtonDown += (s, e) => Spin(); wheel.Rests = Rests; room.Children.Add(wheel); }
    void Spin() { if (all.Count < 2 || wheel.Turning) return; acts.Children.Clear(); says.Text = "\u2026"; won = Quick.Any(all.Count); wheel.To(won, .15 + .7 * Quick.Any(1000) / 1000.0); }
    void Rests()
    {
        says.Text = all[won]; if (Confetti.On && Motions.Full && IsLoaded) Confetti.Throw(60); acts.Children.Clear(); Action<string, Action> add = (t, a) => { var l = UI.Text(t, 12.5, UI.White, FontWeights.SemiBold); l.Margin = new Thickness(14, 7, 14, 8); var b = UI.Clickable(l, 15, a, null); b.Background = UI.Tile; b.Margin = new Thickness(4, 0, 4, 0); acts.Children.Add(b); };
        add("Again", Spin); if (all.Count > 2) add("Take it out, then again", () => { if (wheel.Turning || won < 0) return; all.RemoveAt(won); Fresh(); Spin(); });
    }
    internal void Try(double seconds) { won = 1; wheel.To(1, .5); wheel.At(seconds); if (!wheel.Turning) Rests(); }   // for a picture

    // how far the wheel has to turn so that this slice, at this part of it, stands under the hand at the top
    internal static double Angle(int slice, double part, int many, double from) { double a = -(slice + part) * 360.0 / many; return a + 360 * Math.Ceiling((from + 5 * 360 - a) / 360); }
    internal static int Under(double angle, int many) { double a = (-angle % 360 + 360) % 360; return (int)(a / (360.0 / many)) % many; }

    class Wheel : FrameworkElement
    {
        const double R = 158, D = 372, Long = 4.6; readonly int many; readonly DrawingGroup face = new DrawingGroup(); double from, to, angle, t = Long, flick, vf; readonly SpringRun run; public Action Rests; int peg; public bool Turning { get { return t < Long; } }
        static readonly int[] hues = { 0xF2645A, 0xF79A4B, 0xF4C64E, 0x6CC788, 0x47B5C6, 0x5C86EE, 0x9B70E6, 0xE46FA8 };
        public Wheel(List<string> names)
        {
            many = Math.Max(1, names.Count); Width = Height = D; Cursor = Cursors.Hand; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop();
            using (var g = face.Open()) for (int i = 0; i < names.Count; i++)
                {
                    double a = 360.0 / many; int h = hues[many % 8 == 1 && i == many - 1 ? 3 : i % 8]; var col = Color.FromRgb((byte)(h >> 16), (byte)(h >> 8), (byte)h); Func<double, Point> p = q => new Point(R * Math.Sin(q * Math.PI / 180), -R * Math.Cos(q * Math.PI / 180));
                    var f = new StreamGeometry(); using (var c = f.Open()) { c.BeginFigure(new Point(), true, true); c.LineTo(p(i * a), true, false); c.ArcTo(p((i + 1) * a - .01), new Size(R, R), 0, a > 180, SweepDirection.Clockwise, true, false); } f.Freeze(); g.DrawGeometry(new RadialGradientBrush(Mat.Mix(col, Colors.White, .22), Mat.Mix(col, Colors.Black, .24)) { Center = new Point(0, 0), GradientOrigin = new Point(0, 0), RadiusX = R, RadiusY = R, MappingMode = BrushMappingMode.Absolute }, new Pen(UI.B(0x59FFFFFF), 1), f);
                    var text = new FormattedText(names[i], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Text("", 12, UI.White, FontWeights.SemiBold).FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), many > 14 ? 11.5 : many > 8 ? 13.5 : 16, UI.B(0xF2101420)) { MaxTextWidth = R - 52, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Right };
                    g.PushTransform(new RotateTransform((i + .5) * a - 90)); g.DrawText(text, new Point(38, -text.Height / 2)); g.Pop();
                }
            face.Freeze();
        }
        public void To(int slice, double part) { from = angle % 360; to = Angle(slice, part, many, from); t = 0; if (Motions.Any) run.Go(); else { At(Long); if (Rests != null) Rests(); } }
        public void At(double seconds) { t = Math.Min(Long, seconds); double u = t / Long; angle = from + (to - from) * (1 - Math.Pow(1 - u, 3.4)); InvalidateVisual(); }
        bool Step(double dt)
        {
            bool was = Turning; if (was) At(t + dt); int now = (int)Math.Floor(angle / (360.0 / Math.Max(many, 8))); if (now != peg) { peg = now; vf -= Math.Min(260, 90 + 170 * t / Long); }   // each peg pushes the hand aside
            Notch.Step(ref flick, ref vf, 0, dt, 420, 16); flick = Math.Max(-26, Math.Min(10, flick)); InvalidateVisual(); if (was && !Turning && Rests != null) Rests(); return Turning || Math.Abs(flick) > .1 || Math.Abs(vf) > 1;
        }
        protected override void OnRender(DrawingContext g)
        {
            var c = new Point(D / 2, D / 2); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(90, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)), null, new Point(c.X, c.Y + 7), R + 27, R + 27); g.DrawEllipse(new LinearGradientBrush(Color.FromRgb(0x46, 0x50, 0x68), Color.FromRgb(0x17, 0x1C, 0x2A), 70), new Pen(UI.B(0x40FFFFFF), 1), c, R + 14, R + 14);
            g.PushTransform(new TranslateTransform(c.X, c.Y)); g.PushTransform(new RotateTransform(angle)); g.DrawDrawing(face); g.Pop();
            for (int i = 0; i < 24; i++) { double q = i * Math.PI / 12; bool lit = Turning ? (i + (int)(t * 9)) % 3 == 0 : i % 2 == 0; var p = new Point((R + 7) * Math.Sin(q), -(R + 7) * Math.Cos(q)); if (lit) g.DrawEllipse(UI.B(0x40FFE7A0), null, p, 5.5, 5.5); g.DrawEllipse(lit ? UI.B(0xFFFFF1C4) : UI.B(0x55FFE7A0), null, p, 2.5, 2.5); }
            g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) { Center = new Point(.36, .22), GradientOrigin = new Point(.36, .22), RadiusX = .5, RadiusY = .4 }, null, new Point(), R, R); g.DrawEllipse(new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xA9, 0xB4, 0xC8), 60), new Pen(UI.B(0x33000000), 1), new Point(), 17, 17);
            g.PushTransform(new TranslateTransform(0, -R - 14)); g.PushTransform(new RotateTransform(flick)); var hand = Geometry.Parse("M-10,-7 A10,10 0 0 1 10,-7 L0,25 Z"); g.DrawGeometry(Brushes.White, new Pen(UI.B(0x66000000), 1), hand); g.DrawEllipse(UI.B(0xFF2A3346), null, new Point(0, -6), 3.6, 3.6); g.Pop(); g.Pop(); g.Pop();
        }
    }
}
