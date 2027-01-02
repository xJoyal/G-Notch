using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

// Says that rain comes, up to an hour before, once for each rain. It reads what the weather brought anyway: the next three hours in quarters of an hour.
static class RainSoon
{
    internal static double[] Next = new double[0]; internal static DateTime First; static DateTime told;   // millimetres in the quarter that ends at First, and each one after it, by the clock of that place
    static bool On { get { return Settings.Enabled && Settings.Bool("rain.tell", true); } }
    public static void Start() { Weather.Changed += () => { double much; int far = Starts(Next, First, Here, out much); if (!On || far < 0 || far > 60 || DateTime.UtcNow - told < TimeSpan.FromHours(3) || Native.IdleSeconds() > 180) return; told = DateTime.UtcNow; Tell(far, much, Ends(Next, First, Here)); }; }
    static DateTime Here { get { return DateTime.UtcNow.AddHours(Weather.Utc); } }
    // what came with the weather; without it nothing is known
    internal static void Read(Dictionary<string, object> w)
    {
        object o; Next = new double[0]; if (!w.TryGetValue("minutely_15", out o)) return; var q = o as Dictionary<string, object>; object t, p; if (q == null || !q.TryGetValue("time", out t) || !q.TryGetValue("precipitation", out p)) return; var times = (ArrayList)t; if (times.Count == 0) return;
        First = DateTime.Parse((string)times[0], CultureInfo.InvariantCulture); Next = ((ArrayList)p).Cast<object>().Select(x => x == null ? 0 : Convert.ToDouble(x, CultureInfo.InvariantCulture)).ToArray(); if (App.Tracing) App.Log("rain: " + Next.Length + " quarters from " + First.ToString("HH:mm") + ", there it is " + Here.ToString("HH:mm") + ", " + Next.Sum().ToString("0.0") + " mm");
    }
    const double Wet = .2, Dry = .1;
    // minutes until it starts, to five; -1: it rains already, or no rain is in sight. much: the most in an hour
    internal static int Starts(double[] mm, DateTime first, DateTime now, out double much)
    {
        much = 0; int i = Math.Max(0, (int)Math.Ceiling((now - first).TotalMinutes / 15)); if (i >= mm.Length || mm[i] >= Dry) return -1; for (; i < mm.Length && mm[i] < Wet; i++) ; if (i >= mm.Length) return -1;
        for (int k = i; k < mm.Length && mm[k] >= Dry; k++) much = Math.Max(much, mm[k] * 4); return Math.Max(5, (int)Math.Round((first.AddMinutes(15 * i - 15) - now).TotalMinutes / 5) * 5);
    }
    // when it is dry again, or null when that is not in sight
    internal static DateTime? Ends(double[] mm, DateTime first, DateTime now) { int i = Math.Max(0, (int)Math.Ceiling((now - first).TotalMinutes / 15)); while (i < mm.Length && mm[i] < Dry) i++; while (i < mm.Length && (mm[i] >= Dry || i + 1 < mm.Length && mm[i + 1] >= Dry)) i++; return i < mm.Length ? first.AddMinutes(15 * i - 15) : (DateTime?)null; }
    static string How(double much) { return much >= 7.5 ? "Heavy rain" : much >= 2.5 ? "Rain" : "Light rain"; }
    static string Till(DateTime? end) { return end == null ? "It stays for a while" : "Until about " + end.Value.ToString("t"); }
    internal static void Tell(int far, double much, DateTime? end) { App.Log("rain in " + far + " minutes"); Notify.Show(() => new RainCell(), "germu.rain", How(much) + " in about " + far + " minutes", Till(end) + (Weather.City.Length > 0 ? ", " + Weather.City : "")); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (!Regex.IsMatch(q, @"^(will it rain|(is it going to|does it) rain|rain (soon|today|coming)|umbrella)\??$", RegexOptions.IgnoreCase)) yield break; double much; int far = Starts(Next, First, Here, out much); int i = Math.Max(0, (int)Math.Ceiling((Here - First).TotalMinutes / 15)); bool known = i < Next.Length, now = known && Next[i] >= Dry; var end = Ends(Next, First, Here);
        yield return new Orders.Order { Emoji = known && !now && far < 0 ? 0x26C5 : 0x2614, Text = !known ? "No weather yet" : now ? "It rains now" : far < 0 ? "No rain until " + First.AddMinutes(15 * (Next.Length - 1)).ToString("t") : How(much) + " in about " + (far < 60 ? far + " minutes" : far / 60 + " h " + far % 60 + " min"), Kind = !known ? "It comes with the next look" : now || far >= 0 ? Till(end) : Weather.City, Act = () => App.Open(new Widgets()) };
    }
    internal static void Test(Action<string, bool> check)
    {
        var f = new DateTime(2026, 12, 25, 12, 0, 0); double much; Func<string, double[]> l = s => s.Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); var soon = l("0 0 0 0.5 1.2 0.3 0 0 0 0 0 0");
        int far = Starts(soon, f, f.AddMinutes(-2), out much); bool ok = far == 30 && Math.Abs(much - 4.8) < 1e-9 && Ends(soon, f, f) == f.AddMinutes(75); double m; bool quiet = Starts(l("0.4 1 0 0"), f, f, out m) == -1 && Starts(l("0 0 0 0.1"), f, f, out m) == -1 && Starts(new double[0], f, f, out m) == -1 && Starts(soon, f, f.AddHours(9), out m) == -1; bool on = Ends(l("0 1 1 1"), f, f) == null && Ends(l("0 1 0 1 0 0"), f, f) == f.AddMinutes(45);
        check("rain: said before it starts, not once it falls or for a drop, and when it ends", ok && quiet && on);
        var was = Next; var at = First; Read(new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"minutely_15\":{\"time\":[\"2026-12-25T04:30\",\"2026-12-25T04:45\"],\"precipitation\":[0.00,null]}}")); bool read = Next.Length == 2 && First == new DateTime(2026, 12, 25, 4, 30, 0); Read(new Dictionary<string, object>()); check("rain: read from the weather, and nothing known without it", read && Next.Length == 0 && Say("will it rain?").First().Text == "No weather yet" && !Say("rain").Any()); Next = was; First = at;
    }
}

// an umbrella that springs open while drops fall on it and bounce off
class RainCell : FrameworkElement
{
    const double D = 42, Long = 6; double t = 9; bool played; readonly SpringRun run; static readonly Brush skin = Skin(), drop = UI.B(0xFF8FD0FF); static readonly Pen stick = new Pen(UI.B(0xFFE9EDF5), 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
    static Brush Skin() { var b = new LinearGradientBrush(Color.FromRgb(0x7F, 0xC4, 0xFF), Color.FromRgb(0x2F, 0x6B, 0xF0), 70); b.Freeze(); return b; }
    public RainCell() { Width = Height = D; IsHitTestVisible = false; run = new SpringRun(Step); Loaded += (s, e) => { if (!played && Motions.Full) { played = true; t = 0; run.Go(); } }; Unloaded += (s, e) => run.Stop(); }
    bool Step(double dt) { t += dt; if (t >= Long) t = 9; InvalidateVisual(); return t < Long; }
    protected override void OnRender(DrawingContext g)
    {
        bool live = t < Long; double c = D / 2, open = live ? Math.Max(.12, 1 - Math.Exp(-t * 4.2) * Math.Cos(t * 9)) : 1, tilt = live ? 7 * Math.Exp(-t * .8) * Math.Sin(t * 5) : 0, w = 14.5 * open, top = 5 + 8 * (1 - Math.Min(1, open)), rim = 21; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 0x5A, 0xA8, 0xFF), Color.FromArgb(0, 0x5A, 0xA8, 0xFF)), null, new Point(c, c), 21, 21);
        for (int i = 0; i < 9; i++)
        {
            double x = 3 + i * 4.5, u = ((live ? t * 1.5 : .35) + i * .37) % 1, over = Math.Abs(x - c) < w ? top + (rim - top) * (x - c) * (x - c) / Math.Max(1, w * w) : 40, y = -3 + 46 * u; double fade = live ? Math.Min(1, (Long - t) * 1.5) : .8;
            if (y < over - 1) { g.PushOpacity(.85 * fade); g.DrawRoundedRectangle(drop, null, new Rect(x - .7, Math.Max(0, y - 3), 1.4, 4.2), .7, .7); g.Pop(); } else if (over < 40 && y < over + 9) { double s = (y - over) / 9; g.PushOpacity((1 - s) * .8 * fade); foreach (int m in new[] { -1, 1 }) g.DrawEllipse(drop, null, new Point(x + m * 3.2 * s, over - 1 - 5 * s * (1 - s) * 2), .9, .9); g.Pop(); }
        }
        g.PushTransform(new RotateTransform(tilt, c, 36)); var hook = new StreamGeometry(); using (var h = hook.Open()) { h.BeginFigure(new Point(c, top), false, false); h.LineTo(new Point(c, 34), true, true); h.ArcTo(new Point(c - 5, 34), new Size(2.5, 3), 0, false, SweepDirection.Clockwise, true, true); } g.DrawGeometry(null, stick, hook);
        var roof = new StreamGeometry(); using (var h = roof.Open()) { h.BeginFigure(new Point(c - w, rim), true, true); h.BezierTo(new Point(c - w * .92, top + 3), new Point(c - w * .4, top), new Point(c, top), true, true); h.BezierTo(new Point(c + w * .4, top), new Point(c + w * .92, top + 3), new Point(c + w, rim), true, true); for (int k = 2; k >= -1; k--) { double x0 = c + w * k / 2, x1 = c + w * (k - 1) / 2; h.QuadraticBezierTo(new Point((x0 + x1) / 2, rim - 3.4), new Point(x1, rim), true, true); } }
        g.DrawGeometry(skin, null, roof); var rib = new Pen(UI.B(0x55FFFFFF), 1); foreach (int m in new[] { -1, 1 }) { var r = new StreamGeometry(); using (var h = r.Open()) { h.BeginFigure(new Point(c, top + .5), false, false); h.QuadraticBezierTo(new Point(c + m * w * .45, top + 4), new Point(c + m * w / 2, rim - .5), true, true); } g.DrawGeometry(null, rib, r); } g.DrawLine(stick, new Point(c, top - 2), new Point(c, top)); g.Pop();
    }
    internal class Film : FrameworkElement
    {
        public Film() { Width = 7 * 60; Height = 70; }
        protected override void OnRender(DrawingContext g) { g.DrawRectangle(UI.B(0xFF14161C), null, new Rect(0, 0, 420, 70)); for (int i = 0; i < 7; i++) { var b = new RainCell(); b.t = i == 6 ? 9 : new[] { .02, .15, .3, .5, 1, 2.2 }[i]; g.PushTransform(new TranslateTransform(9 + i * 60, 14)); b.OnRender(g); g.Pop(); } }
    }
}
