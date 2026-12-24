using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

// Today's matches, and one you follow: a small score on top like on television, and a big moment for a goal, a wicket or a win.
// The scores come from ESPN's open scoreboard. It is asked only while the list is open or while you follow a match that is on.
static class Scores
{
    public class Side { public string Name = "", Short = "", Score = ""; public Color Ink = Colors.Gray; public bool Won; }
    public class Match { public string Id = "", League = "", State = "pre", Line = "", Link; public DateTime At; public Side A = new Side(), B = new Side(); public bool Known; }
    public static readonly string[][] Kinds = { new[] { "Cricket", "sport=cricket" }, new[] { "Football", "sport=soccer" }, new[] { "Premier League", "sport=soccer&league=eng.1" }, new[] { "La Liga", "sport=soccer&league=esp.1" }, new[] { "Champions League", "sport=soccer&league=uefa.champions" }, new[] { "Indian Super League", "sport=soccer&league=ind.1" }, new[] { "NBA", "sport=basketball&league=nba" } };

    static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null && !(v is ICollection) ? Regex.Replace(Convert.ToString(v, CultureInfo.InvariantCulture), @"\s+", " ").Trim() : ""; }
    static IEnumerable<Dictionary<string, object>> L(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is ArrayList ? ((ArrayList)v).OfType<Dictionary<string, object>>() : Enumerable.Empty<Dictionary<string, object>>(); }
    static Color Ink(string hex) { int c; if (!int.TryParse(hex.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c) || hex.TrimStart('#').Length != 6) return Color.FromRgb(0x5A, 0x62, 0x74); return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    internal static List<Match> Parse(string json)
    {
        var o = new List<Match>(); var d = new JavaScriptSerializer { MaxJsonLength = 8000000 }.DeserializeObject(json) == null ? null : new JavaScriptSerializer { MaxJsonLength = 8000000 }.Deserialize<Dictionary<string, object>>(json); if (d == null) return o;
        foreach (var l in L(d, "sports").SelectMany(s => L(s, "leagues"))) foreach (var e in L(l, "events"))
        {
            var t = L(e, "competitors").ToList(); if (t.Count != 2) continue; DateTime at; if (!DateTime.TryParse(S(e, "date"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at)) continue; if (S(t[0], "homeAway") == "away") t.Reverse();
            string link = S(e, "link"); Uri u; var m = new Match { Id = S(e, "id"), League = S(l, "name"), State = S(e, "status"), Line = S(e, "summary"), At = at.ToLocalTime(), Link = Uri.TryCreate(link, UriKind.Absolute, out u) && u.Scheme == "https" ? link : null };
            var two = t.Select(q => new Side { Name = S(q, "displayName"), Short = S(q, "abbreviation"), Score = S(q, "score"), Ink = Ink(S(q, "color")), Won = S(q, "winner") == "True" }).ToList(); foreach (var q in two) if (q.Short.Length == 0 || q.Short.Length > 5) q.Short = (q.Name + "?").Substring(0, Math.Min(3, q.Name.Length + 1)).ToUpperInvariant(); m.A = two[0]; m.B = two[1]; m.Known = t.All(q => S(q, "color").Length > 0); if (m.Id.Length > 0) o.Add(m);
        }
        return o.OrderBy(m => m.State == "in" ? 0 : m.State == "pre" ? 1 : 2).ThenBy(m => m.Known ? 0 : 1).ThenBy(m => m.At).ToList();   // teams with a colour of their own are the well-known ones
    }
    public static async Task<List<Match>> Get(string kind)
    {
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 8000000 }) { http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (compatible; G-Notch)"); return Parse(await http.GetStringAsync("https://site.web.api.espn.com/apis/v2/scoreboard/header?" + kind)); }
    }

    // "245/6 (43.2/50 ov, target 300)": what counts, and how far they are
    internal static string Main(string score) { int i = score.IndexOf('('); return (i < 0 ? score : score.Substring(0, i)).Trim(); }
    internal static string Overs(Match m) { foreach (var s in new[] { m.B.Score, m.A.Score }) { var o = Regex.Match(s, @"\(([\d.]+)(?:/\d+)? ov"); if (o.Success) return o.Groups[1].Value + " ov"; } return ""; }
    // wickets that fell in the innings that is on: -1 before it began, 10 when all are out
    internal static int Wickets(string score, out int runs) { runs = 0; var m = Regex.Match(Main(score).Split('&').Last(), @"^\s*(\d+)(?:/(\d+))?"); if (!m.Success) return -1; runs = int.Parse(m.Groups[1].Value); return m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 10; }
    // what happened between two looks: "goal", "wicket", "win", "draw" or null. side: whose moment it is
    internal static string Moment(Match was, Match now, bool cricket, bool goals, out Side side)
    {
        side = null; if (was == null || was.Id != now.Id) return null; if (was.State != "post" && now.State == "post") { side = now.A.Won ? now.A : now.B.Won ? now.B : null; return side != null ? "win" : was.State == "in" ? "draw" : null; } if (now.State != "in") return null;
        foreach (var p in new[] { Tuple.Create(was.A, now.A, now.B), Tuple.Create(was.B, now.B, now.A) })
        {
            if (cricket) { int r0, r1, w0 = Wickets(p.Item1.Score, out r0), w1 = Wickets(p.Item2.Score, out r1); if (w0 >= 0 && w1 > w0 && r1 >= r0 && p.Item1.Score.Count(c => c == '&') == p.Item2.Score.Count(c => c == '&')) { side = p.Item3; return "wicket"; } }
            else if (goals) { int a, b; if (int.TryParse(p.Item1.Score, out a) && int.TryParse(p.Item2.Score, out b) && b > a && was.State == "in") { side = p.Item2; return "goal"; } }
        }
        return null;
    }

    // ---- the match you follow ----
    static readonly DispatcherTimer look = new DispatcherTimer(); static string kind; static Match now; static ScoreBug bug; static bool busy; static DateTime ended;
    public static bool Follows(string id) { return now != null && now.Id == id; }
    public static void Start() { look.Tick += (s, e) => Look(); var p = Settings.Get("scores.follow", "").Split('|'); if (p.Length == 2 && Kinds.Any(k => k[1] == p[0])) { kind = p[0]; now = null; wanted = p[1]; look.Interval = TimeSpan.FromSeconds(8); look.Start(); } }
    static string wanted;
    public static void Follow(string k, Match m) { kind = k; wanted = m.Id; now = m; Settings.Set("scores.follow", k + "|" + m.Id); Paint(null, null); look.Interval = TimeSpan.FromSeconds(Wait(m, DateTime.Now)); look.Stop(); look.Start(); }
    public static void Leave() { look.Stop(); now = null; wanted = null; Settings.Set("scores.follow", ""); if (bug != null) { var b = bug; bug = null; b.Go(); } }
    // seconds until the next look: often while it is on, rarely before
    internal static double Wait(Match m, DateTime t) { return m.State == "in" ? 20 : m.State == "post" ? 600 : Math.Max(30, Math.Min(1800, (m.At - t).TotalSeconds - 60)); }
    static async void Look()
    {
        if (busy || wanted == null) return; busy = true; string id = wanted; try
        {
            if (now != null && now.State == "post") { if ((DateTime.Now - ended).TotalMinutes >= 30) Leave(); return; }
            var m = (await Get(kind)).FirstOrDefault(x => x.Id == id); if (id != wanted) return; if (m == null) { look.Interval = TimeSpan.FromSeconds(120); if (now == null) Leave(); return; }
            Side side; string what = Moment(now, m, kind == Kinds[0][1], kind.StartsWith("sport=soccer"), out side); if (m.State == "post") ended = DateTime.Now; now = m; Paint(what, side); if (App.Tracing) App.Log("scores: " + m.A.Score + " | " + m.B.Score + " | " + m.Line + " " + what); look.Interval = TimeSpan.FromSeconds(Wait(m, DateTime.Now));
        }
        catch (Exception e) { App.Log("scores: " + e.Message); look.Interval = TimeSpan.FromSeconds(60); } finally { busy = false; }
    }
    static void Paint(string what, Side side)
    {
        if (now == null) return; if (bug == null) { bug = new ScoreBug(); bug.Show(); } bug.Set(now, side); if (what == null || !Settings.Bool("scores.big", true)) return;
        string score = now.A.Name + "  " + Main(now.A.Score) + " \u2013 " + Main(now.B.Score) + "  " + now.B.Name, big = what == "goal" ? "GOAL!" : what == "wicket" ? "WICKET!" : what == "win" ? (side.Name.Length > 18 ? side.Short : side.Name) + " win" + (side.Name.EndsWith("s") ? "" : "s") : "It ends level";
        if (Native.ForegroundIsFullscreen() || !Motions.Full) { Osd.Show("\uE7FC", big + "  " + Main(now.A.Score) + " \u2013 " + Main(now.B.Score), -1); return; }
        TitleCard.Show(big, what == "win" && now.Line.Length > 0 && now.Line != "FT" ? now.Line : score, false); int rain = what == "goal" ? 0x26BD : what == "wicket" ? 0x1F3CF : what == "win" ? 0x1F3C6 : 0; if (rain != 0) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) }; t.Tick += (s, e) => { t.Stop(); EmojiRain.Start(rain); }; t.Start(); }
    }
    // a made-up match, for tests and pictures
    internal static Match Sample(int turn) { return new Match { Id = "demo", League = "Harbour Cup", State = turn < 3 ? "in" : "post", Line = turn < 3 ? 60 + turn * 7 + "'" : "FT", At = DateTime.Now.AddHours(-1), A = new Side { Name = "Harbour City", Short = "HAR", Score = turn < 1 ? "0" : "1", Ink = Color.FromRgb(0x1E, 0x6B, 0xFF), Won = false }, B = new Side { Name = "North Tides", Short = "NOR", Score = turn < 2 ? "0" : "2", Ink = Color.FromRgb(0xE5, 0x2B, 0x50), Won = turn >= 3 } }; }
    internal static async void First(int k) { var m = (await Get(Kinds[k][1])).Where(x => x.State == "in").OrderBy(x => (x.A.Score + x.B.Score).Length > 0 ? 0 : 1).FirstOrDefault(); App.Log("scores: " + (m == null ? "none on" : m.A.Name + " " + m.A.Score + " | " + m.B.Name + " " + m.B.Score + " | " + m.Line)); if (m != null) Follow(Kinds[k][1], m); }
    internal static void Demo(int turn) { look.Stop(); kind = Kinds[1][1]; var m = Sample(turn); Side side; string what = Moment(now, m, false, true, out side); now = m; Paint(what, side); }

    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(scores?|live scores?|cricket|football|soccer|match(es)?)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE7FC", Text = "Live scores", Kind = "Today's matches. Follow one and its score stays on top", Act = () => App.Open(new ScoresPanel(Regex.IsMatch(q, "football|soccer", RegexOptions.IgnoreCase) ? 1 : q.ToLowerInvariant() == "cricket" ? 0 : -1)) };
        if (wanted != null && Regex.IsMatch(q, "^(scores?|match) off$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE711", Text = "Stop following the match", Kind = "Live scores", Act = Leave };
    }
    // a team's sign: its short name on its colour
    internal static Border Chip(Side s, double w) { bool light = s.Ink.R * .3 + s.Ink.G * .59 + s.Ink.B * .11 > 150; var t = UI.Text(s.Short, w * (s.Short.Length > 3 ? .24 : .30), light ? Mat.S(Color.FromRgb(16, 18, 24)) : Brushes.White, FontWeights.Bold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; Func<double, Color> k = f => Color.FromRgb((byte)Math.Min(255, s.Ink.R * f + 14 * f), (byte)Math.Min(255, s.Ink.G * f + 14 * f), (byte)Math.Min(255, s.Ink.B * f + 14 * f)); return new Border { Width = w, Height = w * .72, CornerRadius = new CornerRadius(w * .2), Background = new LinearGradientBrush(k(1.25), k(.72), 90), BorderBrush = Mat.S(Color.FromArgb(70, 255, 255, 255)), BorderThickness = new Thickness(1), Child = t, VerticalAlignment = VerticalAlignment.Center }; }
}

// The small score on top. Drag it where you like, click it for the match's page, right-click for more.
class ScoreBug : Window
{
    readonly StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; readonly TextBlock foot = UI.Text("", 11, UI.Grey, FontWeights.Normal); readonly Border card; Scores.Match m; bool gone;
    public ScoreBug()
    {
        UI.Overlay(this, true); Title = "Live score"; SizeToContent = SizeToContent.WidthAndHeight; foot.HorizontalAlignment = HorizontalAlignment.Center; foot.TextTrimming = TextTrimming.CharacterEllipsis; foot.MaxWidth = 300; foot.Margin = new Thickness(0, 3, 0, 0); var all = new StackPanel(); all.Children.Add(row); all.Children.Add(foot);
        card = new Border { Child = all, Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(17), Margin = new Thickness(16), BorderThickness = new Thickness(1), BorderBrush = Mat.S(Color.FromArgb(46, 255, 255, 255)), Cursor = Cursors.Hand, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1), Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = .5 } }; Content = card;
        SizeChanged += (s, e) => { double x = Math.Max(0, Math.Min(1, Settings.Num("scores.x", 1))), y = Math.Max(0, Math.Min(1, Settings.Num("scores.y", .94))); Left = Scr.L + x * (Scr.W - ActualWidth); Top = Scr.T + y * (Scr.H - ActualHeight); }; Loaded += (s, e) => { if (Motions.Any) Mat.Pop(card, 0); };   // it grows and shrinks with the score, and stays inside the screen
        card.MouseLeftButtonDown += (s, e) => { double l = Left, t = Top; DragMove(); if (Math.Abs(Left - l) + Math.Abs(Top - t) < 4) { if (m != null && m.Link != null) AppId.Launch(m.Link); return; } Settings.Set("scores.x", Math.Max(0, Math.Min(1, (Left - Scr.L) / Math.Max(1, Scr.W - ActualWidth)))); Settings.Set("scores.y", Math.Max(0, Math.Min(1, (Top - Scr.T) / Math.Max(1, Scr.H - ActualHeight)))); };
        card.MouseRightButtonUp += (s, e) => { e.Handled = true; bool big = Settings.Bool("scores.big", true); var p = System.Windows.Forms.Control.MousePosition; new PopMenu(p.X / Scr.K, p.Y / Scr.K) { Down = true }.Header(m == null ? "Live score" : m.League).Item("\uE7FC", "Other matches", () => App.Open(new ScoresPanel(-1))).Item("\uE7F4", big ? "No big moments" : "Big moments for goals and wins", () => Settings.Set("scores.big", !big)).Item("\uE711", "Stop following", Scores.Leave).Show(); };
        System.Windows.Automation.AutomationProperties.SetName(this, "Live score");
    }
    public void Go() { if (gone) return; gone = true; if (!Motions.Any) { Close(); return; } var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)); a.Completed += (s, e) => Close(); card.BeginAnimation(OpacityProperty, a); }
    // side: who just had their moment; their number jumps and the card glows in their colour
    public void Set(Scores.Match n, Scores.Side side)
    {
        bool cricket = n.A.Score.Contains("/") || n.B.Score.Contains("/") || n.A.Score.Contains("ov") || n.B.Score.Contains("ov"); var was = m; m = n; row.Children.Clear(); Func<Color, byte, Color> c = (k, a) => Color.FromArgb(a, (byte)(k.R * .55 + 8), (byte)(k.G * .55 + 9), (byte)(k.B * .55 + 13)); card.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(c(n.A.Ink, 244), 0), new GradientStop(Color.FromArgb(244, 15, 17, 23), .36), new GradientStop(Color.FromArgb(244, 15, 17, 23), .64), new GradientStop(c(n.B.Ink, 244), 1) }, 0);
        string mid = n.State == "pre" ? n.At.Date == DateTime.Today ? n.At.ToString("t") : n.At.ToString("ddd HH:mm") : n.State == "post" ? "Full time" : cricket ? Scores.Overs(n) : n.Line; if (n.State == "post" && cricket) mid = "Result";
        Action<Scores.Side, string> score = (s, old) => { if (n.State == "pre") return; string v = Scores.Main(s.Score); var t = UI.Text(v.Length == 0 ? "\u2013" : v, 22, UI.White, FontWeights.Bold); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(9, 0, 9, 1); t.RenderTransformOrigin = new Point(.5, .5); row.Children.Add(t); if (old != null && old != v && Motions.Any) { var z = new ScaleTransform(1, 1); t.RenderTransform = z; var a = new DoubleAnimation(1.9, 1, TimeSpan.FromMilliseconds(700)) { EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 5 } }; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a); } };
        row.Children.Add(Scores.Chip(n.A, 44)); score(n.A, was == null ? null : Scores.Main(was.A.Score)); var middle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(n.State == "pre" ? 12 : 3, 0, n.State == "pre" ? 12 : 3, 0) }; if (n.State == "in") middle.Children.Add(new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = Mat.S(Color.FromRgb(0xFF, 0x45, 0x3A)), Margin = new Thickness(0, 1, 5, 0), VerticalAlignment = VerticalAlignment.Center }); middle.Children.Add(UI.Text(mid, 12, UI.White, FontWeights.SemiBold)); row.Children.Add(middle); score(n.B, was == null ? null : Scores.Main(was.B.Score)); row.Children.Add(Scores.Chip(n.B, 44));
        foot.Text = cricket || n.State == "pre" ? n.State == "pre" ? n.A.Name + " \u2013 " + n.B.Name : n.Line == "Live" ? "" : n.Line : ""; foot.Visibility = foot.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; card.ToolTip = n.League + "\n" + n.A.Name + " \u2013 " + n.B.Name;
        if (side == null || !Motions.Any) return; var sh = new DropShadowEffect { Color = side.Ink, BlurRadius = 34, ShadowDepth = 0, Opacity = 1 }; card.Effect = sh; var back = new ColorAnimation(Colors.Black, TimeSpan.FromSeconds(6)) { BeginTime = TimeSpan.FromSeconds(2) }; sh.BeginAnimation(DropShadowEffect.ColorProperty, back); var jump = new DoubleAnimation(1.14, 1, TimeSpan.FromMilliseconds(800)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 6 } }; card.RenderTransform = new ScaleTransform(1, 1); card.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, jump); card.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, jump);
    }
}

class ScoresPanel : DropPanel
{
    readonly WrapPanel tabs = new WrapPanel(); readonly StackPanel list = new StackPanel(); int on, asked; readonly DispatcherTimer again = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; internal static List<Scores.Match> Pretend;   // for pictures and tests: nothing is asked
    public ScoresPanel(int kind) : base(470)
    {
        Title = "Live scores"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("Live scores")); Body.Children.Add(tabs); Body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 440, MinHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 6, 0, 0) });
        on = kind >= 0 ? kind : Math.Max(0, Math.Min(Scores.Kinds.Length - 1, (int)Settings.Num("scores.tab", 0))); again.Tick += (s, e) => Ask(true); Closed += (s, e) => again.Stop(); again.Start(); Pick(on);
    }
    void Pick(int k) { on = k; Settings.Set("scores.tab", k); tabs.Children.Clear(); for (int i = 0; i < Scores.Kinds.Length; i++) { int n = i; var b = Kit.Pill(Scores.Kinds[i][0], () => Pick(n)); b.Background = n == on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = n == on ? UI.OnAccent : UI.White; tabs.Children.Add(b); } Note("Looking\u2026"); Ask(false); }
    void Note(string s) { list.Children.Clear(); var t = UI.Text(s, 13, UI.Grey, FontWeights.Normal); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 6, 4, 0); list.Children.Add(t); }
    async void Ask(bool quiet)
    {
        int mine = ++asked; List<Scores.Match> l; if (Pretend != null || Soak.On) l = Pretend ?? Enumerable.Range(0, 4).Select(Scores.Sample).ToList(); else try { l = await Scores.Get(Scores.Kinds[on][1]); } catch (Exception e) { App.Log("scores: " + e.Message); if (mine == asked && !quiet) Note("No answer. Are you online?"); return; }
        if (mine != asked) return; if (l.Count == 0) { Note("No matches here at the moment"); return; } list.Children.Clear(); int i = 0; string league = null;
        foreach (var x in l.Take(40))
        {
            var m = x; if (m.League != league) { league = m.League; var h = UI.Text(league, 11.5, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(6, i == 0 ? 2 : 8, 0, 5); list.Children.Add(h); }
            var d = new DockPanel { Margin = new Thickness(12, 9, 12, 9) }; bool live = m.State == "in", mineToo = Scores.Follows(m.Id); string when = live ? m.Line.Length > 0 && m.Line.Length < 12 ? m.Line : "Live" : m.State == "post" ? "Ended" : m.At.Date == DateTime.Today ? m.At.ToString("t") : m.At.ToString("ddd d MMM"); var side = new StackPanel { Width = 74, VerticalAlignment = VerticalAlignment.Center }; var w = UI.Text(when, 12, live ? Mat.S(Color.FromRgb(0xFF, 0x5B, 0x50)) : UI.Grey, FontWeights.SemiBold); w.HorizontalAlignment = HorizontalAlignment.Right; side.Children.Add(w); if (m.State != "post") { var f = UI.Text(mineToo ? "Following" : "Follow", 11.5, UI.Accent, FontWeights.SemiBold); f.HorizontalAlignment = HorizontalAlignment.Right; f.Margin = new Thickness(0, 4, 0, 0); side.Children.Add(f); } DockPanel.SetDock(side, Dock.Right); d.Children.Add(side);
            var two = new StackPanel(); foreach (var s in new[] { m.A, m.B }) { var r = new DockPanel { Margin = new Thickness(0, s == m.B ? 6 : 0, 0, 0) }; var c = Scores.Chip(s, 34); DockPanel.SetDock(c, Dock.Left); r.Children.Add(c); var p = UI.Text(m.State == "pre" ? "" : s.Score, 13.5, UI.White, FontWeights.Bold); p.VerticalAlignment = VerticalAlignment.Center; p.Margin = new Thickness(8, 0, 4, 0); p.MaxWidth = 170; p.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel.SetDock(p, Dock.Right); r.Children.Add(p); var t = UI.Text(s.Name, 13.5, UI.White, s.Won ? FontWeights.Bold : FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(9, 0, 0, 0); r.Children.Add(t); two.Children.Add(r); } d.Children.Add(two);
            var card = UI.Clickable(d, 14, () => { if (Scores.Follows(m.Id)) { Scores.Leave(); Ask(true); } else if (m.State == "post") { if (m.Link != null) { Close(); AppId.Launch(m.Link); } } else { Scores.Follow(Scores.Kinds[on][1], m); Close(); } }, m.State == "post" ? m.Line : m.Line.Length > 9 ? m.Line : null); card.Background = UI.Tile; card.Margin = new Thickness(0, 0, 6, 6); list.Children.Add(card); if (!quiet && Motions.Any && i < 9) Mat.Pop(card, i * 34); i++;
        }
    }
}
