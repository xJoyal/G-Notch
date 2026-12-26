using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Bookmarks in time: "bookmark why the sign flips" keeps this moment of the playing lecture, video or song, "bookmarks" lists them, a click jumps there.
// Kept in data\bookmarks.txt, for each title: seconds and your words. They stay on this PC.
static class TimeMarks
{
    public class Mark { public string Of, Text; public double At; }
    const int Most = 1000; static List<Mark> all; public static event Action Changed;
    static string FilePath { get { return Path.Combine(Settings.DataDir, "bookmarks.txt"); } }
    static string Plain(string s) { return Regex.Replace(s ?? "", @"\s+", " ").Trim(); }
    internal static string Key(string title, string artist) { return Plain(title) + " \u00B7 " + Plain(artist); }
    static List<Mark> All { get { if (all == null) all = Read(Settings.Lines(FilePath)); return all; } }
    internal static List<Mark> Read(IEnumerable<string> lines)
    {
        var l = new List<Mark>(); double at; foreach (var s in lines) { var p = s.Split('\t'); if (p.Length == 3 && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out at) && at >= 0 && at < 1e6) l.Add(new Mark { At = at, Of = p[1], Text = p[2] }); } return l;
    }
    internal static string[] Lines(IEnumerable<Mark> l) { return l.Select(m => m.At.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + m.Of + "\t" + m.Text).ToArray(); }
    public static List<Mark> Now { get { if (!Media.HasSession) return new List<Mark>(); string k = Key(Media.Title, Media.Artist); return All.Where(m => m.Of == k).OrderBy(m => m.At).ToList(); } }
    static void Save() { try { Settings.Write(FilePath, Lines(All)); } catch (Exception e) { App.Log("bookmarks: " + e.Message); Osd.Show("\uE7BA", "Couldn't save the bookmark", -1); } Changed.Each(); }
    // the moment you began to type, not the one when your note was done: held while the word stands in the command bar
    static double begun = -1; static DateTime typed; static string of = "";
    internal static double Begin(double now, string key, DateTime at) { if (begun < 0 || key != of || at - typed > TimeSpan.FromSeconds(20) || now < begun) begun = now; of = key; typed = at; return begun; }
    static double Moment() { return Media.HasSession && Media.Duration > TimeSpan.Zero ? Begin(Media.LivePosition().TotalSeconds, Key(Media.Title, Media.Artist), DateTime.UtcNow) : 0; }
    public static void Add(string text, double at = -1)
    {
        if (!Media.HasSession) { Osd.Show("\uE734", "Nothing is playing", -1); return; } if (Media.Duration <= TimeSpan.Zero) { Osd.Show("\uE734", "This player doesn't say where it is", -1); return; }
        if (at < 0) at = Math.Max(0, Media.LivePosition().TotalSeconds); begun = -1; All.Add(new Mark { At = at, Of = Key(Media.Title, Media.Artist), Text = Plain(text) }); if (All.Count > Most) All.RemoveAt(0); Osd.Show("\uE734", "Bookmark at " + SongLoop.Clock(at), -1); Save();
    }
    // from this bookmark to the next one, or fifteen seconds after the last
    internal static double Until(List<Mark> l, Mark m) { var next = l.Where(x => x.At >= m.At + 1).Select(x => x.At).DefaultIfEmpty(m.At + 15).Min(); return next; }
    public static void Remove(Mark m) { if (All.Remove(m)) Save(); }

    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(my |show )?(bookmarks|time ?marks)$", RegexOptions.IgnoreCase)) { int n = Now.Count; yield return new Orders.Order { Glyph = "\uE734", Text = "Bookmarks", Kind = n == 0 ? "None in what is playing yet" : n == 1 ? "One in what is playing" : n + " in what is playing", Act = () => App.Open(new MarksPanel()) }; yield break; }
        var m = Regex.Match(q, @"^bookmark(?: (?:here|this|now)| (.{1,200}))?$", RegexOptions.IgnoreCase); if (!m.Success) { foreach (var f in Find(All, q)) { var one = f; yield return new Orders.Order { Glyph = "\uE734", Text = one.Text, Kind = "Bookmark at " + SongLoop.Clock(one.At) + " in " + Name(one.Of), Act = () => Go(one) }; } yield break; } double at = Moment(); yield return new Orders.Order { Glyph = "\uE734", Text = Media.HasSession && Media.Duration > TimeSpan.Zero ? "Bookmark at " + SongLoop.Clock(at) : "Bookmark this moment", Kind = m.Groups[1].Length > 0 ? m.Groups[1].Value : "Of what is playing. Add a word to know why", Act = () => Add(m.Groups[1].Value, at) };
    }
    // your words found again from any lecture, the newest first
    internal static List<Mark> Find(List<Mark> l, string q) { return q.Trim().Length < 4 ? new List<Mark>() : l.Where(m => m.Text.IndexOf(q.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).Reverse().Take(3).ToList(); }
    static string Name(string of) { int i = of.LastIndexOf(" \u00B7 "); return i > 0 ? of.Substring(0, i) : of; }
    // it plays: jump. Otherwise your browser looks for the video, and the moment is said, so you can go there
    static void Go(Mark m)
    {
        if (Media.HasSession && Key(Media.Title, Media.Artist) == m.Of) { Media.Seek(TimeSpan.FromSeconds(m.At)); return; }
        try { System.Diagnostics.Process.Start("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(Lyrics.Whole(m.Of.Replace(" \u00B7 ", " ")))); Osd.Show("\uE734", "It is at " + SongLoop.Clock(m.At), -1); } catch (Exception e) { App.Log("bookmarks: " + e.Message); }
    }
    internal static void Test(Action<string, bool> check)
    {
        var l = Read(new[] { "61.5\tA \u00B7 B\twhy the sign flips", "x\tA\tB", "5\tA", "", "-1\tA\tB", "2\tA \u00B7 B\t" }); check("bookmarks: kept and read back, broken lines skipped", l.Count == 2 && l[0].At == 61.5 && l[0].Text == "why the sign flips" && Read(Lines(l)).Count == 2 && Key(" A\tb ", "C\nd") == "A b \u00B7 C d");
        var fs = Sample(); check("bookmarks: found by their words", Find(fs, "WHY the").Count == 1 && Find(fs, "the").Count == 0 && Find(fs, "triangles")[0].At == 1590 && Find(fs, "nothing like it").Count == 0 && Name("A \u00B7 B \u00B7 C") == "A \u00B7 B");
        var u = Sample(); check("bookmarks: repeats to the next one, or fifteen seconds", Until(u, u[0]) == 754 && Until(u, u[3]) == 3740);
        var d = new DateTime(2026, 12, 26); begun = -1; bool same = Begin(100, "a", d) == 100 && Begin(108, "a", d.AddSeconds(8)) == 100 && Begin(140, "a", d.AddSeconds(40)) == 140 && Begin(5, "b", d.AddSeconds(41)) == 5; begun = -1; check("bookmarks: the moment you began to type", same);
        { var w = new MarksPanel(Sample()); var tab = new List<string>(); Action<DependencyObject> look = null; look = o => { var t = o as Tap; if (t != null && t.Focusable) tab.Add(Hands.NameOf(t)); foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) look(c); }; look(w); check("bookmarks: each can be reached and heard without a mouse", tab.Contains("12:34, Why the sign flips") && tab.Count(x => x == "Remove") == 4 && tab.Count(x => x.StartsWith("Repeat")) == 4); App.Drop(w); }
        Func<string, int> n = q => Say(q).Count(); check("bookmarks: the words for them", n("bookmark") == 1 && n("bookmark here") == 1 && n("bookmark why the sign flips") == 1 && n("bookmarks") == 1 && n("my bookmarks") == 1 && n("bookmarked") == 0 && n("book a flight") == 0);
    }
    internal static List<Mark> Sample() { return new List<Mark> { new Mark { At = 42, Text = "" }, new Mark { At = 754, Text = "Why the sign flips" }, new Mark { At = 1590, Text = "Comes in the exam: the proof with the two triangles, learn the picture too" }, new Mark { At = 3725, Text = "Homework" } }; }
}

class MarksPanel : DropPanel
{
    readonly StackPanel rows = new StackPanel(); readonly List<TimeMarks.Mark> made;
    public MarksPanel(List<TimeMarks.Mark> made = null) : base(400)
    {
        this.made = made; Title = "Bookmarks"; Body.Children.Add(Kit.Title(Title)); Body.Children.Add(rows); Fill(); if (made != null) return; TimeMarks.Changed += Fill; Closed += (s, e) => TimeMarks.Changed -= Fill;
    }
    void Fill()
    {
        rows.Children.Clear(); var l = made ?? TimeMarks.Now; var t = UI.Text(made != null ? "Linear algebra, lecture 7" : Media.HasSession ? Media.Title : "Nothing is playing", 14, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(2, 0, 2, 10); rows.Children.Add(t);
        foreach (var x in l)
        {
            var m = x; var time = UI.Text(SongLoop.Clock(m.At), 13.5, UI.Accent, FontWeights.SemiBold); time.Width = 62; time.VerticalAlignment = VerticalAlignment.Center; var say = UI.Text(m.Text.Length > 0 ? m.Text : "Bookmark", 13, m.Text.Length > 0 ? UI.White : UI.Grey, FontWeights.Normal); say.TextWrapping = TextWrapping.Wrap; say.TextTrimming = TextTrimming.None; say.VerticalAlignment = VerticalAlignment.Center;
            var off = UI.IconButton("\uE711", 11, () => TimeMarks.Remove(m), "Remove"); DockPanel.SetDock(off, Dock.Right); DockPanel.SetDock(time, Dock.Left); var loop = UI.IconButton("\uE8ED", 12, () => SongLoop.Start(m.At, TimeMarks.Until(l, m)), "Repeat from here to the next one"); DockPanel.SetDock(loop, Dock.Right); var d = new DockPanel { Children = { off, loop, time, say } };
            var b = UI.Clickable(d, 14, () => { if (made == null) Media.Seek(TimeSpan.FromSeconds(m.At)); }, "Jump there"); b.Background = UI.Tile; b.Padding = new Thickness(14, 8, 6, 8); b.Margin = new Thickness(0, 0, 0, 6); System.Windows.Automation.AutomationProperties.SetName(b, SongLoop.Clock(m.At) + ", " + (m.Text.Length > 0 ? m.Text : "Bookmark")); rows.Children.Add(b);
        }
        if (l.Count == 0) { var none = UI.Text("While something plays, type \u201Cbookmark\u201D in the command bar, with a word or two if you like. A click here jumps back to it.", 12.5, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; none.TextTrimming = TextTrimming.None; none.Margin = new Thickness(2, 0, 2, 12); rows.Children.Add(none); }
        var foot = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; if (made != null || Media.HasSession && Media.Duration > TimeSpan.Zero) foot.Children.Add(Kit.Pill("Bookmark now", () => TimeMarks.Add(""))); if (l.Count > 0) foot.Children.Add(Kit.Pill("Copy as text", () => { try { Clipboard.SetText(string.Join(Environment.NewLine, l.Select(m => SongLoop.Clock(m.At) + "  " + m.Text))); Osd.Show("\uE8C8", "Copied", -1); } catch (System.Runtime.InteropServices.ExternalException) { Osd.Show("\uE7BA", "Another program holds the clipboard", -1); } })); rows.Children.Add(foot);
    }
}

// The bookmarks as dots on the song's line
class MarkDots : FrameworkElement
{
    string shown = "";
    public MarkDots() { IsHitTestVisible = false; LoopMark.WhenDyed(this); TimeMarks.Changed += InvalidateVisual; Media.Changed += () => { string k = Media.Title + "\n" + Media.Artist + Media.Duration.Ticks; if (k != shown) { shown = k; InvalidateVisual(); } }; }
    protected override void OnRender(DrawingContext g) { double all = Media.Duration.TotalSeconds; if (all <= 0 || ActualWidth <= 0) return; foreach (var m in TimeMarks.Now) if (m.At <= all) g.DrawEllipse(LoopMark.Ink, new Pen(LoopMark.Tint ?? UI.Accent, 1.5), new Point(ActualWidth * m.At / all, ActualHeight / 2 - 8), 2.4, 2.4); }
}
