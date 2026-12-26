using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Repeats a part of the playing song or video: "loop 1:20 to 1:45", "loop last 15 s", "loop off". And "jump to 2:30".
// For the bars you practise and the sentence of a lecture you didn't get.
static class SongLoop
{
    static readonly DispatcherTimer t = new DispatcherTimer(); static double from, to; static string song; static DateTime sought; static int vain; public static event Action Changed;
    public static bool On { get { return t.IsEnabled; } }
    static SongLoop() { t.Tick += (s, e) => Tick(); }
    static string Song { get { return Media.Title + "\n" + Media.Artist; } }

    public static void Start(double a, double b)
    {
        if (!Ready()) return; a = Math.Max(0, a); if (Media.Duration > TimeSpan.Zero) b = Math.Min(b, Media.Duration.TotalSeconds - .4); if (!(b - a >= 1)) { Osd.Show("\uE8ED", "That part is too short", -1); return; }
        from = a; to = b; song = Song; vain = 0; double at = Media.LivePosition().TotalSeconds; sought = DateTime.MinValue; if (at < a || at > b) Back(); t.Interval = TimeSpan.FromMilliseconds(100); t.Start(); Changed.Each(); Osd.Show("\uE8ED", "Repeats " + Clock(a) + " to " + Clock(b), -1);
    }
    public static void Last(double seconds) { if (!Ready()) return; double at = Media.LivePosition().TotalSeconds; Start(Math.Max(0, at - seconds), at); }
    public static void Stop(string say) { t.Stop(); Changed.Each(); if (say != null) Osd.Show("\uE8ED", say, -1); }
    static bool Ready() { if (!Media.HasSession) Osd.Show("\uE8ED", "Nothing is playing", -1); else if (Media.Duration <= TimeSpan.Zero) Osd.Show("\uE8ED", "This player doesn't say where it is", -1); else return true; return false; }
    static void Back() { sought = DateTime.UtcNow; vain++; Media.Seek(TimeSpan.FromSeconds(from)); }

    // where the part lies on a line as wide as the song: left and width, or nothing
    internal static Rect Part(double a, double b, double song, double w, double h) { if (song <= 0 || w <= 0) return Rect.Empty; double x = Math.Min(w, w * a / song), r = Math.Min(w, w * b / song); return new Rect(x, 0, Math.Max(3, r - x), h); }
    public static Rect Part(double w, double h) { return Marking ? Part(markA, markB, 1, w, h) : On ? Part(from, to, Media.Duration.TotalSeconds, w, h) : Rect.Empty; }
    // Shift and drag along the song's line marks the part; without Shift a click there jumps, as ever. go: that jump, to 0..1
    public static bool Marking { get; private set; } static double markA, markB, first;
    internal static void Mark(double a, double b) { a = Math.Max(0, Math.Min(1, a)); b = Math.Max(0, Math.Min(1, b)); markA = Math.Min(a, b); markB = Math.Max(a, b); }
    public static void Line(FrameworkElement line, Action<double> go)
    {
        Func<MouseEventArgs, double> at = e => line.ActualWidth > 0 ? Math.Max(0, Math.Min(1, e.GetPosition(line).X / line.ActualWidth)) : 0;
        line.MouseLeftButtonDown += (s, e) => { if ((Keyboard.Modifiers & ModifierKeys.Shift) == 0 || Media.Duration <= TimeSpan.Zero) return; e.Handled = true; first = at(e); Mark(first, first); Marking = line.CaptureMouse(); Changed.Each(); };
        line.MouseMove += (s, e) => { if (!Marking) return; Mark(first, at(e)); Changed.Each(); };
        line.LostMouseCapture += (s, e) => { if (Marking) { Marking = false; Changed.Each(); } };
        line.MouseLeftButtonUp += (s, e) => { if (Marking) { e.Handled = true; Marking = false; line.ReleaseMouseCapture(); double all = Media.Duration.TotalSeconds; Start(markA * all, markB * all); Changed.Each(); } else if (Media.Duration > TimeSpan.Zero) go(at(e)); };
    }
    internal enum Do { Wait, Back, Left }
    // pos: where the song is, since: seconds since the last jump back. A player needs a moment for a jump, and until then still tells the old place
    internal static Do Next(double pos, double from, double to, double since) { if (since < 1.5) return Do.Wait; return pos > to + 3 || pos < from - 3 ? Do.Left : pos >= to ? Do.Back : Do.Wait; }
    static void Tick()
    {
        if (!Media.HasSession || Song != song) { Stop(null); return; } double at = Media.LivePosition().TotalSeconds; if (at > from && at < to - .3) vain = 0;
        switch (Next(at, from, to, (DateTime.UtcNow - sought).TotalSeconds)) { case Do.Back: if (vain >= 3) Stop("This player can't jump"); else Back(); break; case Do.Left: Stop(vain > 0 ? "This player can't jump" : "Goes on without repeating"); break; }
        if (On) t.Interval = TimeSpan.FromMilliseconds(Media.Playing ? Math.Max(60, Math.Min(500, (to - at) * 500)) : 500);
    }

    internal static string Clock(double s) { var d = TimeSpan.FromSeconds(Math.Max(0, s)); return d.TotalHours >= 1 ? d.ToString(@"h\:mm\:ss") : d.ToString(@"m\:ss"); }
    // "1:20", "1:02:03", "80", "80 s": seconds, or -1
    internal static double Read(string s)
    {
        s = Regex.Replace(s.Trim(), @"\s*s(ec(onds?)?)?$", "", RegexOptions.IgnoreCase); double sum = 0, n; var p = s.Split(':'); if (p.Length > 3) return -1; for (int i = 0; i < p.Length; i++) { if (!double.TryParse(p[i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n) || i > 0 && n >= 60) return -1; sum = sum * 60 + n; } return sum;
    }
    const string T = @"(\d+(?::\d\d?){0,2}(?:\.\d+)?(?:\s*s(?:ec(?:onds?)?)?)?)";
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(loop|repeat) (off|stop)$|^stop (the )?(loop|repeating)$", RegexOptions.IgnoreCase)) { yield return new Orders.Order { Glyph = "\uE8ED", Text = "Stop repeating", Kind = On ? "Now " + Clock(from) + " to " + Clock(to) : "Nothing is repeated now", Act = () => Stop(On ? "Goes on without repeating" : null) }; yield break; }
        var m = Regex.Match(q, "^(?:loop|repeat) (?:the )?last " + T + "$", RegexOptions.IgnoreCase); double a, b; if (m.Success && (a = Read(m.Groups[1].Value)) > 0) { yield return new Orders.Order { Glyph = "\uE8ED", Text = "Repeat the last " + a.ToString("0.#", CultureInfo.CurrentCulture) + " seconds", Kind = "Of what is playing, until you say loop off", Act = () => Last(a) }; yield break; }
        m = Regex.Match(q, "^(?:loop|repeat) (?:from )?" + T + @"\s*(?:to|-|\u2013|until|till)\s*" + T + "$", RegexOptions.IgnoreCase); if (m.Success && (a = Read(m.Groups[1].Value)) >= 0 && (b = Read(m.Groups[2].Value)) > a) { yield return new Orders.Order { Glyph = "\uE8ED", Text = "Repeat " + Clock(a) + " to " + Clock(b), Kind = "Of what is playing, until you say loop off", Act = () => Start(a, b) }; yield break; }
        m = Regex.Match(q, "^(?:jump|skip|go) to " + T + "$", RegexOptions.IgnoreCase); if (m.Success && (a = Read(m.Groups[1].Value)) >= 0) yield return new Orders.Order { Glyph = "\uE893", Text = "Jump to " + Clock(a), Kind = "In what is playing", Act = () => { if (Ready()) Media.Seek(TimeSpan.FromSeconds(a)); } };
    }
    public static PopMenu Fill(PopMenu m) { if (On) m.Item("\uE8ED", "Stop repeating", () => Stop("Goes on without repeating")); else if (Media.HasSession && Media.Duration > TimeSpan.Zero) m.Item("\uE8ED", "Repeat the last 15 seconds", () => Last(15)); return m; }

    internal static void Test(Action<string, bool> check)
    {
        check("loop a part: its place on the song's line", Part(45, 90, 180, 200, 4) == new Rect(50, 0, 50, 4) && Part(0, 1, 3600, 200, 4).Width == 3 && Part(1, 2, 0, 200, 4).IsEmpty && Part(200, 4).IsEmpty);
        Mark(.8, .2); check("loop a part: marked from either side, inside the song", markA == .2 && markB == .8 && ((Func<bool>)(() => { Mark(-1, 4); return markA == 0 && markB == 1; }))() && !Marking);
        check("loop a part: reads times", Read("1:20") == 80 && Read("80 s") == 80 && Read("1:02:03") == 3723 && Read("0:05.5") == 5.5 && Read("1:75") == -1 && Read("x") == -1 && Clock(80) == "1:20" && Clock(3723) == "1:02:03");
        check("loop a part: back at the end, patient after a jump, gone when you leave", Next(100, 80, 105, 9) == Do.Wait && Next(105.1, 80, 105, 9) == Do.Back && Next(105.4, 80, 105, .5) == Do.Wait && Next(140, 80, 105, 9) == Do.Left && Next(20, 80, 105, 9) == Do.Left && Next(79, 80, 105, 9) == Do.Wait);
        Func<string, int> n = q => { int c = 0; foreach (var o in Say(q)) c++; return c; }; check("loop a part: the words for it", n("loop 1:20 to 1:45") == 1 && n("repeat 0:10-0:20") == 1 && n("loop last 15 s") == 1 && n("loop off") == 1 && n("jump to 2:30") == 1 && n("loop 1:45 to 1:20") == 0 && n("loop") == 0 && n("go to school") == 0);
    }
}

// The repeated part on the song's line: a glowing band that breathes while it repeats
class LoopMark : FrameworkElement
{
    public LoopMark() { IsHitTestVisible = false; SongLoop.Changed += Show; Visibility = Visibility.Collapsed; WhenDyed(this); }
    // the notch's ink and accent of the moment: dark on a light surface, and on glass over a bright window
    internal static Brush Ink = Brushes.White, Tint; static event Action Dyed; internal static void Dye(Brush ink, Brush tint) { if (Ink == ink && Tint == tint) return; Ink = ink; Tint = tint; Dyed.Each(); }
    internal static void WhenDyed(FrameworkElement e) { Dyed += e.InvalidateVisual; }
    void Show()
    {
        bool on = SongLoop.On || SongLoop.Marking; Visibility = on ? Visibility.Visible : Visibility.Collapsed; InvalidateVisual(); if (SongLoop.Marking) { BeginAnimation(OpacityProperty, null); return; }
        BeginAnimation(OpacityProperty, SongLoop.On && Motions.Any ? new DoubleAnimation(1, .55, TimeSpan.FromSeconds(1.1)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() } : null);
    }
    protected override void OnRender(DrawingContext g)
    {
        double y = ActualHeight / 2; var r = SongLoop.Part(ActualWidth, 4); if (r.IsEmpty) return; r.Y = y - 2;
        foreach (var k in new[] { 5.0, 3, 1 }) { var o = r; o.Inflate(k, k); g.PushOpacity(.16); g.DrawRoundedRectangle(Tint ?? UI.Accent, null, o, 2 + k, 2 + k); g.Pop(); } g.PushOpacity(.30); g.DrawRoundedRectangle(Tint ?? UI.Accent, null, r, 2, 2); g.Pop();   // seen through: where the song is stays in sight, also in a white accent
        foreach (double x in new[] { r.Left, r.Right }) g.DrawRoundedRectangle(Ink, null, new Rect(x - 1.25, y - 6, 2.5, 12), 1.25, 1.25);
    }
}
