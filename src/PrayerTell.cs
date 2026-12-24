using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Says when it is time for a prayer, for whichever times are chosen. Off until asked for. With sound: two strokes of a church bell, or a soft chime; never over music.
static class PrayerTell
{
    static DispatcherTimer clock; static double last = double.NaN;
    static bool On { get { return Settings.Enabled && Settings.Bool("prayer.tell", false); } }
    public static void Start() { clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) }; clock.Tick += (s, e) => Look(); Settings.Changed += Set_; Set_(); }
    static void Set_() { if (On == clock.IsEnabled) return; last = double.NaN; if (On) clock.Start(); else clock.Stop(); }
    // the time that came between two looks, or -1; after a sleep of ten minutes or more nothing is told late
    internal static int Due(double[] at, double before, double now, int skip) { double gap = Day(now - before); for (int i = 0; i < at.Length; i++) if (i != skip && gap < .17 && Day(now - at[i]) < gap) return i; return -1; }
    static double Day(double h) { return (h % 24 + 24) % 24; }
    static void Look()
    {
        bool church = Church.Way > 0; DateTime t = DateTime.Now; double[] at; if (church) at = Church.Hours(Church.Way); else { if (double.IsNaN(Weather.Lat)) Weather.Known(); if (double.IsNaN(Weather.Lat)) return; at = Prayer.Today(out t); }
        double now = t.TimeOfDay.TotalHours, was = last; last = now; if (double.IsNaN(was)) return; int k = Due(at, was, now, church ? -1 : 1); if (k >= 0) Tell(church, church ? Church.Names(Church.Way)[k] : Prayer.Names[k], Prayer.Clock(at[k]), t);
    }
    internal static void Tell(bool church, string name, string clock, DateTime t)
    {
        Notify.Show(() => new BellCell(church), "germu.prayer", name, church ? Church.Verse(t)[0] : clock + (Weather.City.Length > 0 ? " in " + Weather.City : "")); if (Settings.Bool("prayer.sound", true) && !Media.Playing) TypeSound.Note(TapSound.Make(church ? "bell" : "chime"), 1, .1 + .7 * Sounds.Volume * Sounds.Volume, .5);
    }
}

// a church bell that swings to rest, or a crescent that rises with its star
class BellCell : FrameworkElement
{
    const double D = 42, Long = 5; readonly bool church; double t = 9; bool played; readonly SpringRun run;
    public BellCell(bool church) { this.church = church; Width = Height = D; IsHitTestVisible = false; run = new SpringRun(Step); Loaded += (s, e) => { if (!played && Motions.Full) { played = true; t = 0; run.Go(); } }; Unloaded += (s, e) => run.Stop(); }
    internal bool Step(double dt) { t += dt; if (t >= Long) t = 9; InvalidateVisual(); return t < Long; }
    static readonly Geometry bell = Geometry.Parse("M-2,-12 C-9,-12 -9,-3 -10,3 C-10.5,6 -12.5,7 -13,9.5 L13,9.5 C12.5,7 10.5,6 10,3 C9,-3 9,-12 2,-12 Z"), moon = Geometry.Parse("M5,-13 A13.5,13.5 0 1 0 12,8 A11,11 0 1 1 5,-13 Z"), star = Geometry.Parse("M0,-5 L1.4,-1.6 L5,-1.4 L2.2,.9 L3.1,4.4 L0,2.5 L-3.1,4.4 L-2.2,.9 L-5,-1.4 L-1.4,-1.6 Z"); static readonly Brush gold = Gold();
    static Brush Gold() { bell.Freeze(); moon.Freeze(); star.Freeze(); var b = new LinearGradientBrush(Color.FromRgb(0xFF, 0xE7, 0x9A), Color.FromRgb(0xD9, 0x8A, 0x2B), 60); b.Freeze(); return b; }
    protected override void OnRender(DrawingContext g)
    {
        bool live = t < Long; double fade = live ? Math.Exp(-t * .75) : 0, c = D / 2; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(50 + 90 * fade), 0xFF, 0xC8, 0x5A), Color.FromArgb(0, 0xFF, 0xC8, 0x5A)), null, new Point(c, c), 21, 21);
        if (!church)
        {
            double up = live ? 1 - Math.Exp(-t * 4) * Math.Cos(t * 7) : 1, glint = live ? .85 + .3 * Math.Sin(t * 5) * fade : 1; g.PushTransform(new TranslateTransform(c - 1, c + 14 * (1 - up))); g.PushTransform(new RotateTransform(-40 * (1 - up))); g.DrawGeometry(gold, null, moon); g.Pop(); g.PushTransform(new TranslateTransform(7, -2)); g.PushTransform(new ScaleTransform(glint, glint)); g.DrawGeometry(Brushes.White, null, star); g.Pop(); g.Pop(); g.Pop(); return;
        }
        double swing = live ? 27 * fade * Math.Cos(t * 7.4) : 0, clap = live ? 34 * fade * Math.Cos(t * 7.4 - .9) : 0;
        if (live) for (int i = 0; i < 3; i++) { double u = (t - i * .42) / 1.3; if (u <= 0 || u >= 1) continue; var p = new Pen(Mat.S(Color.FromArgb((byte)(150 * (1 - u) * fade + 20 * (1 - u)), 0xFF, 0xD9, 0x86)), 1.4); g.DrawEllipse(null, p, new Point(c, c + 4), 9 + 12 * u, 9 + 12 * u); }
        g.PushTransform(new TranslateTransform(c, c)); g.PushTransform(new RotateTransform(clap * .6, 0, -13)); g.DrawEllipse(Mat.S(Color.FromRgb(0xB8, 0x6E, 0x1E)), null, new Point(0, 11), 3, 3); g.Pop(); g.PushTransform(new RotateTransform(swing, 0, -13)); g.DrawEllipse(null, new Pen(gold, 1.8), new Point(0, -13.6), 2.4, 2.4); g.DrawGeometry(gold, null, bell); g.DrawLine(new Pen(UI.B(0x66FFFFFF), 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(-5, -7), new Point(-6.6, 3)); g.DrawLine(new Pen(UI.B(0x55703C10), 1.2), new Point(-10.6, 5), new Point(10.6, 5)); g.Pop(); g.Pop();
    }
    // for a picture: moments of both
    internal class Film : FrameworkElement
    {
        public Film() { Width = 7 * 60; Height = 130; }
        protected override void OnRender(DrawingContext g) { g.DrawRectangle(UI.B(0xFF14161C), null, new Rect(0, 0, 420, 130)); for (int r = 0; r < 2; r++) for (int i = 0; i < 7; i++) { var b = new BellCell(r == 0); b.t = i == 6 ? 9 : new[] { .02, .2, .42, .65, .9, 1.6 }[i]; b.Measure(new Size(D, D)); b.Arrange(new Rect(0, 0, D, D)); g.PushTransform(new TranslateTransform(9 + i * 60, 14 + r * 60)); b.OnRender(g); g.Pop(); } }
    }
}
