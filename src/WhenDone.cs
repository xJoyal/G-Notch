using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;

// "tell me when it's done": watches an app that works on something, a render, an export or an installation, and says so in the notch when it comes to rest or has closed.
static class WhenDone
{
    // hears every three seconds how many processor cores the app keeps busy
    internal class Ear
    {
        const double Works = .3; double most; int calm; public bool Worked { get { return most >= Works; } }
        // there: it still runs. True once: it has been at rest for a quarter of a minute after its work, or it is gone
        public bool Hear(double cores, bool there) { if (!there) return true; most = Math.Max(cores, most * .995); calm = Worked && cores < Math.Max(.1, most * .12) ? calm + 1 : 0; return calm >= 5; }
    }
    class Job { public string Exe, Name; public DateTime From; public readonly Ear Ear = new Ear(); }
    static readonly List<Job> jobs = new List<Job>(); static readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; static List<BgApps.Proc> was; static DateTime at; static bool busy; static readonly List<Action> back = new List<Action>();   // told while you were away: once more when you are back
    static WhenDone() { look.Tick += (s, e) => Look(); }
    static int Me { get { using (var self = System.Diagnostics.Process.GetCurrentProcess()) return self.SessionId; } }
    static string Took(DateTime from) { int m = (int)Math.Round((DateTime.UtcNow - from).TotalMinutes); return m < 1 ? "less than a minute" : m == 1 ? "a minute" : m < 120 ? m + " minutes" : m / 60 + " hours"; }

    public static void Watch(string exe, string name)
    {
        if (jobs.Any(j => j.Exe == exe)) { Osd.Show("\uE823", "Already waiting for " + name, -1); return; }
        jobs.Add(new Job { Exe = exe, Name = name, From = DateTime.UtcNow }); if (!look.IsEnabled) { was = null; look.Start(); } ScriptShow.Heard(new ScriptShow.Item { Name = name, Text = "At work" }); Osd.Show("\uE823", "I'll tell you when " + name + " is done", -1);
    }
    static void Stop() { foreach (var j in jobs) ScriptShow.Drop(j.Name); jobs.Clear(); back.Clear(); look.Stop(); Osd.Show("\uE711", "Not waiting any more", -1); }
    static void Look()
    {
        if (back.Count > 0 && Native.IdleSeconds() < 3) { foreach (var b in back.ToList()) b(); back.Clear(); } if (jobs.Count == 0) { if (back.Count == 0) look.Stop(); return; }
        if (busy) return; if (!Settings.Enabled) { jobs.Clear(); look.Stop(); return; } busy = true; var before = was; var since = at; int me = Me;
        Task.Run(() => { var now = BgApps.Proc.All(); var t = DateTime.UtcNow; var apps = before == null ? null : SlowPanel.Apps(before, now, (t - since).TotalSeconds, me, t); was = now; at = t; return apps; }).ContinueWith(r => App.UI.BeginInvoke(new Action(() =>
        {
            busy = false; if (r.Exception != null) { App.Log("when done: " + r.Exception.GetBaseException().Message); return; } if (r.Result == null) return;
            foreach (var j in jobs.ToList()) { var a = r.Result.FirstOrDefault(x => x.Exe == j.Exe); if (j.Ear.Hear(a == null ? 0 : a.Now, a != null)) { jobs.Remove(j); ScriptShow.Drop(j.Name); string exe = j.Exe, name = j.Name, took = Took(j.From); bool closed = a == null; Tell(exe, name, took, closed); if (Native.IdleSeconds() > 20) back.Add(() => Tell(exe, name, took, closed)); } else if (ScriptShow.Now.Any(x => x.Name == j.Name && DateTime.Now - x.Heard > TimeSpan.FromSeconds(55))) ScriptShow.Heard(new ScriptShow.Item { Name = j.Name, Text = "At work for " + Took(j.From) }); }
        })));
    }
    internal static void Tell(string exe, string name, string took, bool closed)
    {
        var win = closed ? IntPtr.Zero : System.Diagnostics.Process.GetProcessesByName(exe).Select(p => { using (p) return p.MainWindowHandle; }).FirstOrDefault(h => h != IntPtr.Zero); var acts = win == IntPtr.Zero ? new Tuple<string, Action>[0] : new[] { Tuple.Create<string, Action>("Show me", () => { if (Native.IsIconic(win)) Native.ShowWindow(win, 9); Native.SetForegroundWindow(win); }) };
        Notify.Show(() => new HeatCell(.1, .9), "germu.done", name + (closed ? " has closed" : " is done"), "You waited " + took, acts);
    }
    // the app that works hardest, or the one of that name
    static void Pick(string name)
    {
        Osd.Show("\uE823", "Looking\u2026", -1); Task.Run(() => { var a = BgApps.Proc.All(); var w = System.Diagnostics.Stopwatch.StartNew(); System.Threading.Thread.Sleep(2000); var l = SlowPanel.Apps(a, BgApps.Proc.All(), w.Elapsed.TotalSeconds, Me, DateTime.UtcNow); var one = Choose(l, name, BusyApp.Name, x => Optimize.Leave(x, false, false)); return one == null ? null : Tuple.Create(one, BusyApp.Name(one)); })
            .ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null) App.Log("when done: " + t.Exception.GetBaseException().Message); if (t.Exception == null && t.Result != null) Watch(t.Result.Item1, t.Result.Item2); else Osd.Show("\uE783", name == null ? "Nothing works hard just now" : name + " isn't running", -1); })));
    }
    internal static string Choose(List<SlowPanel.App_> l, string name, Func<string, string> said, Func<string, bool> leave)
    {
        var o = l.OrderByDescending(a => a.Now); if (name == null) return o.Where(a => a.Now >= .3 && !leave(a.Exe)).Select(a => a.Exe).FirstOrDefault();
        string n = name.ToLowerInvariant(); return o.Where(a => a.Exe == n).Concat(o.Where(a => a.Exe.Contains(n))).Select(a => a.Exe).FirstOrDefault() ?? (n.Length < 3 ? null : o.Where(a => a.Mem > 20 << 20 && said(a.Exe).ToLowerInvariant().Contains(n)).Select(a => a.Exe).FirstOrDefault());
    }
    static readonly Regex ask = new Regex(@"^(?:(?:tell|let) me (?:know )?)?when (?:(?<n>.{2,40}?)(?:'s| is| has| are|s)? )?(?:done|finished|ready)$", RegexOptions.IgnoreCase);
    internal static string Name(string q) { var m = ask.Match(q.Trim().TrimEnd('.', '?', '!').Replace('\u2019', '\'')); if (!m.Success) return null; string n = Regex.Replace(m.Groups["n"].Value.Trim(), "^the ", "", RegexOptions.IgnoreCase); return Regex.IsMatch(n, "^(it|this|that|all|everything|pc)?$", RegexOptions.IgnoreCase) ? "" : n; }   // null: something else was asked. Empty: whatever works hardest
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (jobs.Count > 0 && Regex.IsMatch(q, "^(stop waiting|when done off|don'?t wait)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE711", Text = "Stop waiting", Kind = "For " + string.Join(", ", jobs.Select(j => j.Name)), Act = Stop };
        string n = Name(q); if (n != null) yield return new Orders.Order { Glyph = "\uE823", Text = n == "" ? "Tell me when it's done" : "Tell me when " + n + " is done", Kind = n == "" ? "Whatever works hardest just now: a render, an export, an installation" : "A card when it comes to rest or closes", Act = () => Pick(n == "" ? null : n) };
    }
    internal static void Test(Action<string, bool> check)
    {
        Func<double[], bool, int> after = (v, there) => { var e = new Ear(); for (int i = 0; i < v.Length; i++) if (e.Hear(v[i], there || i < v.Length - 1)) return i; return -1; };
        check("when done: after its work, not in a short break, not before it began, and when it has closed", after(new[] { 6, 7, 6.5, .1, .1, 6, 7, .2, .2, .1, .1, .1, .1 }, true) == 11 && after(new double[20], true) == -1 && after(new[] { 5.0, 5, 5 }, false) == 2 && after(Enumerable.Repeat(1.0, 60).ToArray(), true) == -1);
        var l = new List<SlowPanel.App_> { new SlowPanel.App_ { Exe = "explorer", Now = 9 }, new SlowPanel.App_ { Exe = "blender", Now = 4 }, new SlowPanel.App_ { Exe = "wb32", Now = .1, Mem = 90 << 20 } }; Func<string, string> named = x => x == "wb32" ? "Word Book" : x; Predicate<string> sys = x => x == "explorer";
        check("when done: the app that works hardest, or the one you name", Choose(l, null, named, x => sys(x)) == "blender" && Choose(l, "Blend", named, x => sys(x)) == "blender" && Choose(l, "word", named, x => sys(x)) == "wb32" && Choose(l, "maya", named, x => sys(x)) == null && Choose(l.Take(1).ToList(), null, named, x => sys(x)) == null);
        check("when done: what you may type", Name("tell me when it's done") == "" && Name("when done") == "" && Name("Tell me when Blender is done") == "Blender" && Name("let me know when the export has finished") == "export" && Name("when is easter") == null && Name("when") == null);
    }
}
