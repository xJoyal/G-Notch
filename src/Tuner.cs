using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Tunes a guitar, or anything that sounds one note at a time. The microphone is open only while this panel is; what it hears is reckoned here and never kept.
class TunerPanel : DropPanel
{
    static readonly string[] notes = { "C", "C\u266F", "D", "E\u266D", "E", "F", "F\u266F", "G", "A\u266D", "A", "B\u266D", "B" }; internal static readonly int[] Guitar = { 40, 45, 50, 55, 59, 64 };
    internal static double Midi(double hz) { return 69 + 12 * Math.Log(hz / 440, 2); } internal static string Name(int n) { return notes[(n % 12 + 12) % 12]; }
    // how high the sound is, by where it repeats itself (the YIN method); 0 when it is no clear note
    internal static double Pitch(float[] s, int rate)
    {
        int most = rate / 60, least = rate / 1300, w = Math.Min(2400, s.Length - most - 1); if (w < 1000) return 0; double power = 0; for (int i = 0; i < w; i++) power += s[i] * s[i]; if (Math.Sqrt(power / w) < .0025) return 0; var d = new double[most + 1]; double sum = 0; d[0] = 1;
        for (int t = 1; t <= most; t++) { double q = 0; for (int i = 0; i < w; i++) { double e = s[i] - s[i + t]; q += e * e; } sum += q; d[t] = sum <= 0 ? 1 : q * t / sum; }
        for (int t = least; t < most; t++) if (d[t] < .16) { while (t + 1 < most && d[t + 1] < d[t]) t++; double a = d[t - 1], b = d[t], c = d[t + 1], k = a - 2 * b + c; return rate / (t + (Math.Abs(k) < 1e-12 ? 0 : (a - c) / (2 * k))); }
        return 0;
    }
    // the note to tune to, and how far the sound is from it in hundredths of a half tone
    internal static int Aim(double hz, bool guitar, out double cents) { double m = Midi(hz); int n = guitar ? Guitar.OrderBy(g => Math.Abs(g - m)).First() : (int)Math.Round(m); cents = (m - n) * 100; return n; }

    readonly Dial dial = new Dial(); readonly TextBlock says = UI.Text("", 13.5, UI.White, FontWeights.SemiBold); bool guitar = Settings.Get("tuner.any", "0") != "1", closed; readonly Queue<double> last = new Queue<double>(); float[] ring = new float[6400]; int right;
    public TunerPanel(bool listen = true) : base(460)
    {
        Title = "Tuner"; var top = new DockPanel(); var pick = Set.Choice(new[] { "Guitar", "Any note" }, guitar ? 0 : 1, n => { guitar = n == 0; Settings.Set("tuner.any", n); last.Clear(); dial.Fresh(guitar); }); pick.Margin = new Thickness(0, 0, 0, 10); DockPanel.SetDock(pick, Dock.Right); top.Children.Add(pick); top.Children.Add(Kit.Title("Tuner")); Body.Children.Add(top); Body.Children.Add(dial); dial.Fresh(guitar); says.HorizontalAlignment = HorizontalAlignment.Center; says.Margin = new Thickness(0, 12, 0, 2); says.Text = "Play one string"; Body.Children.Add(says);
        if (!listen) return; Loaded += (s, e) => { if (!VoiceNote.Lend(Hear, why => { if (!closed && why != null) says.Text = why; })) says.Text = "The microphone is in use here, try again in a moment"; }; Closed += (s, e) => { closed = true; VoiceNote.GiveBack(); };
    }
    // on the microphone's thread: the last seventh of a second, twenty times a second
    void Hear(byte[] b)
    {
        int n = Math.Min(b.Length / 2, ring.Length); Array.Copy(ring, n, ring, 0, ring.Length - n); for (int i = 0; i < n; i++) ring[ring.Length - n + i] = BitConverter.ToInt16(b, b.Length - 2 * n + 2 * i) / 32768f; double hz = Pitch(ring, VoiceNote.Rate); Dispatcher.BeginInvoke(new Action(() => { if (!closed) Heard(hz); }));
    }
    internal void Heard(double hz)
    {
        if (hz <= 0) { right = 0; if (last.Count > 0) last.Dequeue(); if (last.Count == 0) dial.Rest(); return; } last.Enqueue(hz); if (last.Count > 5) last.Dequeue(); double mid = last.OrderBy(x => x).ElementAt(last.Count / 2), cents; int n = Aim(mid, guitar, out cents); bool ok = Math.Abs(cents) <= 5; right = ok ? right + 1 : 0;
        dial.Show(n, cents, mid, ok, right >= 8); says.Text = ok ? "In tune" : cents < 0 ? "Too low: tighten the string" + (cents < -60 ? " a lot" : "") : "Too high: loosen the string" + (cents > 60 ? " a lot" : "");
    }

    class Dial : FrameworkElement
    {
        const double W = 412, H = 316, R = 150; static readonly Color green = Color.FromRgb(0x4C, 0xE0, 0x8A), warm = Color.FromRgb(0xFF, 0xB4, 0x54); double at, v, to, lit, ring, t, hz; int note = -1; bool ok, guitar = true; readonly HashSet<int> done = new HashSet<int>(); readonly SpringRun run; DateTime heard;
        public Dial() { Width = W; Height = H; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); } public void Fresh(bool g) { guitar = g; done.Clear(); note = -1; to = 0; Rest(); InvalidateVisual(); }
        public void Show(int n, double cents, double f, bool good, bool sure) { if (n != note) ring = 1; note = n; to = Math.Max(-50, Math.Min(50, cents)); hz = f; ok = good; if (sure) done.Add(n); heard = DateTime.Now; ring = Math.Max(ring, .8); if (Motions.Any) run.Go(); else { at = to; lit = 1; InvalidateVisual(); } }
        public void Rest() { ok = false; to = 0; if (Motions.Any) run.Go(); else { lit = 0; at = 0; InvalidateVisual(); } }
        internal void Settle() { for (int i = 0; i < 24; i++) Step(.02); }
        bool Step(double dt) { t += dt; bool live = (DateTime.Now - heard).TotalSeconds < .5; Notch.Step(ref at, ref v, live ? to : 0, dt, 90, 15); lit += ((live ? 1 : 0) - lit) * Math.Min(1, dt * (live ? 12 : 3)); ring *= Math.Exp(-dt * (live ? .4 : 3)); InvalidateVisual(); return live || lit > .01 || ring > .02 || Math.Abs(v) > .05; }
        protected override void OnRender(DrawingContext g)
        {
            var c = new Point(W / 2, 176); var col = ok ? green : warm; Func<double, double, Point> p = (cents, r) => { double q = cents / 50 * 62 * Math.PI / 180; return new Point(c.X + r * Math.Sin(q), c.Y - r * Math.Cos(q)); };
            g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(70 * lit), col.R, col.G, col.B), Color.FromArgb(0, col.R, col.G, col.B)), null, new Point(c.X, c.Y - 40), 170, 140);
            for (int i = -50; i <= 50; i += 2) { bool big = i % 10 == 0, mid = Math.Abs(i) <= 5; double near = Math.Max(0, 1 - Math.Abs(i - at) / 7) * lit; var b = mid ? green : Color.FromRgb(0xE8, 0xEC, 0xF6); g.DrawLine(new Pen(Mat.S(Color.FromArgb((byte)(mid ? 150 + 105 * near : 60 + 180 * near), b.R, b.G, b.B)), (big ? 2.4 : 1.4) + near) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p(i, R - (big ? 15 : 9) - 5 * near), p(i, R)); }
            var tip = p(at, R - 22); g.DrawLine(new Pen(Mat.S(Color.FromArgb((byte)(60 * lit), col.R, col.G, col.B)), 8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p(at, 62), tip); g.DrawLine(new Pen(Mat.S(Color.FromArgb((byte)(70 + 185 * lit), 255, 255, 255)), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p(at, 62), tip); var dot = p(at, R + 11); g.DrawEllipse(Mat.S(Color.FromArgb((byte)(255 * lit), col.R, col.G, col.B)), null, dot, 4.5, 4.5);
            var face = new Typeface(UI.Text("", 12, UI.White, FontWeights.SemiBold).FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); Func<string, double, Brush, FormattedText> text = (s, z, b) => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, z, b);
            if (note >= 0) { var n = text(Name(note), 54, Mat.S(Color.FromArgb((byte)(90 + 165 * lit), ok ? green.R : (byte)255, ok ? green.G : (byte)255, ok ? green.B : (byte)255))); g.DrawText(n, new Point(c.X - n.Width / 2, c.Y - 46)); var f = text(hz.ToString("0.0") + " Hz", 11.5, UI.Grey); g.DrawText(f, new Point(c.X - f.Width / 2, c.Y + 16)); }
            if (!guitar) return;
            // the six strings from low to high; the one you play swings, a tuned one stays green
            for (int i = 0; i < 6; i++)
            {
                double y = 214 + i * 18, a = Guitar[i] == note ? 4.6 * ring * lit : 0; bool good = done.Contains(Guitar[i]); var sc = good ? green : Guitar[i] == note ? Mat.Mix(Color.FromRgb(0xB9, 0xA6, 0x84), Colors.White, lit * .7) : Color.FromRgb(0x9C, 0x90, 0x7C); var l = text(Name(Guitar[i]), 12, good ? Mat.S(green) : UI.White); g.DrawText(l, new Point(10, y - l.Height / 2)); if (good) g.DrawText(text("\u2713", 12, Mat.S(green)), new Point(W - 18, y - l.Height / 2));
                var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(32, y), false, false); for (int k = 1; k <= 40; k++) { double u = k / 40.0; o.LineTo(new Point(32 + (W - 60) * u, y + a * Math.Sin(Math.PI * u) * Math.Sin(t * (46 + i * 7)) + a * .35 * Math.Sin(3 * Math.PI * u) * Math.Sin(t * 61)), true, true); } } s.Freeze(); if (a > .1) g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb((byte)(80 * lit), col.R, col.G, col.B)), 7), s); g.DrawGeometry(null, new Pen(Mat.S(sc), 3.2 - i * .42), s);
            }
        }
    }
    internal void Still() { foreach (int g in new[] { 0, 1 }) for (int i = 0; i < 9; i++) Heard(440 * Math.Pow(2, (Guitar[g] - 69) / 12.0)); last.Clear(); for (int i = 0; i < 5; i++) Heard(440 * Math.Pow(2, (50 - .18 - 69) / 12.0)); dial.Settle(); }   // for a picture
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(tuner|tune|guitar|guitar tuner|tune (my |the )?guitar)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F3B8, Text = "Tune a guitar", Kind = "Listens with the microphone while it is open", Act = () => App.Open(new TunerPanel()) }; }
}
