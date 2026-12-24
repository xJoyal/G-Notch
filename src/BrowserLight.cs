using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;

// While your music plays in the background, the browser or app that plays it keeps to little memory: Windows is told to take from its processes first, and those that
// do nothing hand back what they only hold. The one that plays is left alone. The moment you go to the app, all of it counts as before. Nothing is closed or reloaded.
static class BrowserLight
{
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int kind, ref uint priority, int size); [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static readonly string[] names = { "chrome", "msedge", "brave", "opera", "vivaldi", "firefox" }; static readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) }, front = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; static Dictionary<int, double> before = new Dictionary<int, double>(); static bool busy; static string held = ""; static readonly HashSet<int> low = new HashSet<int>();
    public static bool On { get { return Settings.Bool("browser.light", true); } }
    public static void Start() { tick.Tick += (s, e) => Look(); tick.Start(); front.Tick += (s, e) => { if (Player() != held || Ahead() == held) Release(); }; Media.Changed += () => { if (Media.HasSession && Media.Playing && held.Length == 0) { tick.Stop(); tick.Start(); } }; System.Windows.Application.Current.Exit += (s, e) => Release(); }
    internal static string Browser(string app) { app = (app ?? "").ToLowerInvariant(); return names.FirstOrDefault(app.Contains); }
    // the program that plays, as its processes are called: "Spotify.exe", "SpotifyAB.SpotifyMusic_zpdn!Spotify" and "Chrome" all lead there. "" when it isn't known
    internal static string Program(string app)
    {
        string b = Browser(app); if (b != null) return b; app = (app ?? "").Trim(); if (Regex.IsMatch(app, @"zunemusic", RegexOptions.IgnoreCase)) return "microsoft.media.player"; int cut = app.LastIndexOf('!'); if (cut >= 0) app = app.Substring(cut + 1); app = app.Substring(app.LastIndexOf('\\') + 1); if (app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) app = app.Substring(0, app.Length - 4); app = app.ToLowerInvariant(); return Regex.IsMatch(app, @"^[a-z0-9][a-z0-9 ._-]{1,40}$") && app != "app" && !Optimize.Leave(app, false, false) ? app : "";
    }
    static string Player() { return On && Settings.Enabled && Media.HasSession && Media.Playing ? Program(Media.App) : ""; }
    static string Ahead() { uint id; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out id); try { using (var p = Process.GetProcessById((int)id)) return p.ProcessName.ToLowerInvariant(); } catch (Exception) { return ""; } }
    // idle: under a third of a percent of one core since the last look, and holding enough to be worth it
    internal static bool Idle(double msUsed, double msPassed, long bytes) { return msPassed > 0 && msUsed / msPassed < .0033 && bytes > 45L << 20; }
    // 5 is what every program has, 2 is what Windows takes from first
    internal static bool Priority(int id, uint to) { IntPtr h = OpenProcess(0x0200, false, id); if (h == IntPtr.Zero) return false; try { return SetProcessInformation(h, 0, ref to, 4); } finally { CloseHandle(h); } }
    static void Look()
    {
        string b = Player(); if (b.Length == 0) { before.Clear(); Release(); return; } if (busy) return; if (Ahead() == b) { before.Clear(); Release(); return; } busy = true; held = b; front.Start();
        Task.Run(() =>
        {
            var now = new Dictionary<int, double>(); double mb = 0; int me; using (var self = Process.GetCurrentProcess()) me = self.SessionId; foreach (var p in Process.GetProcessesByName(b)) using (p) try
            {
                if (p.SessionId != me) continue; if (Priority(p.Id, 2)) lock (low) low.Add(p.Id); if (p.MainWindowHandle != IntPtr.Zero) continue; double cpu = p.TotalProcessorTime.TotalMilliseconds, was; now[p.Id] = cpu; if (!before.TryGetValue(p.Id, out was) || !Idle(cpu - was, tick.Interval.TotalMilliseconds, p.WorkingSet64)) continue; double had = Ram.Private(p.Id); if (had < 25) continue; Ram.HandBack(p.Id); mb += had;
            } catch (Exception) { }   // ended meanwhile
            before = now; return mb;
        }).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { busy = false; if (held.Length == 0) { held = b; Release(); } if (t.Exception == null && t.Result > 40) { saved += t.Result; from = b; } if (t.Exception == null && t.Result > 40) App.Log("music: idle processes of " + b + " handed back up to " + Math.Round(t.Result) + " MB"); })));
    }
    static void Release() { front.Stop(); held = ""; int[] l; lock (low) { l = low.ToArray(); low.Clear(); } if (l.Length > 0) Task.Run(() => { foreach (int id in l) Priority(id, 5); }); }
    static double saved; static string from = ""; public static string Says { get { return saved < 1 ? "" : " Since the start, " + char.ToUpper(from[0]) + from.Substring(1) + " handed back " + (saved < 1000 ? Math.Round(saved / 10) * 10 + " MB" : (saved / 1024).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB") + " in all."; } }
    // for a test: what these processes hold, before and after
    internal static void Rehearse(int[] ids) { double had = ids.Sum(i => Ram.Private(i)); foreach (int i in ids) { Priority(i, 2); Ram.HandBack(i); } App.Log("music light: " + ids.Length + " processes, " + Math.Round(had) + " MB, now " + Math.Round(ids.Sum(i => Ram.Private(i))) + " MB"); }
}
