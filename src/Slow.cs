using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// "why slow": looks for three seconds and names, in plain words, only what really holds this PC back, the worst first.
class SlowPanel : DropPanel
{
    internal class App_ { public string Exe; public double Now, Ever; public TimeSpan For; public long Mem; public int Times = 1; }   // Now, Ever: processor cores it keeps busy, these seconds and on average since it started
    internal class Facts { public List<App_> Apps = new List<App_>(); public double Memory, Total, Free = 999; public string Drive = "C:"; public TimeSpan Up; public bool Saver; public int Startup; }
    internal class Find { public string Glyph, Title, Says, Button, Exe; public double Weight; public Action Do; }

    static string Long(TimeSpan t) { return t.TotalDays >= 2 ? Math.Floor(t.TotalDays) + " days" : t.TotalHours >= 2 ? Math.Floor(t.TotalHours) + " hours" : Math.Max(1, Math.Round(t.TotalMinutes)) + " minutes"; }
    // what to say about a PC. Pure: the panel draws it, the test asks it
    internal static List<Find> Judge(Facts f, Func<string, string> name)
    {
        var l = new List<Find>();
        foreach (var a in f.Apps.Where(a => a.Now >= .5).OrderByDescending(a => a.Now).Take(3))
        {
            bool always = a.Ever >= .5 && a.For.TotalHours >= 1, again = BusyApp.Again(a.Exe); string n = name(a.Exe); var one = a;
            l.Add(new Find { Glyph = "\uE950", Exe = a.Exe, Weight = 3 + a.Now, Title = n + " keeps " + (a.Now < 1.5 ? "a processor core" : Math.Round(a.Now) + " processor cores") + " busy", Says = always ? "Almost without a break for " + Long(a.For) + (again ? ". It probably hangs; a new start helps and touches no file" : "") : "Right now. That can be normal while it works on something", Button = again ? "Restart it" : always ? "Look" : "Say when done", Do = again ? (Action)(() => BusyApp.Restart(one.Exe, n)) : always ? (Action)(() => App.Open(new BgApps())) : () => WhenDone.Watch(one.Exe, n) });
        }
        foreach (var a in f.Apps.Where(a => a.Times >= 150).OrderByDescending(a => a.Times).Take(2)) l.Add(new Find { Glyph = "\uE8C8", Weight = 4, Title = name(a.Exe) + " runs " + a.Times + " times", Says = "Together " + BgApps.Size(a.Mem) + ". Something probably starts it over and over", Button = "Task Manager", Do = () => System.Diagnostics.Process.Start("taskmgr.exe") });
        var big = f.Apps.OrderByDescending(a => a.Mem).FirstOrDefault(); if (f.Memory >= .85) l.Add(new Find { Glyph = "\uE9F5", Weight = f.Memory >= .93 ? 6 : 3, Title = "Memory is " + Math.Round(f.Memory * 100) + "% full", Says = big == null ? "Close what you don't need" : name(big.Exe) + " holds the most, " + BgApps.Size(big.Mem), Button = "Free some", Do = Optimize.Order });
        if (f.Free < 15) l.Add(new Find { Glyph = "\uEDA2", Weight = f.Free < 5 ? 5 : 2, Title = "Drive " + f.Drive + " is nearly full", Says = Math.Round(f.Free, 1) + " GB left. Windows needs room to work", Button = "What takes it", Do = () => App.Open(new SpacePanel()) });
        if (f.Saver) l.Add(new Find { Glyph = "\uEBC0", Weight = 2.5, Title = "Battery saver is on", Says = "Windows holds everything back until you plug in", Button = "Settings", Do = () => WinTools.Page("batterysaver") });
        if (f.Up.TotalDays >= 7) l.Add(new Find { Glyph = "\uE7E8", Weight = 1.5, Title = "On for " + Long(f.Up), Says = "Choose Restart in the Start menu. Shutting down does not clear everything", Button = null });
        if (f.Startup >= 12) l.Add(new Find { Glyph = "\uE768", Weight = 1, Title = f.Startup + " apps start with Windows", Says = "Fewer make the PC ready sooner", Button = "Choose", Do = () => App.Open(new StartupPanel()) });
        return l.OrderByDescending(x => x.Weight).ToList();
    }
    internal static List<App_> Apps(List<BgApps.Proc> was, List<BgApps.Proc> now, double seconds, int session, DateTime at)
    {
        var old = was.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First()); return now.Where(p => p.Session == session && p.Name != null).GroupBy(p => Regex.Replace(p.Name, @"\.exe$", "", RegexOptions.IgnoreCase).ToLowerInvariant()).Where(g => g.Key != "germunotch" && g.Key != "taskmgr").Select(g =>
        {
            double cores = 0; BgApps.Proc main = null; foreach (var p in g) { BgApps.Proc o; if (seconds > 0 && old.TryGetValue(p.Id, out o) && o.Created == p.Created) cores += Math.Max(0, (p.Cpu - o.Cpu).TotalSeconds) / seconds; if (main == null || p.Cpu > main.Cpu) main = p; }
            var life = at - DateTime.FromFileTimeUtc(Math.Max(0, main.Created)); return new App_ { Exe = g.Key, Now = cores, Ever = life.TotalSeconds < 1 ? 0 : main.Cpu.TotalSeconds / life.TotalSeconds, For = life, Mem = g.Sum(p => p.Mem), Times = g.Count() };
        }).ToList();
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    internal static Facts Look()
    {
        int me; using (var self = System.Diagnostics.Process.GetCurrentProcess()) me = self.SessionId; var was = BgApps.Proc.All(); var w = System.Diagnostics.Stopwatch.StartNew(); System.Threading.Thread.Sleep(3000); var m = new Microsoft.VisualBasic.Devices.ComputerInfo();
        var f = new Facts { Apps = Apps(was, BgApps.Proc.All(), w.Elapsed.TotalSeconds, me, DateTime.UtcNow), Memory = 1 - (double)m.AvailablePhysicalMemory / m.TotalPhysicalMemory, Up = TimeSpan.FromMilliseconds(GetTickCount64()), Saver = Osd.Saver };
        try { var d = new System.IO.DriveInfo(Environment.GetFolderPath(Environment.SpecialFolder.Windows).Substring(0, 2)); f.Drive = d.Name.TrimEnd('\\'); f.Free = d.AvailableFreeSpace / 1073741824.0; } catch (Exception e) { App.Log("why slow: " + e.Message); }
        try { f.Startup = StartupPanel.Running(); } catch (Exception e) { App.Log("why slow: " + e.Message); } return f;
    }

    readonly TextBlock head = UI.Text("Looking\u2026", 26, UI.White, FontWeights.Light), under = UI.Text("Three seconds, then you know.", 12.5, UI.Grey, FontWeights.Normal); readonly StackPanel rows = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
    public SlowPanel(Facts made = null) : base(430)
    {
        Title = "Why slow"; Body.Children.Add(Kit.Title("Why is it slow?")); head.TextWrapping = under.TextWrapping = TextWrapping.Wrap; Body.Children.Add(head); Body.Children.Add(under); Body.Children.Add(rows); if (made != null) { Show(made, false); return; }
        Task.Run(() => Look()).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null) { App.Log("why slow: " + t.Exception.GetBaseException().Message); head.Text = "Windows didn't say"; return; } if (IsLoaded) Show(t.Result, Motions.Any); })));
    }
    void Show(Facts f, bool move_)
    {
        var l = Judge(f, BusyApp.Name); double busy = Math.Min(1, f.Apps.Sum(a => a.Now) / Environment.ProcessorCount); head.Text = l.Count == 0 ? "Nothing holds it back" : l.Count == 1 ? "One thing holds it back" : l.Count + " things hold it back";
        under.Text = "Processor " + Math.Round(busy * 100) + "%, memory " + Math.Round(f.Memory * 100) + "%, " + Math.Round(f.Free) + " GB free on " + f.Drive; Cards(rows, l, move_, this);
    }
    internal static void Cards(StackPanel rows, List<Find> l, bool move_, Window from)
    {
        int i = 0; foreach (var x in l)
        {
            var one = x; var d = new DockPanel { Margin = new Thickness(14, 12, 10, 12) }; var g = UI.Glyph(x.Glyph, 18, UI.Accent); g.Margin = new Thickness(0, 0, 14, 0); g.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(g, Dock.Left); d.Children.Add(g);
            if (x.Button != null) { var b = Kit.Pill(x.Button, () => { from.Close(); one.Do(); }); b.Margin = new Thickness(12, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; if (i == 0) { b.Background = UI.Accent; ((TextBlock)b.Child).Foreground = UI.OnAccent; } DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var s in new[] { UI.Text(x.Title, 14, UI.White, FontWeights.SemiBold), UI.Text(x.Says, 12, UI.Grey, FontWeights.Normal) }) { s.TextWrapping = TextWrapping.Wrap; s.TextTrimming = TextTrimming.None; t.Children.Add(s); } d.Children.Add(t);
            var card = new Border { CornerRadius = new CornerRadius(18), Background = UI.Tile, Margin = new Thickness(0, 0, 0, 8), Child = d }; rows.Children.Add(card); if (!move_) { i++; continue; }
            var move = new TranslateTransform(0, 26); card.RenderTransform = move; card.Opacity = 0; var wait = TimeSpan.FromMilliseconds(70 * i++); card.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { BeginTime = wait }); move.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(460)) { BeginTime = wait, EasingFunction = Motions.Ease(new System.Windows.Media.Animation.BackEase { Amplitude = .5, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }) });
        }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, @"^(why (?:is (?:it|my pc|this pc) )?(?:so )?slow|slow( pc)?|pc (?:is )?slow|check (?:my )?pc|pc check)\??$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE9D9", Text = "Why is it slow?", Kind = "Looks for three seconds and names what holds it back", Act = () => App.Open(new SlowPanel()) }; }
    internal static Facts Sample() { return new Facts { Apps = { new App_ { Exe = "onedrive", Now = .96, Ever = .88, For = TimeSpan.FromHours(68), Mem = 300 << 20 }, new App_ { Exe = "chrome", Now = .1, Ever = .05, For = TimeSpan.FromHours(9), Mem = 3L << 30 } }, Memory = .88, Free = 9.4, Up = TimeSpan.FromDays(3), Startup = 14 }; }
    internal static void Test(Action<string, bool> check)
    {
        Func<string, string> same = s => s; var l = Judge(Sample(), same); var calm = Judge(new Facts { Apps = { new App_ { Exe = "chrome", Now = .3, Mem = 1 } }, Memory = .6, Free = 200, Up = TimeSpan.FromDays(2), Startup = 5 }, same);
        check("why slow: names only what holds it back, the worst first", calm.Count == 0 && l.Count == 4 && l[0].Title == "onedrive keeps a processor core busy" && l[0].Says.StartsWith("Almost without a break for 2 days") && l[0].Button == "Restart it" && l[1].Title == "Memory is 88% full" && l[1].Says == "chrome holds the most, " + (3.0).ToString("0.0") + " GB" && l[3].Title == "14 apps start with Windows");
        var at = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc); long born = at.AddHours(-10).ToFileTimeUtc(); Func<int, string, double, long, int, BgApps.Proc> p = (id, n, cpu, made, ses) => new BgApps.Proc { Id = id, Name = n, Cpu = TimeSpan.FromSeconds(cpu), Created = made, Session = ses, Mem = 10 };
        var a = Apps(new List<BgApps.Proc> { p(1, "Sync.exe", 35997, born, 1), p(2, "Sync.exe", 1, born, 1), p(3, "x.exe", 0, born, 1), p(4, "svc.exe", 0, born, 0) }, new List<BgApps.Proc> { p(1, "Sync.exe", 36000, born, 1), p(2, "Sync.exe", 2.5, born, 1), p(3, "x.exe", 50, born + 5, 1), p(4, "svc.exe", 3, born, 0) }, 3, 1, at);
        check("why slow: cores now and since the start, a reused number is a new app", a.Count == 2 && Math.Abs(a[0].Now - 1.5) < 1e-6 && Math.Abs(a[0].Ever - 1) < .001 && a[0].Mem == 20 && a[0].Times == 2 && a[1].Now == 0); var many = Judge(new Facts { Apps = { new App_ { Exe = "bash", Times = 339, Mem = 1600L << 20 }, new App_ { Exe = "chrome", Times = 90, Mem = 1 } }, Memory = .5 }, same); check("why slow: a program that runs hundreds of times", many.Count == 1 && many[0].Title == "bash runs 339 times"); check("why slow: asked the way people ask", new[] { "why slow", "why is it slow?", "why is my pc so slow", "slow pc", "pc check" }.All(s => Say(s).Any()) && !Say("slow cooker").Any());
    }
}
