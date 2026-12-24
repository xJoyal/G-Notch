using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// Cards: a notch whose front page is a row of cards. Drag one to another place; right-click for what it shows, for more cards and to hide it.
partial class Notch
{
    public static readonly string[] CardIds = { "song", "weather", "month", "week", "pc", "tasks", "timer", "clocks", "devices", "count", "water", "photo" }, CardNames = { "Song", "Weather", "Month in dots", "Your week", "PC", "Tasks", "Timer", "World clocks", "Devices", "Countdown", "Water", "Your photo" }, CardGlyphs = { "\uE8D6", "\uE706", "\uE787", "\uE8BF", "\uE950", "\uE9D5", "\uE916", "\uE774", "\uE702", "\uE787", "\uEB42", "\uE8B9" }; static readonly double[] cardWide = { 1.75, 1.05, .95, 1.25, 1.2, 1.15, 1.35, 1.1, 1.15, .9, .95, 1.1 }; const int MostCards = 5;
    internal static List<string> CardsOf(string saved) { var l = (saved ?? "").Split(',').Where(c => CardIds.Contains(c)).Distinct().Take(MostCards).ToList(); return l.Count > 0 ? l : new List<string> { "song", "weather", "month", "week" }; }
    internal static List<string> Swap(List<string> l, string a, string b) { var r = l.ToList(); int i = r.IndexOf(a), j = r.IndexOf(b); if (i < 0 || j < 0) return r; r[i] = b; r[j] = a; return r; }
    static List<string> Shown_ { get { return CardsOf(Settings.Get("cards.order", "")); } }

    readonly Grid cardDeck = new Grid { Height = 158, Margin = new Thickness(16, 8, 16, 0), Visibility = Visibility.Collapsed }; readonly DispatcherTimer cardTick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; readonly Dictionary<string, Border> cards = new Dictionary<string, Border>(); string cardsLaid = "";
    readonly TextBlock kTitle = Say_("", 14, true), kArtist = Say_("", 11.5, false), kPlay = UI.Glyph("\uE768", 15, UI.White), kTemp = Say_("", 18, true), kSky = Say_("", 11.5, false), kPart = Say_("", 13.5, true), kLeft = Say_("", 11, false), kMonth = Say_("", 11, false), kYear = Say_("", 13.5, true), kWhat = Say_("", 12, true), kWhen = Say_("", 11, false);
    readonly Border kCover = new Border { CornerRadius = new CornerRadius(19) }, kBar = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left }; readonly Grid kLine = new Grid { Height = 3 }, kDays = new Grid(); readonly SkyCard kSkyArt = new SkyCard(); readonly DotCard kDots = new DotCard(); readonly PcMeter[] kPc = { new PcMeter("Processor"), new PcMeter("Graphics"), new PcMeter("Memory") }; readonly StackPanel kTasks = new StackPanel();
    static readonly Brush coral = UI.B(0xFFFF6A50), dim = UI.B(0xFFB6BCC9);
    static TextBlock Say_(string s, double size, bool bold) { var t = UI.Text(s, size, bold ? UI.White : dim, bold ? FontWeights.SemiBold : FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Left; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }

    FrameworkElement homeBoard; readonly Border cardFind = new Border { Height = 26, CornerRadius = new CornerRadius(13), Padding = new Thickness(13, 0, 15, 1), Background = UI.Tile, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 17, 0), ToolTip = "Search, or say what to do", Visibility = Visibility.Collapsed };
    void BuildCards()
    {
        var glass = UI.Glyph("\uE721", 11, UI.White); glass.Margin = new Thickness(0, 1, 8, 0); glass.VerticalAlignment = VerticalAlignment.Center; var word = UI.Text("Search", 12, UI.White, FontWeights.Normal); word.VerticalAlignment = VerticalAlignment.Center; cardFind.Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { glass, word } }; cardFind.MouseLeftButtonUp += (s, e) => { e.Handled = true; Expand(false); App.Open(new SearchPanel()); };
        // the song: its cover fills the card
        var song = new Grid(); song.Children.Add(kCover); song.Children.Add(new Border { CornerRadius = new CornerRadius(19), Background = new LinearGradientBrush(Color.FromArgb(20, 0, 0, 0), Color.FromArgb(214, 4, 4, 9), 90) }); var low = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 7) }; low.Children.Add(kTitle); low.Children.Add(kArtist); kLine.Margin = new Thickness(0, 7, 0, 3); kLine.Children.Add(new Border { CornerRadius = new CornerRadius(1.5), Background = UI.B(0x55FFFFFF) }); kLine.Children.Add(kBar); low.Children.Add(kLine);
        var keys = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; keys.Children.Add(UI.IconButton("\uE892", 13, Media.Previous, "Previous")); var play = UI.IconButton("\uE768", 15, Media.PlayPause, "Play or pause"); ((Grid)play.Child).Children.Clear(); kPlay.HorizontalAlignment = HorizontalAlignment.Center; kPlay.VerticalAlignment = VerticalAlignment.Center; ((Grid)play.Child).Children.Add(kPlay); play.Margin = new Thickness(6, 0, 6, 0); keys.Children.Add(play); keys.Children.Add(UI.IconButton("\uE893", 13, Media.Next, "Next")); low.Children.Add(keys); song.Children.Add(low); Card_("song", song, new Thickness(0), () => Choose(Tab.Music));
        // the sky as it is
        var sky = new Grid(); sky.Children.Add(kSkyArt); var top = new DockPanel { Margin = new Thickness(14, 11, 14, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(kTemp, Dock.Right); kTemp.VerticalAlignment = VerticalAlignment.Top; top.Children.Add(kTemp); var say = new StackPanel(); say.Children.Add(kPart); say.Children.Add(kSky); top.Children.Add(say); sky.Children.Add(top); Card_("weather", sky, new Thickness(0), () => App.Open(new Widgets()));
        // the month, a dot a day
        var month = new Grid(); month.Children.Add(kDots); var foot = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom }; DockPanel.SetDock(kLeft, Dock.Right); foot.Children.Add(kLeft); foot.Children.Add(kMonth); month.Children.Add(foot); Card_("month", month, new Thickness(14, 13, 13, 10), () => App.Open(new Widgets()));
        // this week, and what comes next
        for (int i = 0; i < 7; i++) kDays.ColumnDefinitions.Add(new ColumnDefinition()); var week = new DockPanel(); DockPanel.SetDock(kYear, Dock.Top); week.Children.Add(kYear); kDays.Margin = new Thickness(-4, 9, -4, 11); DockPanel.SetDock(kDays, Dock.Top); week.Children.Add(kDays); var next = new StackPanel(); next.Children.Add(kWhat); next.Children.Add(kWhen); var bar = new Border { BorderBrush = coral, BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, Child = next }; week.Children.Add(bar); Card_("week", week, new Thickness(14, 11, 14, 8), () => App.Open(new Widgets()));
        var pc = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var m in kPc) pc.Children.Add(m); Card_("pc", pc, new Thickness(14, 4, 14, 4), () => Choose(Tab.Pc));
        var todo = new DockPanel(); var head = Say_("Tasks", 13.5, true); head.Margin = new Thickness(0, 0, 0, 6); DockPanel.SetDock(head, Dock.Top); todo.Children.Add(head); todo.Children.Add(kTasks); Card_("tasks", todo, new Thickness(14, 11, 12, 8), () => App.Open(new TodayPanel()));
        BuildCards2(); BuildCards3(); cardTick.Tick += (s, e) => { if (!expanded || tab != Tab.Home || !Decked) { cardTick.Stop(); kSkyArt.Rest(); return; } CardSecond(); }; Media.Changed += () => { if (cardTick.IsEnabled) CardSong(); };
    }

    // ---- one card: a click opens its page, dragging it onto another swaps the two ----
    void Card_(string id, UIElement inside, Thickness pad, Action click)
    {
        var move = new TranslateTransform(); var size = new ScaleTransform(1, 1); var b = new Border { Child = inside, Padding = pad, CornerRadius = new CornerRadius(20), Background = UI.B(0xC40A0B10), BorderBrush = UI.B(0x24FFFFFF), BorderThickness = new Thickness(1), Tag = "own", Cursor = Cursors.Hand, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { size, move } } };
        b.SizeChanged += (s, e) => b.Clip = new RectangleGeometry(new Rect(0, 0, b.ActualWidth, b.ActualHeight), 20, 20); cards[id] = b; bool held = false, drag = false; Point from = new Point();
        b.MouseEnter += (s, e) => { if (Motions.Any) { size.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.02, TimeSpan.FromMilliseconds(160))); size.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.02, TimeSpan.FromMilliseconds(160))); } }; b.MouseLeave += (s, e) => { if (!drag) { size.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200))); size.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200))); } };
        b.MouseLeftButtonDown += (s, e) => { held = true; drag = false; from = e.GetPosition(cardDeck); b.CaptureMouse(); e.Handled = true; };
        b.MouseMove += (s, e) => { if (!held) return; double x = e.GetPosition(cardDeck).X - from.X; if (!drag && Math.Abs(x) > 7) { drag = true; Panel.SetZIndex(b, 5); b.Opacity = .92; } if (!drag) return; move.BeginAnimation(TranslateTransform.XProperty, null); move.X = x; };
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true; if (!held) return; held = false; b.ReleaseMouseCapture(); if (!drag) { click(); return; } drag = false; Panel.SetZIndex(b, 0); b.Opacity = 1; double at = e.GetPosition(cardDeck).X; string other = Shown_.FirstOrDefault(c => c != id && cards[c].Parent == cardDeck && at > Where(c) && at < Where(c) + cards[c].ActualWidth);
            if (other == null) { Spring_(move, move.X); return; } var had = Shown_.ToDictionary(c => c, c => Where(c) + (c == id ? move.X : 0)); Settings.Set("cards.order", string.Join(",", Swap(Shown_, id, other))); LayCards(); cardDeck.UpdateLayout(); foreach (var c in Shown_) Spring_((TranslateTransform)((TransformGroup)cards[c].RenderTransform).Children[1], had[c] - Where(c));
        };
        b.MouseRightButtonUp += (s, e) => { e.Handled = true; CardMenu(id); };
    }
    double Where(string id) { double x = 0; int at = Grid.GetColumn(cards[id]); for (int i = 0; i < at; i++) x += cardDeck.ColumnDefinitions[i].ActualWidth; return x; }
    static void Spring_(TranslateTransform t, double from) { t.X = 0; if (Motions.Full && Math.Abs(from) > 1) t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(520)) { EasingFunction = new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut } }); else t.BeginAnimation(TranslateTransform.XProperty, null); }
    void CardMenu(string id)
    {
        double z = Scr.K; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / z, p.Y / z + 6) { Down = true }.Header("Cards"); keepOpenUntil = DateTime.Now.AddSeconds(8); var on = Shown_; Action<IEnumerable<string>> set = l => { Settings.Set("cards.order", string.Join(",", l)); keepOpenUntil = DateTime.Now.AddSeconds(3); LayCards(); PaintCards(); };
        for (int i = 0; i < CardIds.Length; i++) { string c = CardIds[i]; bool there = on.Contains(c); m.Item(there ? "\uE73E" : CardGlyphs[i], CardNames[i], () => { if (there) { if (on.Count > 1) set(on.Where(x => x != c)); } else if (on.Count < MostCards) set(on.Concat(new[] { c })); else Osd.Show("\uE7BA", "Five cards fit; hide one first", -1); }); }
        m.Line().Item("\uE72C", "As it was at first", () => set(CardsOf(""))); m.Show();
    }

    void LayCards()
    {
        string now = string.Join(",", Shown_); if (now == cardsLaid) return; cardsLaid = now; cardDeck.Children.Clear(); cardDeck.ColumnDefinitions.Clear(); int n = 0, last = Shown_.Count - 1;
        foreach (string c in Shown_) { cardDeck.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cardWide[Array.IndexOf(CardIds, c)], GridUnitType.Star) }); var b = cards[c]; b.Margin = new Thickness(n == 0 ? 0 : 5, 0, n == last ? 0 : 5, 0); Grid.SetColumn(b, n++); cardDeck.Children.Add(b); }
    }
    // the front page opens: every card drops into its place, one after the other
    void PaintCards()
    {
        LayCards(); var now = DateTime.Now; PaintCards2(now); PaintCards3(); int days = DateTime.DaysInMonth(now.Year, now.Month); kDots.Set(now); kMonth.Text = now.ToString(Shown_.Count > 4 ? "MMM" : "MMMM"); int left = days - now.Day; kLeft.Text = left == 0 ? "last day" : left == 1 ? "1 day left" : left + " days left"; kYear.Text = now.ToString("MMM yyyy");
        kDays.Children.Clear(); var first = now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
        for (int i = 0; i < 7; i++) { var d = first.AddDays(i); bool today = d == now.Date; var s = new StackPanel(); var a = Say_(d.ToString("ddd").Substring(0, 1), 9.5, false); a.HorizontalAlignment = HorizontalAlignment.Center; var b = Say_(d.Day.ToString(), 12, true); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 3, 0, 3); s.Children.Add(a); s.Children.Add(b); s.Children.Add(new Border { Height = 3, Width = 17, CornerRadius = new CornerRadius(1.5), Background = today ? coral : Agenda.All.Any(e => e.On(d)) ? UI.B(0x66FFFFFF) : Brushes.Transparent }); Grid.SetColumn(s, i); kDays.Children.Add(s); }
        string what, when; Coming(now, out what, out when); kWhat.Text = what; kWhen.Text = when;
        kTasks.Children.Clear(); var todo = Planner.Now.Where(t => !t.Done).Take(4).ToList(); if (todo.Count == 0) kTasks.Children.Add(Say_("Nothing to do", 12, false));
        foreach (var t in todo) { var task = t; var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new Ellipse { Width = 12, Height = 12, Stroke = coral, StrokeThickness = 1.5, Margin = new Thickness(0, 0, 8, 0) }); var x = Say_(t.Text, 12, false); x.Foreground = UI.White; x.MaxWidth = 110; row.Children.Add(x); var hit = UI.Clickable(row, 6, () => { task.Done = true; Today.Save(); PaintCards(); }, "Done"); hit.Padding = new Thickness(0, 3, 0, 3); hit.MouseLeftButtonDown += (s, e) => e.Handled = true; kTasks.Children.Add(hit); }
        bool known = !double.IsNaN(Weather.Temp); kTemp.Text = known ? Math.Round(Weather.Temp) + "\u00B0" : ""; kSky.Text = known ? Weather.Describe(Weather.Code) : "No weather yet"; kPart.Text = now.Hour < 5 || now.Hour >= 20 ? "Night" : now.Hour < 12 ? "Morning" : now.Hour < 17 ? "Day" : "Evening"; kSkyArt.Set(known ? Weather.Code : 0, now.TimeOfDay.TotalHours); CardSong(); if (cardTick.IsEnabled || Force != null) return;
        CardSecond(); cardTick.Start(); kSkyArt.Go(); kDots.Go(); if (!Motions.Full) return; int k = 0; foreach (string c in Shown_) { var g = (TransformGroup)cards[c].RenderTransform; var wait = TimeSpan.FromMilliseconds(60 + 55 * k++); var ease = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut }; ((TranslateTransform)g.Children[1]).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-46, 0, TimeSpan.FromMilliseconds(460)) { BeginTime = wait, EasingFunction = ease }); cards[c].BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { BeginTime = wait }); }
    }
    // the next thing in your calendar within a week, or the next big day
    static void Coming(DateTime now, out string what, out string when)
    {
        for (int i = 0; i < 7; i++) { var d = now.Date.AddDays(i); var e = Agenda.All.Where(x => x.On(d) && (i > 0 || x.AllDay || x.At.TimeOfDay > now.TimeOfDay)).OrderBy(x => x.AllDay ? TimeSpan.Zero : x.At.TimeOfDay).FirstOrDefault(); if (e != null) { what = e.Name; when = (i == 0 ? "" : i == 1 ? "Tomorrow, " : d.ToString("dddd") + ", ") + e.Clock; return; } }
        string big = BigDays.Line; what = big.Length > 0 ? big : "Nothing planned"; when = big.Length > 0 ? "" : "Click to add something";
    }
    void CardSong()
    {
        bool on = Media.HasSession; kTitle.Text = on ? Media.Title : "Nothing playing"; kArtist.Text = on ? Media.Artist : "Play something in any app"; kPlay.Text = Media.Playing ? "\uE769" : "\uE768"; kLine.Visibility = on && Media.Duration > TimeSpan.Zero ? Visibility.Visible : Visibility.Hidden;
        kCover.Background = on && Media.Art != null ? new ImageBrush(Media.Art) { Stretch = Stretch.UniformToFill } : (Brush)new LinearGradientBrush(Color.FromRgb(0x3A, 0x2A, 0x66), Color.FromRgb(0xC2, 0x4E, 0x6E), 40);
    }
    void CardSecond()
    {
        double part = Media.Duration > TimeSpan.Zero ? Media.LivePosition().TotalSeconds / Media.Duration.TotalSeconds : 0; kBar.Width = Math.Max(3, kLine.ActualWidth * Math.Max(0, Math.Min(1, part)));
        CardSecond2(); if (Shown_.Contains("pc")) Game.Sample(v => { kPc[0].Now(Part(v[0]), v[0]); kPc[1].Now(Part(v[1]), v[1]); kPc[2].Now(Part(v[3]), v[2]); });
    }
}

// The sky over two hills: sun or moon where they stand at this hour, clouds that drift, rain and snow that fall.
class SkyCard : FrameworkElement
{
    int code; double hour = 12, t; readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) }; readonly double[] seed = Enumerable.Range(0, 60).Select(i => (i * .61803) % 1).ToArray();
    public SkyCard() { tick.Tick += (s, e) => { if (!IsVisible) { tick.Stop(); return; } t += .05; InvalidateVisual(); }; }
    public void Set(int c, double h) { code = c; hour = h; InvalidateVisual(); } public void Go() { if (Motions.Any) tick.Start(); } public void Rest() { tick.Stop(); }
    static Color C(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); } static Brush B(Color c, double a) { return Mat.S(Color.FromArgb((byte)(255 * a), c.R, c.G, c.B)); }
    // how high the sun (by day) or the moon (by night) stands, 0 at the hills to 1
    internal static double High(double hour) { bool day = hour >= 6 && hour < 18.5; double u = day ? (hour - 6) / 12.5 : ((hour + 5.5) % 24) / 11.5; return Math.Sin(Math.PI * Math.Max(0, Math.Min(1, u))); }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 20 || h < 20) return; bool day = hour >= 6 && hour < 18.5, wet = code >= 51 && code <= 67 || code >= 80 && code <= 82 || code >= 95, snow = code >= 71 && code <= 77 || code == 85 || code == 86; int clouds = code <= 1 ? 0 : code == 2 ? 2 : 4; double up = High(hour), glow = .5 + .5 * Math.Sin(t * 1.3);
        g.DrawRectangle(new LinearGradientBrush(day ? wet ? C(0x2B3448) : Mat.Mix(C(0x3B2340), C(0x1D3557), up) : C(0x0B0F26), day ? wet ? C(0x46536B) : Mat.Mix(C(0xC25A3C), C(0x4C7FA8), up) : C(0x27305E), 90), null, new Rect(0, 0, w, h)); var at = new Point(w * (day ? .28 + .44 * Math.Max(0, Math.Min(1, (hour - 6) / 12.5)) : .56), h * (.78 - .30 * up));
        if (!day) for (int i = 0; i < 16; i++) g.DrawEllipse(B(Colors.White, .25 + .55 * Math.Abs(Math.Sin(t * .8 + i * 2.1))), null, new Point(seed[i] * w, seed[i + 20] * h * .6 + 8), .9, .9); var sun = day ? Mat.Mix(C(0xFF5A2A), C(0xFFB84D), up) : C(0xF3EFD8); double r = day ? 17 : 13;
        g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(110 + 40 * glow), sun.R, sun.G, sun.B), Color.FromArgb(0, sun.R, sun.G, sun.B)), null, at, r * 2.7, r * 2.7); g.DrawEllipse(new RadialGradientBrush(Mat.Mix(sun, Colors.White, .35), sun), null, at, r, r); if (!day) g.DrawEllipse(B(C(0x1A2148), 1), null, new Point(at.X + 5.5, at.Y - 3), r * .86, r * .86);
        for (int i = 0; i < clouds; i++) { double x = (seed[i + 5] * (w + 90) + t * (3 + 2 * i)) % (w + 90) - 45, y = h * (.44 + .09 * (i % 3)); var b = B(day ? C(0xE9EEF6) : C(0x7F89AE), wet ? .5 : .62); g.DrawEllipse(b, null, new Point(x, y), 21, 8); g.DrawEllipse(b, null, new Point(x - 8, y - 6), 11, 9); g.DrawEllipse(b, null, new Point(x + 7, y - 4), 9, 7); }
        Hill(g, w, h, .74, 9, .021, .3, day ? C(0x2C3A52) : C(0x161C38)); if (wet) { var p = new Pen(B(C(0xBBD6FF), .65), 1.1); for (int i = 0; i < 30; i++) { double y = (seed[i] * h + t * (170 + 60 * seed[i + 20])) % h, x = seed[(i * 7) % 60] * w; g.DrawLine(p, new Point(x, y), new Point(x - 1.6, y + 8)); } } if (snow) for (int i = 0; i < 28; i++) { double y = (seed[i] * h + t * (14 + 12 * seed[i + 20])) % h, x = (seed[(i * 7) % 60] * w + 6 * Math.Sin(t + i)) % w; g.DrawEllipse(B(Colors.White, .85), null, new Point(x, y), 1.5, 1.5); }
        Hill(g, w, h, .86, 7, .03, 1.9, day ? C(0x1A2233) : C(0x0C1024));
    }
    static void Hill(DrawingContext g, double w, double h, double y, double a, double f, double at, Color c) { var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(0, h), true, true); for (double x = 0; x <= w + 6; x += 6) o.LineTo(new Point(x, h * y + a * Math.Sin(x * f + at)), true, true); o.LineTo(new Point(w + 6, h), true, true); } s.Freeze(); g.DrawGeometry(Mat.S(c), null, s); }
}

// A dot for every day: those gone are white, today glows, the rest wait. They pop up one after the other.
class DotCard : FrameworkElement
{
    int days = 31, today = 1; double t = 9; readonly SpringRun run; public DotCard() { run = new SpringRun(dt => { t += dt; InvalidateVisual(); return t < 1.5; }); } public void Set(DateTime d) { days = DateTime.DaysInMonth(d.Year, d.Month); today = d.Day; InvalidateVisual(); } public void Go() { if (!Motions.Full) return; t = 0; run.Go(); }
    internal static double Pop(double x) { return x <= 0 ? 0 : x >= 1 ? 1 : 1 + 2.7 * Math.Pow(x - 1, 3) + 1.7 * Math.Pow(x - 1, 2); }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, step = Math.Min((w - 9) / 6, 21), r = 4.4; if (w < 40) return; for (int i = 0; i < days; i++)
        {
            double k = Pop((t - .15 - i * .022) / .32); if (k <= 0) continue; var p = new Point(4.5 + i % 7 * step, 5 + i / 7 * 17.5); bool now = i + 1 == today; if (now) { g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 0xFF, 0x6A, 0x50), Color.FromArgb(0, 0xFF, 0x6A, 0x50)), null, p, 11 * k, 11 * k); g.DrawEllipse(UI.B(0xFFFF6A50), null, p, 5 * k, 5 * k); } else g.DrawEllipse(i + 1 < today ? Brushes.White : UI.B(0x3CFFFFFF), null, p, r * k, r * k);
        }
    }
}
