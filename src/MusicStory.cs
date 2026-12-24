using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Your month in music as a night ride: from dusk to sunrise past hills, poles and wires, with a chapter on the way for the minutes, the days,
// the artist and the songs. Click for the next chapter, on the left for the one before, Space holds, Esc leaves.
class MusicStory : Window
{
    readonly Ride ride; public MusicStory() : this(MyMusic.Now) { } static MusicStory open;
    internal MusicStory(MyMusic.Month m)
    {
        if (open != null) open.Close(); open = this; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Black; Title = "Your month in music"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; Content = ride = new Ride(m); ride.Leave += Close; Closed += (s, e) => { ride.Stop(); if (open == this) open = null; };
        KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Space) ride.Held = !ride.Held; else if (e.Key == Key.Right || e.Key == Key.Enter) ride.Turn(1); else if (e.Key == Key.Left) ride.Turn(-1); }; Loaded += (s, e) => { Activate(); ride.Start(); };
    }
    public static bool Enough(MyMusic.Month m) { return m.Total >= 60 && m.Songs.Count > 0; }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(music story|my music story|wrapped|music wrapped|month as a story)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F682, Text = "Your month in music, as a ride", Kind = "Music story", Act = Open }; }
    public static void Open() { var m = Enough(MyMusic.Now) ? MyMusic.Now : MyMusic.Before; if (Enough(m)) new MusicStory(m).Show(); else App.Open(new MusicPanel()); }
    internal static void Make(string dir, Action<Window, double, string> snap) { for (int i = 0; i < Ride.Chapters; i++) { var r = new Ride(MyMusic.Sample()) { Width = 1536, Height = 864 }; r.At(i, 3.6); snap(new Window { Content = r }, 1536, Path.Combine(dir, "story-" + i + ".png")); } }
}

class Ride : FrameworkElement
{
    public const int Chapters = 6; const double Long = 6.4, W0 = 1536, H0 = 864; readonly MyMusic.Month m; readonly SpringRun run; readonly string month; int at; double t, all, pass; public bool Held; public event Action Leave; Rect save, again; bool shooting; readonly List<MyMusic.Song> songs, artists;
    readonly double[][] stars; readonly Geometry[] hills; readonly Dictionary<string, FormattedText> words = new Dictionary<string, FormattedText>(); readonly Dictionary<string, List<Tuple<Geometry, double>>> letters = new Dictionary<string, List<Tuple<Geometry, double>>>();
    public Ride(MyMusic.Month m)
    {
        this.m = m; month = m.First.ToString("MMMM"); songs = m.Top; artists = m.Artists; run = new SpringRun(Step); var r = new Random(7); stars = Enumerable.Range(0, 150).Select(i => new[] { r.NextDouble() * W0, Math.Pow(r.NextDouble(), 1.4) * 560, .5 + 1.3 * r.NextDouble(), r.NextDouble() * 6.28 }).ToArray();
        hills = new[] { Hill(r, 470, 110, 9), Hill(r, 590, 70, 7), Hill(r, 690, 44, 12) }; Cursor = Cursors.Hand; MouseLeftButtonUp += (s, e) => { var p = e.GetPosition(this); double k = Math.Max(ActualWidth / W0, ActualHeight / H0); p = new Point((p.X - (ActualWidth - W0 * k) / 2) / k, (p.Y - (ActualHeight - H0 * k) / 2) / k); if (at == Chapters - 1 && save.Contains(p)) Save(); else if (at == Chapters - 1 && again.Contains(p)) { at = 0; t = 0; } else Turn(p.X < W0 * .25 ? -1 : 1); };
    }
    public void Start() { run.Go(); } public void Stop() { run.Stop(); } internal void At(int chapter, double seconds) { at = chapter; t = seconds; pass = chapter; all = chapter * Long + seconds; InvalidateVisual(); }
    public void Turn(int way) { if (at + way >= Chapters) { if (Leave != null) Leave(); return; } at = Math.Max(0, at + way); t = 0; }
    bool Step(double dt) { dt = Math.Min(.05, dt); all += dt; if (!Held) t += dt; pass += (at - pass) * Math.Min(1, dt * 1.5); if (t > Long && at < Chapters - 1) { at++; t = 0; } InvalidateVisual(); return true; }

    // one wide hill line that fits onto itself, so it can roll by for ever
    static Geometry Hill(Random r, double y, double high, int n)
    {
        var h = Enumerable.Range(0, n).Select(i => y - high * r.NextDouble()).ToArray(); double w = W0 / n; var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(0, H0 + 10), true, true); Func<int, Point> p = i => new Point(i * w, h[i % n]); o.LineTo(p(0), true, false); for (int i = 0; i < 2 * n; i++) { var a = p(i); var b = p(i + 1); o.BezierTo(new Point(a.X + w * .5, a.Y), new Point(b.X - w * .5, b.Y), b, true, true); } o.LineTo(new Point(2 * W0, H0 + 10), true, false); } s.Freeze(); return s;
    }
    static Color C(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    // sky high, middle and low, then the three hill lines, for each chapter: dusk, blue hour, night, deep night, before dawn, sunrise
    static readonly uint[][] hours = { new uint[] { 0x2B1B52, 0x8A3B78, 0xFF9A6B, 0x5A2E66, 0x3A1F50, 0x1C1030 }, new uint[] { 0x101B4A, 0x2F4C94, 0x9A86C8, 0x2C3C7A, 0x1B2656, 0x0D1330 }, new uint[] { 0x060A24, 0x131E52, 0x34508F, 0x18265A, 0x0F183E, 0x070B20 }, new uint[] { 0x07061F, 0x241A58, 0x5A3F9C, 0x251C58, 0x15113A, 0x0A081E }, new uint[] { 0x0C1638, 0x3B3F86, 0xC77FA6, 0x35356E, 0x20234E, 0x10122C }, new uint[] { 0x3A62B4, 0xF39AA0, 0xFFE0A0, 0x8C6A9C, 0x5B4A80, 0x2E2850 } };
    internal static Color Hour(double at, int part) { at = Math.Max(0, Math.Min(Chapters - 1, at)); int i = Math.Min(Chapters - 2, (int)at); return Mat.Mix(C(hours[i][part]), C(hours[i + 1][part]), at - i); }
    static double S(double a, double b, double x) { double u = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return u * u * (3 - 2 * u); }
    static Color A(Color c, double a) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); }

    protected override void OnRender(DrawingContext g)
    {
        double k = Math.Max(ActualWidth / W0, ActualHeight / H0); if (k <= 0) return; g.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight))); g.PushTransform(new TranslateTransform((ActualWidth - W0 * k) / 2, (ActualHeight - H0 * k) / 2)); g.PushTransform(new ScaleTransform(k, k)); Land(g);
        double show = 1 - S(Long - .5, Long, t) * (at < Chapters - 1 ? 1 : 0); g.PushOpacity(show); g.PushTransform(new TranslateTransform(-46 * (1 - show), 0)); switch (at) { case 0: First(g); break; case 1: Minutes(g); break; case 2: Days(g); break; case 3: Artist(g); break; case 4: Songs(g); break; default: Last(g); break; } g.Pop(); g.Pop();
        if (!shooting) for (int i = 0; i < Chapters; i++) { double w = (W0 - 160 - 10 * (Chapters - 1)) / Chapters, x = 80 + i * (w + 10); g.DrawRoundedRectangle(UI.B(0x44FFFFFF), null, new Rect(x, 34, w, 4), 2, 2); double part = i < at ? 1 : i > at ? 0 : Math.Min(1, t / Long); if (part > 0) g.DrawRoundedRectangle(Brushes.White, null, new Rect(x, 34, Math.Max(4, w * part), 4), 2, 2); } g.Pop(); g.Pop(); g.Pop();
    }

    // ---- the land outside ----
    void Land(DrawingContext g)
    {
        g.DrawRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Hour(pass, 0), 0), new GradientStop(Hour(pass, 1), .42), new GradientStop(Hour(pass, 2), .72) }, 90), null, new Rect(0, 0, W0, H0)); double night = Math.Max(.12, 1 - Math.Abs(pass - 2.5) / 2.3);
        foreach (var s in stars) { double a = night * (.45 + .55 * Math.Sin(all * 1.7 + s[3])); if (a > .04) g.DrawEllipse(Mat.S(A(Colors.White, a)), null, new Point(s[0], s[1]), s[2], s[2]); }
        double shoot = all % 7.5 / .9; if (night > .4 && shoot < 1) { double sx = 1180 - 520 * shoot, sy = 90 + 210 * shoot, q = Math.Sin(shoot * Math.PI); g.DrawLine(new Pen(new LinearGradientBrush(A(Colors.White, .9 * q), A(Colors.White, 0), new Point(0, 1), new Point(1, 0)), 2.4), new Point(sx, sy), new Point(sx + 130, sy - 52)); }
        // the moon goes over, the sun comes up at the end
        double go = (pass - .2) / 4.2; if (go > -.2 && go < 1.2) { var c = Moon(pass); double a = Math.Min(1, 1.2 - Math.Abs(go - .5) * 1.5); if (a > 0) { Glow(g, c, 250, C(0xBFD4FF), .34 * a); g.DrawEllipse(Mat.S(A(C(0xF6F3E6), a)), null, c, 44, 44); g.DrawEllipse(Mat.S(A(C(0xD9D6CE), .5 * a)), null, new Point(c.X - 13, c.Y - 9), 10, 9); g.DrawEllipse(Mat.S(A(C(0xD9D6CE), .4 * a)), null, new Point(c.X + 15, c.Y + 13), 7, 6); } }
        double up = S(4.1, 5, pass); if (up > 0) { var c = new Point(1060, 640 - 170 * up); g.PushTransform(new RotateTransform(all * 3, c.X, c.Y)); for (int i = 0; i < 14; i++) { double a = i * Math.PI / 7; var ray = new StreamGeometry(); using (var o = ray.Open()) { o.BeginFigure(c, true, true); o.PolyLineTo(new[] { new Point(c.X + 1500 * Math.Cos(a - .055), c.Y + 1500 * Math.Sin(a - .055)), new Point(c.X + 1500 * Math.Cos(a + .055), c.Y + 1500 * Math.Sin(a + .055)) }, true, true); } g.DrawGeometry(new RadialGradientBrush(A(C(0xFFF3C8), .30 * up), A(C(0xFFF3C8), 0)) { MappingMode = BrushMappingMode.Absolute, Center = c, GradientOrigin = c, RadiusX = 900, RadiusY = 900 }, null, ray); } g.Pop(); Glow(g, c, 420, C(0xFFE6A6), .75 * up); g.DrawEllipse(Mat.S(A(C(0xFFF8DC), up)), null, c, 78, 78); }
        double[] pace = { 9, 34, 96 }; for (int i = 0; i < 3; i++) { double x = -(all * pace[i] % W0); if (i == 2) Poles(g, 0); g.PushTransform(new TranslateTransform(x, 0)); var top = Hour(pass, 3 + i); g.DrawGeometry(new LinearGradientBrush(Mat.Mix(top, Hour(pass, 2), .16), top, 90), null, hills[i]); g.Pop(); if (i < 2) g.DrawRectangle(new LinearGradientBrush(A(Hour(pass, 2), 0), A(Hour(pass, 2), .20), 90), null, new Rect(0, 470 + i * 100, W0, 170)); }
        // lit windows of small houses on the middle hills
        for (int i = 0; i < 9; i++) { double x = ((i * 211 + 60) - all * 96) % (W0 + 200); if (x < -100) x += W0 + 200; double y = 742 + 26 * Math.Sin(i * 2.4); g.DrawRectangle(Mat.S(A(C(0xFFD27A), .85 * Math.Max(.2, night))), null, new Rect(x, y, 5, 6)); g.DrawRectangle(Mat.S(A(C(0xFFD27A), .6 * Math.Max(.2, night))), null, new Rect(x + 10, y, 5, 6)); }
        g.DrawRectangle(new LinearGradientBrush(A(Colors.Black, .0), A(Colors.Black, .45), 90), null, new Rect(0, 560, W0, H0 - 560));
    }
    static Point Moon(double pass) { double go = (pass - .2) / 4.2; return new Point(1330 - 980 * go, 420 - 210 * Math.Sin(Math.Max(0, Math.Min(1, go)) * Math.PI)); }
    static void Glow(DrawingContext g, Point c, double r, Color col, double a) { g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(A(col, a), 0), new GradientStop(A(col, a * .35), .4), new GradientStop(A(col, 0), 1) }), null, c, r, r); }
    // power poles whizzing by, their wires dipping between them
    void Poles(DrawingContext g, double y0)
    {
        const double Gap = 520; double off = all * 250 % Gap; var ink = Mat.S(Hour(pass, 5)); var wire = new Pen(ink, 1.6); for (int i = -1; i < 5; i++)
        {
            double x = i * Gap - off + Gap; g.DrawRectangle(ink, null, new Rect(x - 4, 62, 8, 750)); foreach (double y in new[] { 80.0, 106.0 }) { g.DrawRectangle(ink, null, new Rect(x - 40, y, 80, 5)); foreach (double d in new[] { -34.0, 30.0 }) { g.DrawRectangle(ink, null, new Rect(x + d, y - 7, 4, 7)); var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(x + d + 2, y - 7), false, false); o.QuadraticBezierTo(new Point(x + d + 2 + Gap / 2, y + 62), new Point(x + d + 2 + Gap, y - 7), true, false); } g.DrawGeometry(null, wire, s); } }
        }
    }

    // ---- words ----
    FormattedText T(string s, double size, FontWeight w) { string key = size + "|" + w + "|" + s; FormattedText f; if (words.TryGetValue(key, out f)) return f; f = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, w, FontStretches.Normal), size, Brushes.White, 1.25); if (words.Count > 400) words.Clear(); return words[key] = f; }
    void Text(DrawingContext g, string s, double x, double y, double size, FontWeight w, double a, double most = 1300) { if (a <= 0) return; var f = T(s, size, w); double k = Math.Min(1, most / Math.Max(1, f.Width)); g.PushOpacity(Math.Min(1, a)); g.PushTransform(new TranslateTransform(x, y)); if (k < 1) g.PushTransform(new ScaleTransform(k, k, 0, size)); g.PushOpacity(.35); g.PushTransform(new TranslateTransform(0, 2.5)); f.SetForegroundBrush(Brushes.Black); g.DrawText(f, new Point()); g.Pop(); g.Pop(); f.SetForegroundBrush(Brushes.White); g.DrawText(f, new Point()); if (k < 1) g.Pop(); g.Pop(); g.Pop(); }
    // big words, letter by letter: each jumps up, tilts back and glows as it lands. Surrogate pairs and accents stay together.
    void Big(DrawingContext g, string s, double x, double y, double size, double from, double most = 1340)
    {
        List<Tuple<Geometry, double>> l; string key = size + s; if (!letters.TryGetValue(key, out l)) { l = new List<Tuple<Geometry, double>>(); double px = 0; var e = StringInfo.GetTextElementEnumerator(s); while (e.MoveNext()) { var f = T(e.GetTextElement(), size, FontWeights.Black); var geo = f.BuildGeometry(new Point()); geo.Freeze(); l.Add(Tuple.Create(geo, px)); px += f.WidthIncludingTrailingWhitespace - size * .02; } l.Add(Tuple.Create((Geometry)null, px)); letters[key] = l; }
        double wide = l[l.Count - 1].Item2, k = Math.Min(1, most / Math.Max(1, wide)); g.PushTransform(new TranslateTransform(x, y + size * (1 - k))); g.PushTransform(new ScaleTransform(k, k)); double gap = Math.Min(.05, .9 / l.Count); var halo = Mat.Mix(Hour(pass, 2), Colors.White, .25); var fill = new LinearGradientBrush(Colors.White, Mat.Mix(Colors.White, Hour(pass, 2), .42), 90); fill.Freeze();
        for (int i = 0; i + 1 < l.Count; i++) { double u = t - from - i * gap; if (u <= 0) continue; double p = GermuShow.Sp(u, 11, .52), o = Math.Min(1, u * 5), land = Math.Exp(-Math.Max(0, u - .2) * 2.2), bob = 3 * Math.Sin(all * 1.6 + i * .5) * Math.Min(1, u * .7); g.PushOpacity(o); g.PushTransform(new TranslateTransform(l[i].Item2, (1 - p) * size * .8 + bob)); g.PushTransform(new RotateTransform((1 - p) * 26, size * .3, size)); g.DrawGeometry(null, new Pen(Mat.S(A(halo, .10 + .22 * land)), size * .16) { LineJoin = PenLineJoin.Round }, l[i].Item1); g.DrawGeometry(null, new Pen(Mat.S(A(halo, .16 + .3 * land)), size * .07) { LineJoin = PenLineJoin.Round }, l[i].Item1); g.DrawGeometry(fill, null, l[i].Item1); g.Pop(); g.Pop(); g.Pop(); } g.Pop(); g.Pop();
    }
    double In(double from) { return S(from, from + .55, t); }
    void Line(DrawingContext g, string s, double y, double from, double size = 30) { double a = In(from); Text(g, s, 116 - 34 * (1 - a), y, size, FontWeights.SemiBold, a); }

    // ---- the chapters ----
    void First(DrawingContext g) { Line(g, "Your", 214, .15, 46); Big(g, month, 108, 250, 190, .35); Line(g, "in music", 494, 1.1, 46); Line(g, m.Songs.Count == 1 ? "A night ride with one song" : "A night ride through " + m.Songs.Count + " songs", 566, 1.6, 24); }
    internal static string Count(int seconds, double part) { return Math.Max(1, (int)Math.Round(seconds / 60.0 * part)).ToString("N0", CultureInfo.CurrentCulture); }
    void Minutes(DrawingContext g)
    {
        double p = 1 - Math.Pow(1 - Math.Max(0, Math.Min(1, (t - .3) / 2.1)), 3); Line(g, "You listened for", 208, .1, 40); string n = Count(m.Total, p); double a = In(.2), beat = 1 + .035 * Math.Exp(-Math.Max(0, t - 2.4) * 4) * Math.Sin(Math.Max(0, t - 2.4) * 22); g.PushTransform(new ScaleTransform(beat, beat, 116, 400)); Text(g, n, 106, 238, 210, FontWeights.Black, a); g.Pop(); Line(g, Count(m.Total, 1) == "1" ? "minute" : "minutes", 494, .7, 46);
        int days = m.Days.Count(d => d > 0); Line(g, "on " + days + (days == 1 ? " day" : " days") + (m.Since > 0 ? ", counted since the " + MusicPanel.Nth(m.Since + 1) : ""), 566, 1.5, 24);
        // the moon hums along: rings of sound run out from it
        var c = Moon(pass); for (int i = 0; i < 5; i++) { double u = (all * .3 + i * .2) % 1, z = 50 + 330 * u; g.DrawEllipse(null, new Pen(Mat.S(A(Colors.White, .34 * (1 - u) * a)), 3.5 - 2.5 * u), c, z, z); }
    }
    // the days as a town of towers with lit windows; the day with most music shines
    void Days(DrawingContext g)
    {
        int n = DateTime.DaysInMonth(m.First.Year, m.First.Month), best = m.Best, most = Math.Max(1, m.Days.Max()); var day = m.First.AddDays(best); Line(g, "Your loudest day", 156, .1, 34); Big(g, day.ToString("dddd") + " the " + MusicPanel.Nth(best + 1), 110, 188, 96, .3); Line(g, ScreenTime.Says(m.Days[best]) + " of music", 318, 1.2, 28); double w = (W0 - 220) / n;
        for (int i = 0; i < n; i++) { double p = Math.Max(0, GermuShow.Sp(t - .5 - i * .03, 9, .55)), h = (m.Days[i] == 0 ? 8 : 26 + 330 * m.Days[i] / (double)most) * p, x = 110 + i * w, y = 760 - h; bool top = i == best; if (top) Glow(g, new Point(x + w / 2 - 3, y + h * .3), 210, C(0xFFD27A), .5 * In(1.4)); g.DrawRoundedRectangle(top ? new LinearGradientBrush(C(0xFFF0C4), C(0xF2A24E), 90) : (Brush)new LinearGradientBrush(A(C(0xAFC4FF), m.Days[i] == 0 ? .2 : .75), A(C(0x3A4C9A), m.Days[i] == 0 ? .15 : .75), 90), null, new Rect(x, y, w - 7, h), 5, 5);
            for (int f = 0; f * 17 < h - 24; f++) for (int c = 0; c < 2; c++) { if ((i * 7 + f * 5 + c * 3) % 4 == 0) continue; double on = .35 + .65 * S(0, .4, t - 1 - (i * 13 + f * 29 + c * 7) % 23 * .07); g.DrawRectangle(Mat.S(A(top ? C(0x8A4A12) : C(0xFFE3A0), on * (top ? .55 : .8))), null, new Rect(x + 6 + c * (w - 7 - 18), y + 11 + f * 17, 6, 8)); } if (i == 0 || (i + 1) % 5 == 0 || top) { var d = T((i + 1).ToString(), 17, FontWeights.SemiBold); d.SetForegroundBrush(top ? Mat.S(C(0xFFE3A0)) : UI.B(0xC0FFFFFF)); g.DrawText(d, new Point(x + (w - 7 - d.Width) / 2, 770)); } }
    }
    void Artist(DrawingContext g)
    {
        var a = artists[0]; for (int i = 0; i < 22; i++) { double u = (all * .06 + i * .0455) % 1, ang = i * 2.4 + all * .25, r = 120 + 620 * u, o = Math.Sin(u * Math.PI) * .55 * In(.4); var c = new Point(1010 + r * Math.Cos(ang), 380 + r * .55 * Math.Sin(ang)); var f = T(i % 3 == 0 ? "\u266A" : i % 3 == 1 ? "\u266B" : "\u2726", 26 + i % 4 * 9, FontWeights.Bold); f.SetForegroundBrush(Mat.S(A(i % 2 == 0 ? C(0xE3D2FF) : C(0xFFCFE6), o))); g.PushTransform(new RotateTransform(18 * Math.Sin(all + i), c.X, c.Y)); g.DrawText(f, c); g.Pop(); }
        Glow(g, new Point(560, 400), 520, C(0xB48CFF), .20 * In(.3)); Line(g, "Nobody rode along more than", 236, .1, 36); Big(g, a.Artist, 108, 278, 150, .4); Line(g, a.Title + ", " + ScreenTime.Says(a.Sec), 486, 1.3, 32); if (artists.Count > 1) Line(g, "then " + string.Join(" and ", artists.Skip(1).Take(2).Select(q => q.Artist)), 542, 1.8, 24);
    }
    void Songs(DrawingContext g)
    {
        Line(g, songs.Count == 1 ? "The song you came back to" : "The songs you came back to", 142, .1, 36); for (int i = 0; i < songs.Count; i++)
        {
            double u = t - .4 - i * .16, p = GermuShow.Sp(u, 9, .62); if (u <= 0) continue; double y = 212 + i * 104, x = 116 + (1 - p) * 700, wide = 1180 * (.36 + .64 * songs[i].Sec / (double)songs[0].Sec), grow = S(.1, 1.1, u); g.PushOpacity(Math.Min(1, u * 4)); g.PushTransform(new TranslateTransform(x, y + 2 * Math.Sin(all * 1.5 + i))); g.DrawRoundedRectangle(UI.B(0x3A0A0C1C), new Pen(UI.B(0x40FFFFFF), 1), new Rect(0, 0, 1240, 88), 24, 24);
            g.PushClip(new RectangleGeometry(new Rect(0, 0, 1240, 88), 24, 24)); g.DrawRectangle(new LinearGradientBrush(A(i == 0 ? C(0xFFB46B) : C(0x9C8CFF), .62), A(i == 0 ? C(0xFF6E8E) : C(0xF08CC8), .10), 0), null, new Rect(0, 0, wide * grow, 88)); g.Pop(); Text(g, (i + 1).ToString(), 26, 16, 42, FontWeights.Black, 1); Text(g, songs[i].Title, 96, 12, 31, FontWeights.Bold, 1, 860); Text(g, songs[i].Artist, 97, 51, 19, FontWeights.Normal, .85, 860); var d = T(ScreenTime.Says(songs[i].Sec), 24, FontWeights.SemiBold); Text(g, ScreenTime.Says(songs[i].Sec), 1210 - d.Width, 27, 24, FontWeights.SemiBold, 1); g.Pop(); g.Pop();
        }
    }
    void Last(DrawingContext g)
    {
        Line(g, shooting ? "My " + month + " in music" : month + " in music", 150, .1, 34); Big(g, shooting ? ScreenTime.Says(m.Total) : m.First.Month == DateTime.Today.Month && m.First.Year == DateTime.Today.Year ? "To be continued" : "What a ride", 110, 186, 120, .3); double y = 354, a = In(1.1); foreach (var s in new[] { shooting ? m.Songs.Count + (m.Songs.Count == 1 ? " song" : " songs") : ScreenTime.Says(m.Total) + ", " + m.Songs.Count + (m.Songs.Count == 1 ? " song" : " songs"), "Artist: " + artists[0].Artist, "Song: " + songs[0].Title }) { Text(g, s, 116, y, 30, FontWeights.SemiBold, a, 760); y += 46; }
        if (shooting) { Text(g, "G-Notch", 116, 770, 20, FontWeights.SemiBold, .8); return; } save = Button(g, "Save as a picture", 116, 530, In(1.6), true); again = Button(g, "Ride again", save.Right + 16, 530, In(1.75), false);
    }
    Rect Button(DrawingContext g, string s, double x, double y, double a, bool main) { var f = T(s, 21, FontWeights.SemiBold); var r = new Rect(x, y, f.Width + 52, 56); if (a <= 0) return r; g.PushOpacity(a); g.DrawRoundedRectangle(main ? Brushes.White : UI.B(0x38FFFFFF), new Pen(UI.B(0x66FFFFFF), 1), r, 28, 28); f.SetForegroundBrush(main ? Mat.S(C(0x3A2A5C)) : Brushes.White); g.DrawText(f, new Point(x + 26, y + 28 - f.Height / 2)); g.Pop(); return r; }
    // the sunrise with the month on it, 1920 x 1080, in Pictures and on the shelf
    internal static void Picture(MyMusic.Month m, string to) { var r = new Ride(m) { shooting = true, Width = W0, Height = H0 }; r.At(Chapters - 1, 5); r.Measure(new Size(W0, H0)); r.Arrange(new Rect(0, 0, W0, H0)); r.UpdateLayout(); var b = new RenderTargetBitmap(1920, 1080, 120, 120, PixelFormats.Pbgra32); b.Render(r); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(to)) e.Save(f); }
    void Save()
    {
        try { string dir = Shots.Folder; Directory.CreateDirectory(dir); string to = ShelfWork.Free(Path.Combine(dir, "x"), month + " in music", "png"); Picture(m, to); Shelf.Put(to); if (Leave != null) Leave(); Osd.Show("\uE73E", "Saved in Pictures and on the shelf", -1); } catch (Exception e) { App.Log("music story: " + e.Message); Osd.Show("\uE783", "The picture could not be saved", -1); }
    }
}
