using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Threading;

// Writes into the log what kept the notch from answering for more than half a second, so that a freeze can be found afterwards.
static class Freezes
{
    const double Long = 500; static readonly Stack<long> at = new Stack<long>(); static bool pumped; static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> told = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>(); static DateTime quiet;
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic; static readonly FieldInfo method = typeof(DispatcherOperation).GetField("_method", Any);
    internal static event Action<string> Found;
    public static void Start() { quiet = DateTime.UtcNow.AddSeconds(20); Watch(Dispatcher.CurrentDispatcher); AppDomain.MonitoringIsEnabled = true; heap = new System.Threading.Timer(x => { try { Heap(); Restless(); Hungry(); } catch (Exception) { } }, null, 60000, 30000); }   // the start has a trace of its own
    // and what is unusual in memory: how much of it is .NET's, and how much new data arises in a second, at most every ten minutes
    static System.Threading.Timer heap; static long made; static DateTime madeAt, heavy;
    internal static string Weighs(double all, double net, double perSecond) { return all < 350 ? null : "memory: " + Math.Round(all) + " MB, of it .NET " + Math.Round(net) + " MB, new " + perSecond.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB a second"; }
    static void Heap()
    {
        long now = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize; var at = DateTime.UtcNow; double per = madeAt == DateTime.MinValue ? 0 : (now - made) / 1048576.0 / Math.Max(1, (at - madeAt).TotalSeconds); bool first = madeAt == DateTime.MinValue; made = now; madeAt = at; if (first || at - heavy < TimeSpan.FromMinutes(10)) return;
        double all; using (var me = Process.GetCurrentProcess()) all = me.PrivateMemorySize64 / 1048576.0; string say = Weighs(all, GC.GetTotalMemory(false) / 1048576.0, per); if (say == null) return; heavy = at;
        App.Log(say + "; music " + (Media.Playing ? Settings.Get("music.tpl", "off") : "none") + ", windows " + App.UI.Invoke(new Func<int>(() => System.Windows.Application.Current.Windows.Count)));
    }
    // nobody has touched the PC for two minutes and it still moves something, all the time: half a minute long it counts what, then says so, at most every half hour
    static int did, before; static Dictionary<string, int> busy; static DateTime restless;
    internal static void Count(string what) { if (busy == null) return; int n; busy.TryGetValue(what, out n); busy[what] = n + 1; }
    static void Restless()
    {
        int n = did - before; before = did; if (busy != null) { bool back = Native.IdleSeconds() < 120; if (back) restless = DateTime.MinValue;   /* somebody came back meanwhile: what moved was for them, so it counts again another time */ App.UI.BeginInvoke(new Action(() => { var b = busy; busy = null; if (b != null && !back) App.Log("restless: " + string.Join("; ", b.OrderByDescending(x => x.Value).Take(6).Select(x => x.Value + " " + x.Key)) + "; animations: " + Running()); })); return; }
        if (n < 600 || Native.IdleSeconds() < 120 || DateTime.UtcNow - restless < TimeSpan.FromMinutes(30)) return; restless = DateTime.UtcNow; App.UI.BeginInvoke(new Action(() => busy = new Dictionary<string, int>()));
    }
    // more than 6 % of a core for half a minute: the next half minute is written down by name, at most every hour
    static double spent; static DateTime spentAt, fed;
    internal static bool Much(double ms, double seconds) { return seconds > 5 && seconds < 90 && ms / seconds > 60; }   // longer than that: the PC slept in between
    static void Hungry()
    {
        double all; using (var me = Process.GetCurrentProcess()) all = me.TotalProcessorTime.TotalMilliseconds; var now = DateTime.UtcNow; double ms = all - spent, s = (now - spentAt).TotalSeconds; spent = all; spentAt = now; if (!Much(ms, s) || now < quiet.AddMinutes(2) || now - fed < TimeSpan.FromHours(1)) return; fed = now;
        App.Log("hungry: " + (ms / s / 10).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " % of a core, " + (Native.IdleSeconds() < 30 ? "in use" : "nobody here") + (Media.Playing ? ", music" : "")); App.UI.BeginInvoke(new Action(() => WhoWorks.Look(30)));
    }
    // the animations that are running now, from WPF's own list: it gives them no name in the queue
    internal static string Running()
    {
        try
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public; var core = typeof(System.Windows.Media.Animation.Clock).Assembly; var c = core.GetType("System.Windows.Media.MediaContext"); object media = c.GetMethod("From", F).Invoke(null, new object[] { Dispatcher.CurrentDispatcher }), time = c.GetProperty("TimeManager", F).GetValue(media, null), root = time.GetType().GetField("_timeManagerClock", F).GetValue(time);
            var all = (IEnumerable<WeakReference>)root.GetType().GetProperty("InternalRootChildren", F).GetValue(root, null); return string.Join(", ", all.Select(w => w.Target as System.Windows.Media.Animation.Clock).Where(k => k != null && k.CurrentState == System.Windows.Media.Animation.ClockState.Active).Select(k => { var t = k.Timeline; var d = t as System.Windows.Media.Animation.DoubleAnimation; return t.GetType().Name + (d == null ? "" : " " + d.From + ">" + d.To) + " " + t.Duration + (t.RepeatBehavior == System.Windows.Media.Animation.RepeatBehavior.Forever ? " forever" : "") + " " + System.Windows.Media.Animation.Timeline.GetDesiredFrameRate(t); }).GroupBy(x => x).OrderByDescending(g => g.Count()).Take(8).Select(g => g.Count() + "x " + g.Key));
        }
        catch (Exception e) { return e.GetType().Name; }
    }
    // how long this thread really worked: a freeze with little of the first was not our work, but a wait
    static readonly Stack<long> work = new Stack<long>(); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread(); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr t, out long born, out long died, out long kernel, out long user);
    static long Worked() { long a, b, k, u; return GetThreadTimes(GetCurrentThread(), out a, out b, out k, out u) ? k + u : 0; }
    static void Watch(Dispatcher ui)
    {
        ui.Hooks.OperationStarted += (s, e) => { at.Push(Stopwatch.GetTimestamp()); work.Push(Worked()); pumped = false; did++; if (busy != null) Count(Name(e.Operation)); };
        ui.Hooks.OperationCompleted += (s, e) => { if (at.Count == 0) return; double ms = (Stopwatch.GetTimestamp() - at.Pop()) * 1000.0 / Stopwatch.Frequency; long had = work.Pop(); if (!pumped && ms > Long && ms < 30000) Tell(Name(e.Operation), ms, (Worked() - had) / 10000); pumped = at.Count > 0; };   // one that let others run meanwhile, a drag or a menu, froze nothing
    }
    // one listener of an event, begun at that time
    internal static void Took(Delegate one, long from) { double ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency; if (ms > Long && ms < 30000) Tell(Full(one), ms); }
    static void Tell(string name, double ms, long busy_ = -1)
    {
        DateTime was; if (DateTime.UtcNow < quiet || told.TryGetValue(name, out was) && DateTime.UtcNow - was < TimeSpan.FromMinutes(10)) return; told[name] = DateTime.UtcNow;
        string say = "froze for " + (int)ms + " ms: " + name + (busy_ < 0 ? "" : ", " + busy_ + " ms of it work"); App.Log(say); var f = Found; if (f != null) f(say);
    }
    static readonly FieldInfo given = typeof(DispatcherOperation).GetField("_args", BindingFlags.NonPublic | BindingFlags.Instance);
    static string Name(DispatcherOperation o)
    {
        try
        {
            var d = method == null ? null : method.GetValue(o) as Delegate; if (d == null) return o.Priority.ToString(); var inner = DispatcherTimer.Of(d.Target) ?? DispatcherTimer.Of(given.GetValue(o));   /* one of a higher priority is handed over beside it */ if (inner != null) { var all = new List<string>(); foreach (var one in inner.GetInvocationList()) all.Add(Full(one)); return "timer " + string.Join(", ", all); } return Full(d) + " (" + o.Priority + ")";
        }
        catch (Exception) { return o.Priority.ToString(); }
    }
    static string Full(Delegate d) { return (d.Method.DeclaringType == null ? "" : d.Method.DeclaringType.FullName + ".") + d.Method.Name; }

    internal static void Test(Action<string, bool> check)
    {
        var ui = Dispatcher.CurrentDispatcher; Watch(ui); string heard = ""; Action<string> on = s => heard += s; Found += on; ui.BeginInvoke(new Action(Slowly)); Soak.Pump(700); string first = heard; ui.BeginInvoke(new Action(() => Soak.Pump(600))); Soak.Pump(800); Found -= on;
        { var b = new System.Windows.Controls.Border(); b.BeginAnimation(System.Windows.UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.25, .75, TimeSpan.FromSeconds(9))); Soak.Pump(150); string runs = Running(); b.BeginAnimation(System.Windows.UIElement.OpacityProperty, null); check("freezes: a running animation is named (" + runs + ")", runs.Contains("0.25>0.75")); }
        { Func<string, bool> still = x => Running().Contains(x); var t = new System.Windows.Media.RotateTransform(); var p = System.Windows.Media.RotateTransform.AngleProperty; t.BeginAnimation(p, new System.Windows.Media.Animation.DoubleAnimation(0, 31, TimeSpan.FromSeconds(9))); Soak.Pump(100); t.BeginAnimation(p, null); Soak.Pump(100); bool old = still("0>31"); UI.Endless(t, p, new System.Windows.Media.Animation.DoubleAnimation(0, 32, TimeSpan.FromSeconds(9))); Soak.Pump(100); bool runs = still("0>32"); UI.Endless(t, p, null); Soak.Pump(100); check("freezes: an endless animation really ends (only taken off, it runs on: " + old + ")", runs && !still("0>32")); }
        { var was = WhoWorks.Threads(); string who = ""; var t = new System.Threading.Thread(() => { Native.Named("test-busy"); var s = Stopwatch.StartNew(); while (s.ElapsedMilliseconds < 400) { } who = WhoWorks.Busiest(was); }); t.Start(); t.Join(); check("speed: a busy thread is named (" + who + ")", who.Contains(" ms test-busy")); }
        { var w = new System.Windows.Window { Content = UI.PrismLogo(40), Width = 60, Height = 40, Left = -900, Top = -900, ShowActivated = false, ShowInTaskbar = false, WindowStyle = System.Windows.WindowStyle.None }; w.Show(); Soak.Pump(200); var spin = (System.Windows.Media.RotateTransform)((System.Windows.Controls.Canvas)((System.Windows.Controls.Canvas)((System.Windows.Controls.Grid)((System.Windows.Controls.Border)((System.Windows.Controls.Viewbox)w.Content).Child).Child).Children[0]).Children[0]).RenderTransform; var seen = new HashSet<double>(); for (int i = 0; i < 20; i++) { UI.Look(0); Soak.Pump(50); seen.Add(spin.Angle); } UI.Look(61); Soak.Pump(50); double rests = spin.Angle; Soak.Pump(300); bool alone = spin.Angle == rests; UI.Look(0); /* as if somebody were there: on GitHub nobody is */ w.Close(); Soak.Pump(50); double end = spin.Angle; Soak.Pump(300); check("logo: its light turns while it is seen, about 8 steps a second, and rests when it is gone (" + seen.Count + ")", seen.Count >= 4 && seen.Count <= 11 && alone && spin.Angle == end); }
        check("speed: only real hunger is written down", Much(2800, 30) && !Much(600, 30) && !Much(90000, 3600) && !Much(500, 1));
        check("memory: only what is unusual is written down", Weighs(150, 40, 1) == null && Weighs(600, 410, 18.25) == "memory: 600 MB, of it .NET 410 MB, new 18.3 MB a second");
        check("freezes: work that blocks is written down with its name, waiting is not (" + first + ")", first.Contains("Freezes.Slowly") && System.Text.RegularExpressions.Regex.IsMatch(first, @", \d\d? ms of it work$") && heard == first);
    }
    static void Slowly() { System.Threading.Thread.Sleep(560); }
}
