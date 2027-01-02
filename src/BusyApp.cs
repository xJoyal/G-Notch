using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Says when an app you are not looking at keeps the processor busy for minutes, and when memory is nearly full.
// "Calm it" lets the app work on with what others leave over; the moment you go to it, it gets everything back.
static class BusyApp
{
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int kind, ref Throttle t, int size); [StructLayout(LayoutKind.Sequential)] struct Throttle { public uint Version, Mask, State; }
    static readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }, back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; static Dictionary<int, TimeSpan> before = new Dictionary<int, TimeSpan>(); static DateTime at; static bool busy; static readonly Ear ear = new Ear(Environment.ProcessorCount);
    static readonly Dictionary<int, ProcessPriorityClass> calm = new Dictionary<int, ProcessPriorityClass>(); static string calmed = "";
    static bool On { get { return Settings.Enabled && Settings.Bool("busy.on", true); } }
    public static void Start() { ear.Told = Settings.Get("busy.told", ""); look.Tick += (s, e) => Look(); look.Start(); back.Tick += (s, e) => { if (Front() == calmed) Release(); }; Application.Current.Exit += (s, e) => Release(); }

    // hears every half minute how many processor cores each app kept busy, and how full memory is
    internal class Ear
    {
        readonly double most; readonly Dictionary<string, int> runs = new Dictionary<string, int>(), slow = new Dictionary<string, int>(); const int Long = 20; const double Core = .8; /* slow: about a whole core, for ten minutes without a break. An app hung in a loop keeps one core busy, and never quite reaches 1 */ readonly Dictionary<string, DateTime> told = new Dictionary<string, DateTime>(); int full; public Ear(int cores) { most = Math.Max(1.5, cores * .15); }
        bool Fresh(string key, DateTime now) { DateTime t; if (told.TryGetValue(key, out t) && now - t < TimeSpan.FromHours(3)) return false; told[key] = now; return true; }
        // what was told lately, as text: so a restart does not tell it again
        public string Told { get { return string.Join(";", told.OrderByDescending(t => t.Value).Take(12).Select(t => t.Key + "=" + t.Value.Ticks)); } set { foreach (var s in (value ?? "").Split(';')) { int at = s.LastIndexOf('='); long n; if (at > 0 && long.TryParse(s.Substring(at + 1), out n) && n > 0 && n < DateTime.MaxValue.Ticks) told[s.Substring(0, at)] = new DateTime(n, DateTimeKind.Utc); } } }
        // the app that was over the limit four times in a row, or null
        public string Hear(Dictionary<string, double> cores, string front, string plays, DateTime now)
        {
            string hot = Hear(runs, most, 4, cores, front, plays, now), warm = Hear(slow, Core, Long, cores, "", plays, now); return hot ?? warm;
        }
        string Hear(Dictionary<string, int> runs, double most, int times, Dictionary<string, double> cores, string front, string plays, DateTime now)
        {
            foreach (var k in runs.Keys.Where(k => !cores.ContainsKey(k) || cores[k] < most || k == front).ToList()) runs.Remove(k);
            foreach (var c in cores.Where(c => c.Value >= most && c.Key != front && !Optimize.Leave(c.Key, false, false) && (plays.Length == 0 || !plays.Contains(c.Key)))) { int n; runs.TryGetValue(c.Key, out n); runs[c.Key] = n + 1; }
            var hot = runs.Where(r => r.Value >= times).OrderByDescending(r => cores[r.Key]).Select(r => r.Key).FirstOrDefault(); return hot != null && Fresh(hot, now) ? hot : null;
        }
        // an app you are not looking at that has swollen to a quarter of all memory, 4 GB at least, for two minutes. Browsers may: that is their tabs
        readonly Dictionary<string, int> swollen = new Dictionary<string, int>(); static readonly string[] browsers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi" };
        public string Heavy(Dictionary<string, double> gb, double total, string front, string plays, DateTime now)
        {
            foreach (var k in swollen.Keys.Where(k => !gb.ContainsKey(k) || gb[k] < Math.Max(4, total * .25) || k == front).ToList()) swollen.Remove(k);
            foreach (var g in gb.Where(g => g.Value >= Math.Max(4, total * .25) && g.Key != front && !browsers.Contains(g.Key) && !Optimize.Leave(g.Key, false, false) && (plays.Length == 0 || !plays.Contains(g.Key)))) { int n; swollen.TryGetValue(g.Key, out n); swollen[g.Key] = n + 1; }
            var big = swollen.Where(s => s.Value >= 4).OrderByDescending(s => gb[s.Key]).Select(s => s.Key).FirstOrDefault(); return big != null && Fresh("*" + big, now) ? big : null;
        }
        public bool Full(double part, DateTime now) { full = part >= .93 ? full + 1 : 0; return full >= 3 && Fresh("*memory", now); }
    }
    // an app that leaks: nearly all it took lies squeezed together or on the disk, so it looks small while it fills the PC (OneDrive, 2 January 2027: 18 GB, and 0.5 of it to be seen)
    internal static void Leaks(Dictionary<string, double> gb, Dictionary<string, long> asked, double total) { foreach (var a in asked) if (a.Value / 1073741824.0 >= total * .6) gb[a.Key.ToLowerInvariant()] = a.Value / 1073741824.0; }
    static string Front() { uint id; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out id); return Native.ProgramOf(id); }
    static void Look()
    {
        if (!On || busy) return; if (Native.ForegroundIsFullscreen()) { before.Clear(); return; } busy = true; string front = Front(), plays = (Media.HasSession && Media.Playing ? Media.App : "").ToLowerInvariant(); var was = before; var since = at;
        Task.Run(() =>
        {
            var now = new Dictionary<int, TimeSpan>(); var use = new Dictionary<string, double>();var t = DateTime.UtcNow; double passed = (t - since).TotalSeconds; int me; using (var self = Process.GetCurrentProcess()) me = self.SessionId; var gb = BgApps.Held(me).ToDictionary(g => g.Key.ToLowerInvariant(), g => g.Value / 1073741824.0);
            
            foreach (var p in Process.GetProcesses()) using (p) try { if (p.SessionId != me) continue; var c = p.TotalProcessorTime; now[p.Id] = c; TimeSpan w; if (!was.TryGetValue(p.Id, out w) || c < w || passed < 5 || passed > 90) continue; string n = p.ProcessName.ToLowerInvariant(); double v; use.TryGetValue(n, out v); use[n] = v + (c - w).TotalSeconds / passed; } catch (Exception) { }   // ended, or not ours to ask
            var m = new Microsoft.VisualBasic.Devices.ComputerInfo(); Leaks(gb, BgApps.Held(me, true), m.TotalPhysicalMemory / 1073741824.0); double part = 1 - (double)m.AvailablePhysicalMemory / m.TotalPhysicalMemory; before = now; at = t; string hot = ear.Hear(use, front, plays, t); if (hot != null) return Tuple.Create(hot, Name(hot), use[hot] / Environment.ProcessorCount, false); string fat = ear.Heavy(gb, m.TotalPhysicalMemory / 1073741824.0, front, plays, t); if (fat != null) return Tuple.Create(fat, Name(fat), -gb[fat], false); if (!ear.Full(part, t)) return null; var big = gb.OrderByDescending(g => g.Value).First(); return Tuple.Create(big.Key, Name(big.Key) + " holds the most, " + FileCell.Words((long)(big.Value * 1073741824)), part, true);
        }).ContinueWith(r => App.UI.BeginInvoke(new Action(() => { busy = false; if (r.Exception != null) { App.Log("busy app: " + r.Exception.GetBaseException().Message); return; } if (r.Result != null) Settings.Set("busy.told", ear.Told); if (r.Result != null && r.Result.Item3 < 0) TellHeavy(r.Result.Item1, r.Result.Item2, -r.Result.Item3); else if (r.Result != null) Tell(r.Result.Item1, r.Result.Item2, r.Result.Item3, r.Result.Item4); })));
    }
    // a name people know: "Google Chrome" rather than chrome
    internal static string Name(string exe) { foreach (var p in Process.GetProcessesByName(exe)) using (p) try { string d = p.MainModule.FileVersionInfo.FileDescription; if (!string.IsNullOrWhiteSpace(d) && d.Length < 34) return d.Trim(); } catch (Exception) { } return char.ToUpper(exe[0]) + exe.Substring(1); }
    internal static void TellHeavy(string exe, string name, double gb)
    {
        double all = new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1073741824.0; App.Log("busy: " + exe + " holds " + gb.ToString("0.0") + " GB"); var see = Tuple.Create<string, Action>("Look", () => App.Open(new BgApps()));
        Notify.Show(() => new HeatCell(Math.Min(1, gb / all * 1.6)), "germu.busy", name + " takes " + gb.ToString("0.0") + " GB of memory", "More than a quarter of what this PC has", Again(exe) ? new[] { Tuple.Create<string, Action>("Restart it", () => Restart(exe, name)), see } : new[] { see });
    }
    internal static void Tell(string exe, string name, double part, bool memory)
    {
        var see = Tuple.Create<string, Action>("Look", () => App.Open(new BgApps())); string pc = Math.Round(part * 100) + "%"; App.Log("busy: " + (memory ? "memory " : exe + " ") + pc);
        if (memory) Notify.Show(() => new HeatCell(part), "germu.busy", "Memory is " + pc + " full", name, Tuple.Create<string, Action>("Free some", Optimize.Order), see);
        else Notify.Show(() => new HeatCell(part * 2.4), "germu.busy", name + " is working hard", part * Environment.ProcessorCount < 1.5 ? "One processor core without a break, for ten minutes" : pc + " of the processor, for minutes", Tuple.Create<string, Action>("Calm it", () => Calm(exe, name)), Again(exe) ? Tuple.Create<string, Action>("Restart it", () => Restart(exe, name)) : Tuple.Create<string, Action>("Say when done", () => WhenDone.Watch(exe.ToLowerInvariant(), name)));
    }
    // OneDrive can hang in a loop for days. It has a switch of its own to end cleanly; after a start it goes on where it was, and no file is touched
    internal static bool Again(string exe) { return string.Equals(exe, "onedrive", StringComparison.OrdinalIgnoreCase); }
    internal static void Restart(string exe, string name)
    {
        string path = null; foreach (var p in Process.GetProcessesByName(exe)) using (p) try { path = path ?? p.MainModule.FileName; } catch (Exception) { } if (path == null) { Osd.Show("\uE783", name + " isn't running", -1); return; } Osd.Show("\uE72C", "Restarting " + name + "\u2026", -1);
        Task.Run(() => { using (var end = Process.Start(new ProcessStartInfo(path, "/shutdown") { UseShellExecute = false })) end.WaitForExit(20000); for (int i = 0; i < 40 && Process.GetProcessesByName(exe).Length > 0; i++) System.Threading.Thread.Sleep(500); bool gone = Process.GetProcessesByName(exe).Length == 0; if (gone) using (Process.Start(new ProcessStartInfo(path, "/background") { UseShellExecute = false })) { } return gone; })
            .ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null) App.Log("restart " + exe + ": " + t.Exception.GetBaseException().Message); bool ok = t.Exception == null && t.Result; Osd.Show(ok ? "\uE73E" : "\uE783", ok ? name + " runs afresh" : name + " doesn't end by itself", -1); })));
    }
    internal static bool Eco(IntPtr h, bool on) { var t = new Throttle { Version = 1, Mask = on ? 1u : 0u, State = on ? 1u : 0u }; return SetProcessInformation(h, 4, ref t, 12); }   // Windows' own efficiency mode, the leaf in Task Manager
    static void Calm(string exe, string name)
    {
        Release(); foreach (var p in Process.GetProcessesByName(exe)) using (p) try { var had = p.PriorityClass; if (had == ProcessPriorityClass.Idle) continue; p.PriorityClass = ProcessPriorityClass.BelowNormal; calm[p.Id] = had; Eco(p.Handle, true); } catch (Exception) { }   // runs as administrator: not ours to change
        if (calm.Count == 0) { Osd.Show("\uE783", "Windows did not let me calm " + name, -1); return; } calmed = exe.ToLowerInvariant(); back.Start(); Osd.Show("\uEC0A", name + " takes it easy until you open it", -1);
    }
    static void Release() { back.Stop(); foreach (var c in calm) try { using (var p = Process.GetProcessById(c.Key)) { if (p.ProcessName.ToLowerInvariant() != calmed) continue; p.PriorityClass = c.Value; Eco(p.Handle, false); } } catch (Exception) { } calm.Clear(); calmed = ""; }
    internal static bool Rehearse(int id) { using (var p = Process.GetProcessById(id)) { p.PriorityClass = ProcessPriorityClass.Normal; Calm(p.ProcessName, "it"); p.Refresh(); bool low = p.PriorityClass == ProcessPriorityClass.BelowNormal; Release(); p.Refresh(); return low && p.PriorityClass == ProcessPriorityClass.Normal; } }
}

// A small dial: the needle swings up into the red, overshoots, trembles there, and sparks rise from it.
class HeatCell : FrameworkElement
{
    const double D = 42, Long = 3.4; readonly double to, from; double t = 9, a, v; bool played; readonly SpringRun run;
    public HeatCell(double part, double from = 0) { this.from = from; to = Math.Max(.1, Math.Min(1, part)); a = to; Width = Height = D; IsHitTestVisible = false; run = new SpringRun(Step); Loaded += (s, e) => { if (!played && Motions.Full) { played = true; Begin(); run.Go(); } }; Unloaded += (s, e) => run.Stop(); }
    internal void Begin() { t = 0; a = from; v = 0; } internal bool Step(double dt) { t += dt; if (t > .25) Notch.Step(ref a, ref v, to, dt, 120, 9); if (t >= Long) { t = 9; a = to; } InvalidateVisual(); return t < Long; }
    static Color At(double u) { return u < .5 ? Mat.Mix(Color.FromRgb(0x3D, 0xE0, 0x80), Color.FromRgb(0xFF, 0xC2, 0x3A), u * 2) : Mat.Mix(Color.FromRgb(0xFF, 0xC2, 0x3A), Color.FromRgb(0xFF, 0x4E, 0x3E), u * 2 - 1); }
    protected override void OnRender(DrawingContext g)
    {
        var m = new Point(D / 2, D / 2 + 3); const double R = 16; Func<double, double, Point> p = (u, r) => { double q = Math.PI * (-1.2 + 1.4 * u); return new Point(m.X + r * Math.Cos(q), m.Y + r * Math.Sin(q)); }; double now = Math.Max(0, Math.Min(1.04, a)); const int N = 22;
        for (int i = 0; i < N; i++) { double u = (i + .5) / N; bool lit = u <= now; var c = At(u); if (lit) g.DrawLine(new Pen(Mat.S(Color.FromArgb(60, c.R, c.G, c.B)), 7), p((double)i / N, R), p((i + 1.0) / N, R)); g.DrawLine(new Pen(lit ? Mat.S(c) : UI.B(LoopMark.Ink == Brushes.White ? 0x2AFFFFFFu : 0x24000000u), 3.4), p((double)i / N, R), p((i + 1.0) / N, R)); }
        double shake = t < 9 && t > .8 ? .012 * Math.Sin(t * 46) * now : 0; g.DrawLine(new Pen(LoopMark.Ink, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, m, p(now + shake, R - 5)); var h = At(Math.Min(1, now)); g.DrawEllipse(Mat.S(h), null, m, 3.4, 3.4); g.DrawEllipse(Brushes.White, null, m, 1.5, 1.5);
        if (t > 4) return; for (int i = 0; i < 6; i++) { double u = (t - .7 - i * .27) / 1.1; if (u <= 0 || u >= 1) continue; var from = p(now, R); g.DrawEllipse(Mat.S(Color.FromArgb((byte)(230 * (1 - u)), h.R, (byte)Math.Min(255, h.G + 90), h.B)), null, new Point(from.X + Math.Sin(u * 7 + i * 2) * 3.5, from.Y - 13 * u), 1.7 * (1 - u * .6), 1.7 * (1 - u * .6)); }
    }
}
