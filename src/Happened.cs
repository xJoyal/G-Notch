using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// "what happened": black screens, driver resets, crashes and freezes of the last seven days in plain words, out of Windows' own event log and G-Notch's.
class Happened : DropPanel
{
    internal class Ev { public DateTime At; public string Kind, Who = "", Called = "", Of = ""; }   // Called: the program's own name; Of: what it is only a part of
    const int Days = 7;
    readonly TextBlock head = UI.Text("Reading\u2026", 26, UI.White, FontWeights.Light), under = UI.Text("Windows keeps a diary of everything that goes wrong.", 12.5, UI.Grey, FontWeights.Normal); readonly StackPanel rows = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
    public Happened(List<Ev> made = null) : base(430)
    {
        Title = "What happened"; Body.Children.Add(Kit.Title("What happened?")); head.TextWrapping = under.TextWrapping = TextWrapping.Wrap; Body.Children.Add(head); Body.Children.Add(under); Body.Children.Add(rows); if (made != null) { Show(made, false); return; }
        Task.Run(() => Look()).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null) { App.Log("what happened: " + t.Exception.GetBaseException().Message); head.Text = "Windows didn't say"; return; } if (IsLoaded) Show(t.Result, Motions.Any); })));
    }
    void Show(List<Ev> e, bool move)
    {
        var l = Judge(e, DateTime.Now, BusyApp.Name); head.Text = l.Count == 0 ? "Nothing went wrong" : l.Count == 1 ? "One thing went wrong" : l.Count + " things went wrong"; under.Text = "In the last seven days. Read on this PC, sent nowhere."; SlowPanel.Cards(rows, l, move, this);
    }
    static string When(DateTime at, DateTime now) { int d = (now.Date - at.Date).Days; return (d == 0 ? "today" : d == 1 ? "yesterday" : at.ToString("dddd", CultureInfo.CurrentCulture)) + " at " + at.ToString("t", CultureInfo.CurrentCulture); }
    // one card for each thing, however often it came. Pure: the panel draws it, the test asks it
    internal static List<SlowPanel.Find> Judge(List<Ev> all, DateTime now, Func<string, string> name)
    {
        var l = new List<SlowPanel.Find>(); foreach (var g in all.Where(e => now - e.At < TimeSpan.FromDays(Days)).GroupBy(e => e.Kind + "|" + e.Who.ToLowerInvariant()))
        {
            var at = new List<DateTime>(); foreach (var t in g.Select(e => e.At).OrderBy(t => t)) if (at.Count == 0 || t - at[at.Count - 1] > TimeSpan.FromMinutes(1)) at.Add(t);   // a driver writes several lines for one fall
            string kind = g.First().Kind, of = g.Select(e => e.Of).FirstOrDefault(x => x.Length > 0) ?? "", own = g.Select(e => e.Called).FirstOrDefault(x => x.Length > 0) ?? "", who = of.Length > 0 ? "A part of " + of : own.Length > 0 ? own : g.First().Who.Length == 0 ? "" : name(g.First().Who), last = (at.Count > 1 ? "Last " : "") + When(at[at.Count - 1], now), times = at.Count == 1 ? "" : at.Count == 2 ? " twice" : " " + at.Count + " times"; last = char.ToUpper(last[0]) + last.Substring(1) + ". "; string title, says; double w; string glyph = "\uE7BA";
            switch (kind)
            {
                case "blue": title = "Windows stopped with a blue screen" + times; says = last + "Often a driver, seldom the memory."; w = 6; break;
                case "off": title = "The PC went off without shutting down" + times; says = last + "The power button held down, an empty battery, or it hung so hard that nothing else helped."; w = 5; break;
                case "driver": title = "The graphics driver stopped" + times; says = last + "Windows starts it again, and until then the screen is black or stands still." + (at.Count > 2 ? " So often, a newer driver from the maker of the graphics card is worth a try." : ""); w = 4.5; glyph = "\uE7F4"; break;
                case "black": title = "The screen was black" + times; says = last + "G-Notch wrote down what lay on it."; w = 4.4; glyph = "\uE7F4"; break;
                case "hardware": title = "A part of the PC reported a fault" + times; says = last + "If it comes back, have it looked at, and keep a copy of your files."; w = 4.2; break;
                case "disk": title = "The drive had trouble" + times; says = last + "Keep a copy of your files."; w = 4.6; glyph = "\uEDA2"; break;
                case "crash": title = who + " ended by itself" + times; says = last + (of.Length > 0 ? "It works in the background and starts again when it is needed." : "Whatever was not saved in it is gone."); w = (of.Length > 0 ? 1.2 : 2) + Math.Min(1.5, at.Count * .1); glyph = "\uE711"; break;
                case "hang": title = who + " stopped answering" + times; says = last + "It was closed after that."; w = 1.5 + Math.Min(1, at.Count * .1); glyph = "\uE916"; break;
                default: title = "G-Notch stood still" + times; says = last + "For a moment, in " + g.First().Who + "."; w = 1; glyph = "\uE916"; break;
            }
            l.Add(new SlowPanel.Find { Glyph = glyph, Title = title, Says = says, Weight = w });
        }
        return l.OrderByDescending(f => f.Weight).Take(7).ToList();
    }
    static List<Ev> Look()
    {
        const string since = "TimeCreated[timediff(@SystemTime) <= 604800000]"; var l = new List<Ev>();
        Read("System", "*[System[(Provider[@Name='nvlddmkm' or @Name='Display' or @Name='amdkmdag' or @Name='amdwddmg'] or (Provider[@Name='Microsoft-Windows-WHEA-Logger' or @Name='disk'] and (Level=1 or Level=2)) or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41)) and " + since + "]]", r =>
        {
            string p = r.ProviderName; var v = r.Properties; if (p.EndsWith("Kernel-Power")) return new Ev { Kind = v.Count > 0 && Convert.ToInt64(v[0].Value, CultureInfo.InvariantCulture) != 0 ? "blue" : "off" }; return new Ev { Kind = p == "disk" ? "disk" : p.EndsWith("WHEA-Logger") ? "hardware" : "driver" };
        }, l);
        string me = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
        Read("Application", "*[System[(Provider[@Name='Application Error'] and EventID=1000 or Provider[@Name='Application Hang'] and EventID=1002) and " + since + "]]", r =>
        {
            var v = r.Properties; if (v.Count == 0) return null; string exe = Convert.ToString(v[0].Value); bool hang = r.Id == 1002; string path = v.Select(x => x.Value as string ?? "").FirstOrDefault(x => x.Contains(":\\") && x.EndsWith(exe, StringComparison.OrdinalIgnoreCase)) ?? "";
            if (path.IndexOf("\\Temp\\", StringComparison.OrdinalIgnoreCase) >= 0 || exe.Equals(Path.GetFileName(me), StringComparison.OrdinalIgnoreCase) && path.Length > 0 && !path.Equals(me, StringComparison.OrdinalIgnoreCase)) return null; var ev = new Ev { Kind = hang ? "hang" : "crash", Who = Path.GetFileNameWithoutExtension(exe) };
            try { if (File.Exists(path)) { var i = System.Diagnostics.FileVersionInfo.GetVersionInfo(path); Names(ev, i.ProductName, i.FileDescription); } } catch (Exception) { } return ev;
        }, l);
        try { l.AddRange(Own(Settings.Text(App.LogFile).Split('\n'))); } catch (Exception e) { App.Log("what happened: " + e.Message); } return l;
    }
    // "FileCoAuth" says nothing to anybody: it is a part of Microsoft OneDrive. A program that is called like its product keeps its own name
    internal static void Names(Ev e, string product, string says)
    {
        product = Regex.Replace(product ?? "", "[\u00AE\u2122]", "").Trim(); says = (says ?? "").Trim(); string exe = e.Who.ToLowerInvariant(); bool windows = product.IndexOf("Operating System", StringComparison.OrdinalIgnoreCase) >= 0;
        Func<string, bool> like = s => Regex.Matches(s.ToLowerInvariant(), "[a-z0-9]{3,}").Cast<Match>().Any(m => m.Value != "microsoft" && m.Value != "windows" && exe.Contains(m.Value)) || Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "").StartsWith(exe);
        if (product.Length > 0 && !windows && (!like(product) && !like(says) || Regex.IsMatch(exe, "subprocess|helper|crash|update|service|broker"))) e.Of = product; else if (says.Length > 0 && says.Length < 34) e.Called = says;
    }
    static void Read(string log, string query, Func<EventRecord, Ev> take, List<Ev> to)
    {
        try { using (var r = new EventLogReader(new EventLogQuery(log, PathType.LogName, query) { ReverseDirection = true })) for (int n = 0; n < 400; n++) using (var e = r.ReadEvent()) { if (e == null) break; Ev v; try { v = take(e); } catch (Exception) { continue; } if (v == null || e.TimeCreated == null) continue; v.At = e.TimeCreated.Value; to.Add(v); } }
        catch (Exception e) { App.Log("what happened: " + log + ", " + e.Message); }
    }
    // the lines of G-Notch's own log that tell of a black screen or a freeze
    internal static IEnumerable<Ev> Own(IEnumerable<string> lines)
    {
        foreach (var s in lines)
        {
            var m = Regex.Match(s, @"^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d) (black screen: black although|froze for \d+ ms: )(.*)"); DateTime at; if (!m.Success || m.Groups[3].Value.Contains("Freezes.Slowly") || !DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) continue;
            bool black = m.Groups[2].Value[0] == 'b'; yield return new Ev { At = at, Kind = black ? "black" : "froze", Who = black ? "" : Regex.Replace(m.Groups[3].Value.Trim(), @"\+?<.*| \(\w+\)$|^timer ", "") };
        }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, @"^(what (?:just )?happened|what went wrong|(?:why (?:was|is|did) )?(?:my |the )?(?:screen (?:was |is |go |went )?black|black ?screens?)|crashes|errors)\??$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE7BA", Text = "What happened?", Kind = "Black screens, crashes and freezes of the last seven days", Act = () => App.Open(new Happened()) }; }

    internal static List<Ev> Sample() { var d = new DateTime(2026, 12, 26, 9, 0, 0); return new List<Ev> { new Ev { At = d.AddHours(-15), Kind = "driver" }, new Ev { At = d.AddHours(-15).AddSeconds(8), Kind = "driver" }, new Ev { At = d.AddDays(-3), Kind = "driver" }, new Ev { At = d.AddHours(-14.8), Kind = "off" }, new Ev { At = d.AddDays(-2), Kind = "crash", Who = "photos" }, new Ev { At = d.AddDays(-20), Kind = "blue" } }; }
    internal static void Test(Action<string, bool> check)
    {
        var l = Judge(Sample(), new DateTime(2026, 12, 26, 9, 0, 0), s => s); check("what happened: one card for each thing, the worst first, old ones left out", l.Count == 3 && l[0].Title == "The PC went off without shutting down" && l[1].Title == "The graphics driver stopped twice" && l[2].Title == "photos ended by itself" && l[1].Says.StartsWith("Last yesterday at"));
        Func<string, string, string, string> nm = (exe5, pr5, sa5) => { var e5 = new Ev { Who = exe5 }; Names(e5, pr5, sa5); return e5.Of + "|" + e5.Called; };
        check("what happened: helpers are named after what they belong to", nm("FileCoAuth", "Microsoft OneDrive", "Microsoft OneDriveFile Co-Authoring Executable") == "Microsoft OneDrive|" && nm("chrome", "Google Chrome", "Google Chrome") == "|Google Chrome" && nm("EACefSubProcess", "EA", "EA") == "EA|" && nm("explorer", "Microsoft\u00AE Windows\u00AE Operating System", "Windows Explorer") == "|Windows Explorer" && nm("pic", "", " ") == "|" && Judge(new List<Ev> { new Ev { At = new DateTime(2026, 12, 26, 8, 0, 0), Kind = "crash", Who = "FileCoAuth", Of = "Microsoft OneDrive" } }, new DateTime(2026, 12, 26, 9, 0, 0), s => s)[0].Title == "A part of Microsoft OneDrive ended by itself");
        var o = Own(new[] { "2026-12-26 01:00:00 froze for 700 ms: timer News+<>c.<Go>b__1", "2026-12-26 01:00:00 froze for 569 ms: Freezes.Slowly (Normal)", "2026-12-26 02:00:00 black screen: black although an app is open. Memory 60%", "black screen", "2026-12-26 02:00:00 black screen: the recorder" }).ToList(); check("what happened: reads G-Notch's own notes", o.Count == 2 && o[0].Kind == "froze" && o[0].Who == "News" && o[1].Kind == "black");
        var t = Task.Run(() => Look()); check("what happened: Windows' diary can be read (" + (t.Wait(9000) ? t.Result.Count + " lines" : "too slow") + ")", t.IsCompleted && t.Exception == null); check("what happened: asked in many ways", new[] { "what happened", "What happened?", "black screen", "why was my screen black", "crashes" }.All(q => Say(q).Any()) && !Say("what").Any() && !Say("black").Any());
    }
}
