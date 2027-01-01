using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// Four styles that are drawn alive, notch and dock:
//   Tide     a glass tank: the water stands as high as the battery, splashes when the notch opens and makes waves with the music
//   Origami  folded paper: the sides fold out one after the other, and a paper plane leaves with every message
//   Eclipse  a black moon with a burning edge that flares with the music; the bead on it is how far the song is
//   Ferro    liquid metal that grows spikes to the beat
// They move only while something happens, at 30 pictures a second at rest and 60 open, and then stand still: no work at all.
partial class NotchShape
{
    internal static bool Alive(string s) { return s == "theme" || s == "tide" || s == "origami" || s == "eclipse" || s == "ferro"; }
    const int Cols = 40; readonly double[] wat = new double[Cols], wv = new double[Cols], spike = new double[Cols], sv = new double[Cols]; readonly Random dice = new Random(7);
    double t, wait, energy, foldL = 1, foldR = 1, vL, vR, tip, vT, fly = 1, cell = .6; bool wide, plugged; SpringRun moves; int seed;
    public double Cell { set { if (Math.Abs(cell - value) < .004) return; cell = value; Stir(.25); } } public bool Plugged { set { if (plugged == value) return; plugged = value; Stir(.8); } }
    int passed; public void Pass() { int now = Environment.TickCount; if (now - passed < 1000) return; passed = now; InvalidateVisual(); }   // the bead goes on when nothing is to be heard
    public void Fly() { if (look != "origami" || !Motions.Any) return; fly = 0; Stir(.2); }
    internal void Pretend() { if (!Alive(look)) return; still = true; foldL = foldR = 1; level = .55; tip = 1; t = 2; if (moves != null) moves.Stop(); InvalidateVisual(); } bool still;   // for a picture
    public void Stir(double k)
    {
        if (!Alive(look) || still || look == "theme" && k == 0 && Wide(h) <= 0) return; energy = Math.Max(energy, k); if (!Motions.Any || global::Notch.Force != null) { InvalidateVisual(); return; } if (moves == null) { moves = new SpringRun(Move); Unloaded += (s, e) => moves.Stop(); } moves.Go();
    }
    void Grown(double dw, double dh)
    {
        bool now = h > 66; if (now != wide) { wide = now; if (now && look == "origami" && Motions.Any && global::Notch.Force == null) { foldL = .05; foldR = -.25; vL = vR = 0; tip = 0; } Stir(1); }
        if (look == "tide") { double push = Math.Max(-60, Math.Min(60, dw * .16 + dh * .2)); for (int i = 0; i < Cols; i++) wv[i] += push * (Math.Abs(i - Cols / 2.0) / Cols - .25) * 2; } if (look == "theme") Swung(dw, dh); if (Math.Abs(dw) + Math.Abs(dh) > 1) Stir(.6);
    }
    static void Pull(ref double x, ref double v, double goal, double k, double d, double dt) { v += ((goal - x) * k - v * d) * dt; x += v * dt; }
    bool Move(double dt)
    {
        if (look == "theme" && Wide(h) <= 0) { swing = vSwing = vTurn = energy = 0; InvalidateVisual(); return false; }   // closed, nothing hangs there: music must not redraw it
        wait += dt; if (wait < ((look == "theme" ? energy > .15 : wide) || fly < 1 ? .0155 : .032)) return true; dt = Math.Min(.05, wait); wait = 0; t += dt; energy *= Math.Exp(-dt * .9); if (fly < 1) fly = Math.Min(1, fly + dt / 1.5);
        if (level > lastLevel + .06) seed++; lastLevel += (level - lastLevel) * Math.Min(1, dt * 9);
        if (look == "tide") for (int go = 0; go < 2; go++)
        {
            if (level > .15 && dice.NextDouble() < .35) wv[dice.Next(Cols)] -= 2800 * level * dt; for (int i = 0; i < Cols; i++) { double l = wat[Math.Max(0, i - 1)], r = wat[Math.Min(Cols - 1, i + 1)]; wv[i] += ((l + r) / 2 - wat[i]) * 330 * dt - wat[i] * 9 * dt; wv[i] *= Math.Exp(-dt * 1.3); }
            for (int i = 0; i < Cols; i++) wat[i] = Math.Max(-15, Math.Min(15, wat[i] + wv[i] * dt));
        }
        if (look == "origami") { foldR = Math.Max(foldR, foldR < 0 ? foldR + dt * 2.4 : -1); Pull(ref foldL, ref vL, 1, 150, 15, dt); if (foldR >= 0) Pull(ref foldR, ref vR, 1, 150, 15, dt); Pull(ref tip, ref vT, wide && foldR > .8 ? 1 : 0, 200, 14, dt); }
        if (look == "ferro") for (int i = 0; i < Cols; i++) Pull(ref spike[i], ref sv[i], Want(i), 420, 17, dt);
        bool rest = look == "theme" && Swinging(dt); InvalidateVisual(); if (look == "theme") return rest || level > .02; return level > .02 || energy > .02 || fly < 1 || Math.Abs(tip - (wide ? 1 : 0)) > .01 && look == "origami" || foldL < .99 || foldR < .99;
    }
    double lastLevel; double Want(int i) { double n = Math.Abs(Math.Sin(i * 2.31 + seed * 1.27) * Math.Sin(i * .73 + seed * .41)); return .16 + (.25 + .75 * n) * Math.Min(1, level * 1.15 + energy * .5 * (wide ? 1 : .4)); }

    static Color C(uint c) { return Color.FromArgb(255, (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static Color Mix(Color a, Color b, double k) { k = Math.Max(0, Math.Min(1, k)); return Color.FromArgb(255, (byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    static Geometry Poly(params double[] p) { var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(new Point(p[0], p[1]), true, true); for (int i = 2; i < p.Length; i += 2) s.LineTo(new Point(p[i], p[i + 1]), true, false); } g.Freeze(); return g; }
    static LinearGradientBrush Down(Color a, Color b) { return new LinearGradientBrush(a, b, 90); }
    Color Base { get { var f = fill as SolidColorBrush; return f == null ? Colors.Black : Color.FromRgb(f.Color.R, f.Color.G, f.Color.B); } }
    Geometry Tank(double r, double ear) { return floats ? new RectangleGeometry(new Rect(M, .5, w, h), r, r) : Outline(M, w, h, r, ear, true); }
    void Living(DrawingContext c) { if (look == "theme") Themed(c); else if (look == "tide") Tide(c); else if (look == "origami") Origami(c); else if (look == "eclipse") Eclipse(c); else Ferro(c); }

    // ---- Tide ----
    internal static Color Sea(double cell, bool plugged) { return cell <= .15 && !plugged ? C(0xFF5A4E) : plugged ? C(0x1FB8A0) : C(0x2B86F0); }
    void Tide(DrawingContext c)
    {
        double r = Math.Min(h / 2, 26); var g = Tank(r, Math.Min(12, h * .3)); var sea = Sea(cell, plugged); double top = h * (.9 - .74 * cell), size = Math.Min(1, .28 + h / 190);
        c.DrawGeometry(new SolidColorBrush(A(Base, .87)), null, g); c.PushClip(g);
        for (int layer = 0; layer < 2; layer++)
        {
            var s = new StreamGeometry(); using (var q = s.Open()) { q.BeginFigure(new Point(M - 16, h + 1), true, true); var line = new List<Point>(); for (int i = 0; i < Cols; i++) { int k = layer == 0 ? Cols - 1 - i : i; line.Add(new Point(M - 16 + (w + 32) * i / (Cols - 1), top + layer * h * .045 + (wat[k] * (layer == 0 ? .7 : 1) + Math.Sin(i * .33 + t * (layer == 0 ? -1.6 : 2.1) + layer * 2) * 1.7) * size)); } q.PolyLineTo(line, true, true); q.LineTo(new Point(M + w + 16, h + 1), true, false); } s.Freeze();
            c.DrawGeometry(Down(A(Mix(sea, Colors.White, layer == 0 ? .25 : .08), layer == 0 ? .34 : light ? .42 : .62), A(Mix(sea, Colors.Black, light ? 0 : .5), layer == 0 ? .2 : light ? .5 : .72)), layer == 0 ? null : new Pen(new SolidColorBrush(A(Mix(sea, Colors.White, .7), .75)), 1.1), s);
        }
        if (energy > .05 || level > .05 || plugged) { var foam = new SolidColorBrush(A(Colors.White, .34)); for (int i = 0; i < 11; i++) { double k = (t * (.16 + i % 4 * .05) + i * .37) % 1, y = h - k * (h - top); c.DrawEllipse(null, new Pen(foam, .9), new Point(M + w * ((i * .291 + .06) % 1) + Math.Sin(t * 2 + i) * 3, y), (1 + i % 3) * size * 1.2, (1 + i % 3) * size * 1.2); } }
        c.DrawRectangle(Down(A(Colors.White, light ? .5 : .17), A(Colors.White, 0)), null, new Rect(0, 0, w + 2 * M, Math.Max(9, h * .32))); c.Pop();
        c.DrawGeometry(null, new Pen(Down(A(Mix(sea, Colors.White, .6), .2), A(Mix(sea, Colors.White, .6), .75)), 1.2), g);
        if (h > 66) c.DrawLine(new Pen(new SolidColorBrush(A(Colors.White, .38)), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(M + 6, 14), new Point(M + 6, h * .5));   // light on the glass
    }

    // ---- Origami ----
    void Origami(DrawingContext c)
    {
        var paper = Base; double cut = Math.Min(h * .4, 18), xl = M + w * .26, xr = M + w * .74; var crease = new Pen(new SolidColorBrush(A(light ? Colors.Black : Colors.White, .13)), 1); double y0 = floats ? .5 : 0;
        Color hi = Mix(paper, Colors.White, light ? .6 : .19), lo = Mix(paper, Colors.Black, light ? .08 : .3), back = Theme.Accent; if (Math.Abs(Skin.Light(back) - Skin.Light(paper)) < 45) back = light ? C(0x5B4B8A) : C(0xE9DFCB); if (tip > .02) { double d = 13 * tip; c.DrawGeometry(Down(Mix(back, Colors.Black, .25), back), null, Poly(M + w / 2 - 20, h - .5, M + w / 2 + 20, h - .5, M + w / 2, h + d)); }
        foreach (int side in new[] { -1, 1 })
        {
            double k = Math.Max(0, Math.Min(1.06, side < 0 ? foldL : foldR)), xi = side < 0 ? xl : xr, xo = xi + side * w * .26 * k, hf = h * (.62 + .38 * Math.Min(1, k)); if (k < .02) continue; double q = cut * Math.Min(1, k);
            var face = k < .55 ? Mix(back, Colors.Black, .45) : Mix(Mix(paper, Colors.Black, .5), side < 0 ? hi : lo, (k - .55) / .45); c.DrawGeometry(new LinearGradientBrush(Mix(face, Colors.Black, .1), Mix(face, Colors.White, light ? .1 : .05), side < 0 ? 0 : 180), crease, Poly(xi, y0, xo, y0, xo, hf - q, xo - side * q, hf, xi, h)); if (k < .6) continue;
            c.DrawGeometry(new SolidColorBrush(A(side < 0 ? Colors.Black : Colors.White, light ? .05 : side < 0 ? .16 : .05)), null, Poly(xi, y0, xo, hf - q, xo - side * q, hf, xi, h)); c.DrawLine(crease, new Point(xi, y0), new Point(xo, hf - q));
            c.DrawGeometry(new LinearGradientBrush(Mix(back, Colors.White, .25), Mix(back, Colors.Black, .2), 45), null, Poly(xo, hf - q, xo - side * q, hf, xo - side * q * .82, hf - q * .82));   // the corner folded over: the paper's coloured back
        }
        c.DrawGeometry(Down(Mix(paper, Colors.Black, light ? .02 : .12), Mix(paper, Colors.White, light ? .3 : .06)), crease, Poly(xl, y0, xr, y0, xr, h, xl, h)); double mid = M + w / 2; c.DrawGeometry(new SolidColorBrush(A(Colors.White, light ? .35 : .06)), null, Poly(xl, y0, mid, h, xl, h)); c.DrawGeometry(new SolidColorBrush(A(Colors.Black, light ? .035 : .13)), null, Poly(xr, y0, mid, h, xr, h));
        if (fly >= 1) return; double f = fly, px = mid + (w / 2 + 22) * f * f, py = h + 6 + 24 * Math.Sin(f * 2.6), o = Math.Min(1, (1 - f) * 4); c.PushOpacity(o); c.PushTransform(new RotateTransform(16 - 42 * f, px, py)); var wing = Mix(back, Colors.White, .75); c.DrawGeometry(new SolidColorBrush(wing), null, Poly(px + 13, py, px - 11, py - 7, px - 5, py)); c.DrawGeometry(new SolidColorBrush(Mix(back, Colors.White, .4)), null, Poly(px + 13, py, px - 5, py, px - 7, py + 7)); c.Pop(); c.Pop();
    }

    // ---- Eclipse ----
    // a point on the edge, 0 at the top left to 1 at the top right, and which way is out
    void Edge(double q, double r, out Point p, out Vector o)
    {
        double arc = Math.PI * r / 2, side = h - r, flat = w - 2 * r, d = q * (2 * side + 2 * arc + flat); if (d < side) { p = new Point(M, d); o = new Vector(-1, 0); return; } d -= side;
        if (d < arc) { double a = d / r; o = new Vector(-Math.Cos(a), Math.Sin(a)); p = new Point(M + r, h - r) + o * r; return; } d -= arc; if (d < flat) { p = new Point(M + r + d, h); o = new Vector(0, 1); return; } d -= flat;
        if (d < arc) { double a = d / r; o = new Vector(Math.Sin(a), Math.Cos(a)); p = new Point(M + w - r, h - r) + o * r; return; } d -= arc; p = new Point(M + w, side - d); o = new Vector(1, 0);
    }
    static readonly Color Gold = C(0xFFA63A), Flame = C(0xFF6A1F), Hot = C(0xFFF1D2);
    void Eclipse(DrawingContext c)
    {
        double r = Math.Min(h / 2, 28), power = .5 + .9 * level + .55 * energy; var g = floats ? new RectangleGeometry(new Rect(M, .5, w, h), r, r) : Outline(M, w, h, r, 0, false);
        for (int i = 7; i > 0; i--) c.DrawGeometry(null, new Pen(Down(A(Flame, .012 * power), A(Mix(Flame, Gold, 1 - i / 7.0), .075 * power)), 3 + i * 4.2), g);
        // fire: the same slow flames nine times, each a little shorter and hotter, so they fade out softly
        int n = (int)Math.Max(40, Math.Min(140, (2 * h + w) / 6)); double reach = (7 + 21 * Math.Min(1, h / 150)) * Math.Min(1.4, power); var at_ = new Point[n + 1]; var out0 = new Vector[n + 1]; var len = new double[n + 1];
        for (int i = 0; i <= n; i++) { Edge(i / (double)n, r, out at_[i], out out0[i]); double u = i * 6 / 46.0, a = .5 + .5 * Math.Sin(u * 1.7 + t * .7) * Math.Sin(u * .61 - t * .45), f = .5 + .5 * Math.Sin(u * 4.1 - t * 1.4); len[i] = reach * (.34 + .5 * a + .34 * f * a) * Math.Min(1, .1 + at_[i].Y / 18); }
        const int Deep = 9; for (int layer = Deep; layer > 0; layer--)
        {
            double k = layer / (double)Deep; var s = new StreamGeometry(); using (var q = s.Open()) { for (int i = 0; i <= n; i++) { var p = at_[i] + out0[i] * (len[i] * k * k + 2.5 * k); if (i == 0) q.BeginFigure(p, true, true); else q.LineTo(p, true, true); } for (int i = n; i >= 0; i--) q.LineTo(at_[i] - out0[i] * 2, true, true); } s.Freeze();
            c.DrawGeometry(new SolidColorBrush(A(k > .5 ? Mix(Gold, Flame, (k - .5) * 2) : Mix(Hot, Gold, k * 2), .075 + .16 * (1 - k))), null, s);
        }
        c.DrawGeometry(new SolidColorBrush(Base), null, g); c.PushClip(g); c.DrawRectangle(new RadialGradientBrush(A(Gold, .16 * power), A(Gold, 0)) { MappingMode = BrushMappingMode.Absolute, Center = new Point(M + w / 2, h + 14), GradientOrigin = new Point(M + w / 2, h + 14), RadiusX = w * .55, RadiusY = Math.Max(16, h * .45) }, null, new Rect(M, 0, w, h)); c.Pop();
        c.DrawGeometry(null, new Pen(Down(A(Gold, .35), Mix(Gold, Hot, .5 + .5 * level)), 1.6), g);
        if (!still && (!Media.HasSession || Media.Duration <= TimeSpan.Zero)) return; double done = still ? .62 : Math.Max(0, Math.Min(1, Media.LivePosition().TotalSeconds / Media.Duration.TotalSeconds)); Point at; Vector out_; Edge(.02 + .96 * done, r, out at, out out_); double z = 2.6 + 1.6 * level;
        c.DrawEllipse(new RadialGradientBrush(A(Hot, .75), A(Gold, 0)), null, at, z * 4, z * 4); c.DrawEllipse(new SolidColorBrush(Hot), null, at, z, z);
    }

    // ---- Ferro ----
    void Ferro(DrawingContext c)
    {
        double r = Math.Min(h / 2, 26), ear = floats ? 0 : Math.Min(16, h * .4), y = h - 1; int n = Math.Max(5, Math.Min(Cols, (int)((w - 2 * r) / 21))); if (still || moves == null || !Motions.Any || global::Notch.Force != null) for (int i = 0; i < n; i++) spike[i] = Want(i);
        double step = (w - 2 * r) / n, tall = Math.Min(30, 10 + h * .17); var body = new StreamGeometry(); using (var s = body.Open())
        {
            if (floats) { s.BeginFigure(new Point(M + r, .5), true, true); s.ArcTo(new Point(M, r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true); } else { s.BeginFigure(new Point(M - ear, 0), true, true); s.BezierTo(new Point(M - 2, 0), new Point(M, ear * .4), new Point(M, ear * 1.2), true, true); }
            s.LineTo(new Point(M, h - r), true, true); s.ArcTo(new Point(M + r, y), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true);
            s.LineTo(new Point(M + w - r, y), true, true);
            s.ArcTo(new Point(M + w, h - r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true); if (floats) { s.LineTo(new Point(M + w, r), true, true); s.ArcTo(new Point(M + w - r, .5), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true); } else { s.LineTo(new Point(M + w, ear * 1.2), true, true); s.BezierTo(new Point(M + w, ear * .4), new Point(M + w + 2, 0), new Point(M + w + ear, 0), true, true); }
        }
        body.Freeze(); var metal = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; Color hi = Mix(Base, light ? Colors.White : C(0x8E97A8), light ? .8 : .62), lo = Mix(Base, Colors.Black, light ? .2 : .35); double foot = Math.Max(.4, 1 - 34 / (h + tall)); metal.GradientStops.Add(new GradientStop(Mix(Base, hi, .3), 0)); metal.GradientStops.Add(new GradientStop(Base, .2)); metal.GradientStops.Add(new GradientStop(lo, foot - .12)); metal.GradientStops.Add(new GradientStop(Mix(Base, hi, .35), foot)); metal.GradientStops.Add(new GradientStop(lo, foot + (1 - foot) * .35)); metal.GradientStops.Add(new GradientStop(hi, 1));
        // the cones: chrome, lit from the left, wide at the foot so that they grow out of each other
        var chrome = new LinearGradientBrush { StartPoint = new Point(0, .5), EndPoint = new Point(1, .5) }; Color bright = light ? Colors.White : C(0xD5DCE8), dark = light ? C(0x7F8796) : C(0x07080B); foreach (var g in new[] { Tuple.Create(.12, dark), Tuple.Create(.34, bright), Tuple.Create(.47, Mix(dark, bright, .35)), Tuple.Create(.62, dark), Tuple.Create(.86, Mix(dark, bright, .4)), Tuple.Create(1.0, dark) }) chrome.GradientStops.Add(new GradientStop(g.Item2, g.Item1));
        for (int go = 0; go < 2; go++) for (int i = go; i < n; i += 2)
        {
            double x = M + r + (i - .22) * step, wd = step * 1.44, m = x + wd / 2, d = Math.Max(.1, spike[i]) * tall * Math.Pow(Math.Sin(Math.PI * (i + .5) / n), .5); var q = new StreamGeometry(); using (var s = q.Open()) { s.BeginFigure(new Point(x, y - 1), true, true); s.BezierTo(new Point(x + wd * .3, y + d * .03), new Point(m - wd * .13, y + d * .5), new Point(m - 1, y + d - 1), true, true); s.ArcTo(new Point(m + 1, y + d - 1), new Size(1.2, 1.2), 0, false, SweepDirection.Counterclockwise, true, true); s.BezierTo(new Point(m + wd * .13, y + d * .5), new Point(x + wd * .7, y + d * .03), new Point(x + wd, y - 1), true, true); } q.Freeze(); c.DrawGeometry(chrome, null, q);
        }
        c.DrawGeometry(metal, new Pen(Down(A(Colors.White, .03), A(light ? Colors.Black : C(0xDDE4F0), light ? .3 : .42)), 1), body);
        var gloss = new Pen(Down(A(Colors.White, .05), A(Colors.White, light ? .9 : .5)), h > 66 ? 2.2 : 1.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; var sheen = new StreamGeometry(); using (var q = sheen.Open()) { double i = h > 66 ? 6 : 4, a = Math.Max(2, r - i); q.BeginFigure(new Point(M + i, Math.Max(3, h - r - h * .3)), false, false); q.LineTo(new Point(M + i, h - r), true, false); q.ArcTo(new Point(M + i + a * .75, y - i - a * .06), new Size(a, a), 0, false, SweepDirection.Counterclockwise, true, false); } sheen.Freeze(); c.DrawGeometry(null, gloss, sheen);
    }

    internal static void Test(Action<string, bool> check)
    {
        var s = new NotchShape(); bool ok = true; foreach (string l in new[] { "tide", "origami", "eclipse", "ferro" }) foreach (bool f in new[] { false, true }) foreach (var z in new[] { new Size(130, 30), new Size(500, 160), new Size(24, 5) })
        {
            s.Look(l, UI.B(0xFF101014), f, f); s.Fit(z.Width, z.Height); s.Level = 1; for (int i = 0; i < 240; i++) s.Move(.016); ok &= s.wat.Concat(s.spike).Concat(new[] { s.foldL, s.foldR, s.tip }).All(x => !double.IsNaN(x) && Math.Abs(x) < 40); s.Measure(new Size(900, 400)); s.Arrange(new Rect(0, 0, 900, 400));
        }
        check("wild styles: they stay in shape, at every size", ok); s.Look("tide", UI.B(0xFF101014), false, false); s.Fit(300, 120); for (int i = 0; i < 20; i++) s.Level = 0; int steps = 0; s.energy = 1; while (s.Move(.033) && steps < 2000) steps++; check("wild styles: they come to rest by themselves", steps > 20 && steps < 400);
        s.wide = false; s.Fit(120, 30); for (int i = 0; i < 300; i++) s.Move(.033); s.Fit(420, 150); double high = 0; for (int i = 0; i < 40; i++) { s.Move(.02); high = Math.Max(high, s.wat.Max(x => Math.Abs(x))); } check("tide: opening makes a splash", high > 3); Point p; Vector o; s.Edge(0, 28, out p, out o); bool ends = p.X == s.M && p.Y == 0; s.Edge(1, 28, out p, out o); check("eclipse: the bead runs from end to end", ends && Math.Abs(p.X - s.M - 420) < .01 && Math.Abs(p.Y) < .01); s.moves = null;
        foreach (string l in new[] { "tide", "origami", "eclipse", "ferro" })
        {
            s.Look(l, UI.B(0xFF101014), false, false); s.Fit(540, 200); var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 120; i++) { s.t += .016; var v = new DrawingVisual(); using (var c = v.RenderOpen()) s.Living(c); } double ms = clock.Elapsed.TotalMilliseconds / 120; check("wild styles: " + l + " is drawn quickly (" + ms.ToString("0.00") + " ms)", ms < 4);
        }
        check("styles: every one has a name and words", global::Notch.Styles.Length == global::Notch.StyleNames.Length && global::Notch.Styles.Length == global::Notch.StyleSays.Length && global::Notch.StyleSays.Select((x, i) => x.StartsWith(global::Notch.StyleNames[i] + ":")).All(x => x));
    }
}

partial class DockGlass
{
    static Geometry Shape_(bool closed, IEnumerable<Point> p) { var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(p.First(), closed, closed); s.PolyLineTo(p.Skip(1).ToList(), true, true); } g.Freeze(); return g; }
    static Color To(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    void Wild(DrawingContext c, double w, double h, double a)
    {
        double top = Head, tall = h - Head, r = Math.Min(tall / 2, 20); var body = new Rect(0, top, w, tall); var plate = new RectangleGeometry(body, r, r); var at = ((SolidColorBrush)Solid_()).Color; Func<double, double> bell = px => Math.Exp(-Math.Pow((px - x) / 62, 2)) * a; Func<double, IEnumerable<double>> along = gap => Enumerable.Range(0, (int)(w / gap) + 2).Select(i => Math.Min(w, i * gap));
        if (Look == "theme")
        {
            var s = Costume.Now; if (s == null) return; Costume.Draw(c, s.Tray, new Rect(s.Tray.In[0], top + s.Tray.In[1], Math.Max(1, w - s.Tray.In[0] - s.Tray.In[2]), Math.Max(1, tall - s.Tray.In[1] - s.Tray.In[3])));
            double foot = top + (tall + Icon) / 2, q = s.SlotPic.PixelHeight / (double)s.SlotPic.PixelWidth; for (int i = 0; i < SpotX.Length; i++) { double b = Icon * SpotS[i] * s.Slot; c.DrawImage(s.SlotPic, new Rect(SpotX[i] - b / 2, foot - Icon * SpotS[i] / 2 - b * q / 2, b, b * q)); } return;
        }
        if (Look == "tide")
        {
            var sea = NotchShape.Sea(.6, false); c.DrawGeometry(new SolidColorBrush(Alpha(at, .87)), null, plate); c.PushClip(plate);
            for (int k = 0; k < 2; k++) { double y = top + tall * (.46 + .07 * k); c.DrawGeometry(new LinearGradientBrush(Alpha(sea, k == 0 ? .3 : .6), Alpha(To(sea, Colors.Black, pale ? 0 : .5), .7), 90), k == 0 ? null : new Pen(new SolidColorBrush(Alpha(To(sea, Colors.White, .7), .7)), 1), Shape_(true, along(8).Select(q => new Point(q, y + Math.Sin(q * .045 + k * 2) * 2.4 - bell(q) * tall * .26)).Concat(new[] { new Point(w, h), new Point(0, h) }))); }
            c.DrawRectangle(new LinearGradientBrush(Alpha(Colors.White, .2), Alpha(Colors.White, 0), 90), null, new Rect(0, top, w, tall * .4)); c.Pop(); c.DrawGeometry(null, new Pen(new LinearGradientBrush(Alpha(Colors.White, .3), Alpha(To(sea, Colors.White, .6), .7), 90), 1.1), plate); return;
        }
        if (Look == "origami")
        {
            double q = 14; var form = Shape_(true, new[] { new Point(q, top), new Point(w - q, top), new Point(w, top + q), new Point(w, h - q), new Point(w - q, h), new Point(q, h), new Point(0, h - q), new Point(0, top + q) }); c.DrawGeometry(new SolidColorBrush(at), null, form); c.PushClip(form); int n = Math.Max(4, (int)(w / 74)); double s = w / n;
            for (int i = 0; i < n; i++) { double m = (i + .5) * s, lit = bell(m); c.DrawGeometry(new SolidColorBrush(Alpha(i % 2 == 0 ? Colors.White : Colors.Black, (pale ? .05 : i % 2 == 0 ? .05 : .2) )), null, Shape_(true, new[] { new Point(i * s, i % 2 == 0 ? h : top), new Point(i * s + s, i % 2 == 0 ? h : top), new Point(m, i % 2 == 0 ? top : h) })); if (lit > .02) c.DrawGeometry(new SolidColorBrush(Alpha(light, .3 * lit)), null, Shape_(true, new[] { new Point(i * s, i % 2 == 0 ? h : top), new Point(i * s + s, i % 2 == 0 ? h : top), new Point(m, i % 2 == 0 ? top : h) })); }
            c.Pop(); c.DrawGeometry(null, new Pen(new SolidColorBrush(Alpha(pale ? Colors.Black : Colors.White, .16)), 1), form); foreach (double e in new[] { 0, w }) { double d = e == 0 ? 1 : -1; c.DrawGeometry(new SolidColorBrush(light), null, Shape_(true, new[] { new Point(e, h - q), new Point(e + d * q, h), new Point(e + d * q * .85, h - q * .85) })); } return;
        }
        if (Look == "eclipse")
        {
            var gold = Color.FromRgb(0xFF, 0xA6, 0x3A); var flame = Color.FromRgb(0xFF, 0x6A, 0x1F); for (int layer = 7; layer > 0; layer--) { double k = layer / 7.0; c.DrawGeometry(new SolidColorBrush(Alpha(To(gold, flame, k), .08 + .1 * (1 - k))), null, Shape_(true, along(7).Select(q => new Point(q, Math.Max(1, top + r - Math.Sqrt(Math.Max(0, r * r - Math.Pow(Math.Max(0, r - Math.Min(q, w - q)), 2))) - k * k * (6 + 4 * Math.Sin(q * .037) * Math.Sin(q * .013 + 1)) * (1 + 1.7 * bell(q)) * Math.Min(1, Math.Min(q, w - q) / 26)))).Concat(new[] { new Point(w, top + r), new Point(0, top + r) }))); }
             c.DrawGeometry(new SolidColorBrush(at), null, plate); c.PushClip(plate); c.DrawRectangle(Glow(x, top, 130, tall, Alpha(gold, .32 * a), Alpha(gold, 0)), null, body); c.Pop(); c.DrawGeometry(null, new Pen(new LinearGradientBrush(To(gold, Colors.White, .5), Alpha(gold, .3), 90), 1.4), plate); return;
        }
        // Ferro: the metal rises to the cursor in spikes
        double left = r, flat = w - 2 * r, step = 15; int count = Math.Max(3, (int)(flat / step)); step = flat / count; var metal = new StreamGeometry(); using (var g = metal.Open())
        {
            g.BeginFigure(new Point(0, top + r), true, true); g.ArcTo(new Point(r, top), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); for (int i = 0; i < count; i++) { double m = left + (i + .5) * step, d = Math.Min(top - 1, (2 + 1.5 * Math.Abs(Math.Sin(i * 2.3))) + 13 * bell(m)); g.QuadraticBezierTo(new Point(m - step * .1, top - d * .12), new Point(m, top - d), true, true); g.QuadraticBezierTo(new Point(m + step * .1, top - d * .12), new Point(left + (i + 1) * step, top), true, true); }
            g.ArcTo(new Point(w, top + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); g.LineTo(new Point(w, h - r), true, true); g.ArcTo(new Point(w - r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); g.LineTo(new Point(r, h), true, true); g.ArcTo(new Point(0, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true);
        }
        metal.Freeze(); var shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; shade.GradientStops.Add(new GradientStop(To(at, pale ? Colors.White : Color.FromRgb(0x8E, 0x97, 0xA8), pale ? .8 : .4), 0)); shade.GradientStops.Add(new GradientStop(at, .35)); shade.GradientStops.Add(new GradientStop(To(at, Colors.Black, pale ? .15 : .35), .7)); shade.GradientStops.Add(new GradientStop(at, 1)); c.DrawGeometry(shade, new Pen(new LinearGradientBrush(Alpha(pale ? Colors.Gray : Colors.White, .65), Alpha(Colors.White, .06), 90), 1), metal);
    }
}
