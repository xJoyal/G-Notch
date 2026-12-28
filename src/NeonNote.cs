using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// A message arrives in neon: five animations, six pairs of colours, never the same one of either twice in a row. It plays for a second and a half, then the edge just glows: nothing is drawn again until the message goes.
class NeonNote : FrameworkElement
{
    const double M = 44, Long = 1.5; internal const int Kinds = 5;
    internal static readonly Color[][] Pairs = { P(0x00F0FF, 0xFF2BD6), P(0xFCEE0A, 0xFF003C), P(0xB14CFF, 0x39FF14), P(0xFF7A00, 0x00E5C8), P(0x4D7CFF, 0xFF4D8D), P(0x39FF14, 0x00B3FF) };
    static Color[] P(int a, int b) { Func<int, Color> c = v => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); return new[] { c(a), c(b) }; }
    public static bool On { get { return Settings.Bool("note.neon", true); } }
    static readonly Random rnd = new Random(); static int kind = -1, pair = -1;
    // another animation and other colours than last time
    internal static int Next(int was, int of) { int n = rnd.Next(was < 0 ? of : of - 1); return was >= 0 && n >= was ? n + 1 : n; }

    readonly Border pill; readonly TextBlock title; readonly FrameworkElement icon; readonly SpringRun run; double t = 9; bool floats, pale; int k, p;
    public NeonNote(Border pill, TextBlock title, FrameworkElement icon)
    {
        this.pill = pill; this.title = title; this.icon = icon; Take(); IsHitTestVisible = false; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Top; Opacity = 0;
        run = new SpringRun(dt => { t += Math.Min(.05, dt); InvalidateVisual(); return t < Long; }); pill.SizeChanged += (s, e) => { if (Opacity > 0) InvalidateVisual(); }; Unloaded += (s, e) => run.Stop();
    }
    public void Take() { k = Math.Max(0, kind); p = Math.Max(0, pair); }   // at once: cards of a burst are shown later, when the next ones have been drawn
    public static void Draw() { kind = Next(kind, Kinds); pair = Next(pair, Pairs.Length); }
    public void Play(bool floating, bool light) { floats = floating; pale = light; bool moves = Motions.Any && !Motions.Chosen; t = moves ? 0 : Long; InvalidateVisual(); if (moves) run.Go(); }
    internal void Pose(int kind_, int pair_, double at, bool floating, bool light) { k = kind_; p = pair_; t = at; floats = floating; pale = light; Opacity = 1; InvalidateVisual(); }   // for pictures
    protected override Size MeasureOverride(Size s) { return new Size(0, 0); }   // it only draws; the notch's own size stays what it is
    protected override void OnRender(DrawingContext g)
    {
        double w = pill.ActualWidth, h = pill.ActualHeight; if (w < 40 || h < 20) return; Point at; Rect box; Transform place;
        try { at = title.TransformToAncestor(pill).Transform(new Point(0, 0)); box = icon.TransformToAncestor(pill).TransformBounds(new Rect(icon.RenderSize)); place = pill.TransformToVisual(this) as Transform; } catch (InvalidOperationException) { return; }   // not on the screen yet
        g.PushTransform(place); Paint(g, w, h, Math.Min(h / 2, pill.CornerRadius.BottomLeft), floats, pale, t, k, Pairs[p], title.Text, at, title.FontSize, box); g.Pop();
    }

    static double Cl(double v) { return Math.Max(0, Math.Min(1, v)); } static double Out(double v) { v = 1 - Cl(v); return 1 - v * v * v; }
    static double R(double s) { double x = Math.Sin(s * 127.1 + 311.7) * 43758.5453; return x - Math.Floor(x); }
    static Color A(Color c, double a) { return Color.FromArgb((byte)(255 * Cl(a)), c.R, c.G, c.B); }
    static Brush S(Color c, double a) { var b = new SolidColorBrush(A(c, a)); b.Freeze(); return b; }
    static Pen Pe(Color c, double a, double w) { var q = new Pen(S(c, a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; q.Freeze(); return q; }
    // the notch's edge from the top middle (hanging: from the screen's edge) down one side to the bottom middle, 0 to 1
    static Point Edge(double w, double h, double r, bool floats, double u)
    {
        double top = floats ? w / 2 - r : 0, q = Math.PI / 2 * r, side = h - (floats ? 2 : 1) * r, low = w / 2 - r, all = top + (floats ? q : 0) + side + q + low, d = Cl(u) * all;
        if (floats) { if (d < top) return new Point(w / 2 - d, 0); d -= top; if (d < q) { double a = d / r; return new Point(r - Math.Sin(a) * r, r - Math.Cos(a) * r); } d -= q; if (d < side) return new Point(0, r + d); d -= side; }
        else { if (d < side) return new Point(0, d); d -= side; }
        if (d < q) { double a = d / r; return new Point(r - Math.Cos(a) * r, h - r + Math.Sin(a) * r); } return new Point(r + d - q, h);
    }
    static Geometry Run(double w, double h, double r, bool floats, double a, double b, bool right)
    {
        var s = new StreamGeometry(); using (var o = s.Open()) for (int i = 0; i <= 140; i++) { var e = Edge(w, h, r, floats, a + (b - a) * i / 140); if (right) e.X = w - e.X; if (i == 0) o.BeginFigure(e, false, false); else o.LineTo(e, true, true); } s.Freeze(); return s;
    }
    static void Glow(DrawingContext g, Geometry s, Color c, double a, double fat = 1) { if (a <= .01) return; g.DrawGeometry(null, Pe(c, a * .10, 15 * fat), s); g.DrawGeometry(null, Pe(c, a * .20, 8 * fat), s); g.DrawGeometry(null, Pe(c, a * .45, 4 * fat), s); g.DrawGeometry(null, Pe(c, a, 1.8), s); }

    internal static void Paint(DrawingContext g, double w, double h, double r, bool floats, bool pale, double t, int kind, Color[] c, string words, Point at, double size, Rect icon)
    {
        double k = Cl(t / Long), late = Cl((t - .15) / .35), end = 1 - Cl((t - 1.0) / .5); var inside = new RectangleGeometry(new Rect(0, floats ? 0 : -r, w, h + (floats ? 0 : r)), r, r); inside.Freeze(); var hot = pale ? c[0] : Colors.White;
        // the edge: one colour a side, they run in and stay
        double run = kind == 0 ? Out(t / .75) : kind == 4 ? 1 : Out(t / .4), rest = kind == 1 && t < .55 ? (R(Math.Floor(t * 26)) > .38 ? 1 : .15) : .62 + .38 * end;
        double off = kind == 1 && t < .55 ? (R(Math.Floor(t * 22) + 5) - .5) * 9 : 0; if (off != 0) g.PushTransform(new TranslateTransform(off, 0));
        Glow(g, Run(w, h, r, floats, 0, run, false), c[0], rest); Glow(g, Run(w, h, r, floats, 0, run, true), c[1], rest); if (off != 0) g.Pop();
        g.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, inside, new RectangleGeometry(icon, 8, 8)));   // the app's icon keeps its own colours
        g.DrawRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(A(c[0], .20 + .20 * end), 0), new GradientStop(A(c[0], 0), .30), new GradientStop(A(c[1], 0), .70), new GradientStop(A(c[1], .20 + .20 * end), 1) }, 0), null, new Rect(0, 0, w, h));
        if (end > 0) for (double y = (t * 14) % 4; y < h; y += 4) g.DrawRectangle(S(pale ? Colors.Black : c[0], .07 * end), null, new Rect(0, y, w, 1));   // scan lines
        if (kind == 0) Circuit(g, w, h, t, end, c); else if (kind == 1) Glitch(g, w, h, t, c); else if (kind == 2) Scan(g, w, h, t, c, hot); else if (kind == 3) Code(g, w, h, t, end, c);
        // the title in two colours that find each other
        double gap = kind == 1 ? .75 : .5; if (words.Length > 0 && t < gap) { double q = 1 - t / gap; var f = new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); for (int i = 0; i < 2; i++) { double d = (i == 0 ? -1 : 1) * (2 + 9 * q * (kind == 1 ? .4 + R(Math.Floor(t * 24) + i) : 1)) * q; g.DrawText(new FormattedText(words, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, f, size, S(c[i], .85 * q), 1.25), new Point(at.X + d, at.Y)); } }
        g.Pop();
        if (kind == 0 && run < 1) foreach (bool right in new[] { false, true }) { var e = Edge(w, h, r, floats, run); if (right) e.X = w - e.X; g.DrawEllipse(S(c[right ? 1 : 0], .35), null, e, 9, 9); g.DrawEllipse(S(hot, 1), null, e, 3, 3); }
        if (kind == 0 && t > .65 && t < 1.15) { double q = (t - .65) / .5; g.DrawEllipse(new RadialGradientBrush(A(hot, .9 * (1 - q)), A(c[0], 0)), null, new Point(w / 2, h), 30 + 130 * Out(q), 5 + 9 * (1 - q)); }   // where the two meet
        if (kind == 4) for (int i = 0; i < 3; i++) { double q = (t - i * .17) / .85; if (q <= 0 || q >= 1) continue; double d = 2 + 30 * Out(q); var s = new RectangleGeometry(new Rect(-d, floats ? -d : -r - d, w + 2 * d, h + 2 * d + (floats ? 0 : r)), r + d, r + d); g.PushClip(new RectangleGeometry(new Rect(-M, 0, w + 2 * M, h + M))); g.DrawGeometry(null, Pe(c[i % 2], .16 * (1 - q), 9), s); g.DrawGeometry(null, Pe(c[i % 2], .95 * (1 - q), 2.4 - 1.4 * q), s); g.Pop(); }
        // corner brackets snap on
        double b = 5 + 14 * (1 - Out(late)); if (late > 0) foreach (int x in new[] { -1, 1 }) { double X = x < 0 ? -b : w + b, Y = h + b; var pen = Pe(c[x < 0 ? 0 : 1], .9 * late * (.35 + .65 * end), 2); g.DrawLine(pen, new Point(X, Y), new Point(X - x * 13, Y)); g.DrawLine(pen, new Point(X, Y), new Point(X, Y - 11)); }
    }
    // traces that branch off the edge into the notch, with solder points
    static void Circuit(DrawingContext g, double w, double h, double t, double end, Color[] c)
    {
        for (int i = 0; i < 12; i++) { bool right = i % 2 == 1; double y = h * (.12 + .15 * (i / 2)), l = 26 + 70 * R(i + 3), q = Out((t - .1 - .045 * i) / .4), bend = (R(i + 9) - .5) * h * .3; if (q <= 0) continue; Func<double, double> X = v => right ? w - v : v; var col = c[right ? 1 : 0]; double a = .75 * end; if (a <= 0) return;
            var mid = new Point(X(l * .55 * Math.Min(1, q * 2)), y); g.DrawLine(Pe(col, a, 1.3), new Point(X(0), y), mid); if (q > .5) { double z = (q - .5) * 2; var to = new Point(X(l * (.55 + .45 * z)), y + bend * z); g.DrawLine(Pe(col, a, 1.3), mid, to); g.DrawEllipse(S(col, a * .35), null, to, 5, 5); g.DrawEllipse(S(col, a), null, to, 2, 2); } }
    }
    // slabs of colour that jump, twenty times a second
    static void Glitch(DrawingContext g, double w, double h, double t, Color[] c)
    {
        double a = 1 - Cl(t / .8); if (a <= 0) return; double f = Math.Floor(t * 20); for (int i = 0; i < 9; i++) { double s = f * 13 + i * 7; if (R(s) > .35 + .6 * a) continue; double l = w * (.06 + .34 * R(s + 1)), x = R(s + 2) * (w + l) - l, y = R(s + 3) * h, z = 2 + 9 * R(s + 4) * a; g.DrawRectangle(S(c[i % 2], .55 * a), null, new Rect(x, y, l, z)); g.DrawRectangle(S(c[(i + 1) % 2], .40 * a), null, new Rect(x + 6, y + 1.5, l, z)); }
    }
    // a wall of light goes across and lights a grid behind it
    static void Scan(DrawingContext g, double w, double h, double t, Color[] c, Color hot)
    {
        double q = Cl(t / .95), e = q < .5 ? 2 * q * q : 1 - 2 * (1 - q) * (1 - q), x = -20 + (w + 40) * e; for (double u = 6; u < w; u += 12) { double age = (x - u) / w; if (age < 0 || age > .55) continue; double a = .5 * (1 - age / .55) * (1 - Cl((t - .95) / .4)); var col = Mat.Mix(c[0], c[1], u / w); for (double y = 5; y < h; y += 9) g.DrawRectangle(S(col, a * (.35 + .65 * R(u + y * 3))), null, new Rect(u, y, 2.2, 2.2)); }
        if (q >= 1) return; var wall = new LinearGradientBrush(A(c[0], 0), A(c[1], .55), 0); g.DrawRectangle(wall, null, new Rect(Math.Max(0, x - 90), 0, Math.Max(0, Math.Min(90, x)), h)); g.DrawRectangle(S(hot, .95), null, new Rect(x, 0, 2.4, h));
    }
    static readonly Typeface mono = new Typeface("Consolas");
    // code falls behind the words
    static void Code(DrawingContext g, double w, double h, double t, double end, Color[] c)
    {
        const string Signs = "01<>/#$%&=+*AEF7X"; for (int i = 0; i * 11 < w; i++) { double speed = 60 + 90 * R(i + 2), y0 = -10 - 70 * R(i) + speed * t * 1.5; var col = Mat.Mix(c[0], c[1], i * 11 / w); for (int j = 0; j < 5; j++) { double y = y0 - j * 11; if (y < -11 || y > h) continue; g.DrawText(new FormattedText(Signs[(int)(R(i * 7 + j + Math.Floor(t * 12)) * Signs.Length)].ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, mono, 10.5, S(j == 0 ? Mat.Mix(col, Colors.White, .5) : col, end * (.62 - .11 * j)), 1.25), new Point(i * 11 + 2, y)); } }
    }

    // for looking at it: each animation at five moments, on a dark and on a light notch
    internal static void Film(string file)
    {
        double[] at = { .10, .28, .50, .85, 1.5 }; const double W = 470, H = 130, w = 330, h = 52; var v = new DrawingVisual(); using (var g = v.RenderOpen())
            for (int i = 0; i < Kinds + 1; i++) for (int j = 0; j < at.Length; j++)
            {
                bool pale = i == Kinds; g.PushTransform(new TranslateTransform(j * W, i * H)); g.DrawRectangle(S(Color.FromRgb(0x3C, 0x4F, 0x6B), 1), null, new Rect(0, 0, W - 4, H - 4)); g.PushTransform(new TranslateTransform((W - w) / 2, 0)); g.PushClip(new RectangleGeometry(new Rect(-60, 0, w + 120, H - 4)));
                g.DrawRoundedRectangle(S(pale ? Color.FromRgb(0xF4, 0xF4, 0xF6) : Color.FromRgb(0x14, 0x15, 0x1A), 1), null, new Rect(0, -20, w, h + 20), 20, 20); var ink = S(pale ? Colors.Black : Colors.White, 1); g.DrawRoundedRectangle(S(Color.FromRgb(0x25, 0xD3, 0x66), 1), null, new Rect(14, 11, 30, 30), 8, 8);
                Action<string, double, double, FontWeight> say = (s, y, z, f) => g.DrawText(new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, f, FontStretches.Normal), z, ink, 1.25), new Point(54, y)); say("Aurora", 8, 13, FontWeights.SemiBold); say("The train leaves at nine, see you there", 27, 12, FontWeights.Normal);
                Paint(g, w, h, 20, false, pale, at[j], pale ? 0 : i, Pairs[i], "Aurora", new Point(54, 8), 13, new Rect(14, 11, 30, 30)); g.Pop(); g.Pop(); g.Pop();
            }
        var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 200; i++) { var d = new DrawingVisual(); using (var g = d.RenderOpen()) Paint(g, w, h, 20, false, false, i % 75 / 50.0, i % Kinds, Pairs[0], "Aurora", new Point(54, 8), 13, new Rect(14, 11, 30, 30)); } File.WriteAllText(file + ".txt", (sw.Elapsed.TotalMilliseconds / 200).ToString("0.00") + " ms a picture");
        var b = new RenderTargetBitmap((int)(W * at.Length), (int)(H * (Kinds + 1)), 96, 96, PixelFormats.Pbgra32); b.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var o = File.Create(file)) e.Save(o);
    }
}
