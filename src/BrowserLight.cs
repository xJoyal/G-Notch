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
    public static void Start() { tick.Tick += (s, e) => Look(); tick.Start(); front.Tick += (s, e) => { if (Player() != held || Ahead() == held) Release(); }; Media.Changed += () => { if (!Begins(Media.HasSession && Media.Playing)) return; tick.Stop(); tick.Start(); }; System.Windows.Application.Current.Exit += (s, e) => Release(); }
    // only the start of the music starts the wait anew: a player also tells every few seconds how far it is, and the wait would never end
    static bool plays; internal static bool Begins(bool now) { bool b = now && !plays; plays = now; return b; }
    internal static string Browser(string app) { app = (app ?? "").ToLowerInvariant(); return names.FirstOrDefault(app.Contains); }
    // the program that plays, as its processes are called: "Spotify.exe", "SpotifyAB.SpotifyMusic_zpdn!Spotify" and "Chrome" all lead there. "" when it isn't known
    internal static string Program(string app)
    {
        string b = Browser(app); if (b != null) return b; app = (app ?? "").Trim(); if (Regex.IsMatch(app, @"zunemusic", RegexOptions.IgnoreCase)) return "microsoft.media.player"; int cut = app.LastIndexOf('!'); if (cut >= 0) app = app.Substring(cut + 1); app = app.Substring(app.LastIndexOf('\\') + 1); if (app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) app = app.Substring(0, app.Length - 4); app = app.ToLowerInvariant(); return Regex.IsMatch(app, @"^[a-z0-9][a-z0-9 ._-]{1,40}$") && app != "app" && !Optimize.Leave(app, false, false) ? app : "";
    }
    static string Player() { return On && Settings.Enabled && Media.HasSession && Media.Playing ? Program(Media.App) : ""; }
    static string Ahead() { uint id; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out id); try { using (var p = Process.GetProcessById((int)id)) return p.ProcessName.ToLowerInvariant(); } catch (Exception) { return ""; } }
    // idle: under six thousandths of one core since the last look, and holding enough to be worth it
    internal static bool Idle(double msUsed, double msPassed, long bytes) { return msPassed > 0 && msUsed / msPassed < .006 && bytes > 30L << 20; }
    // 5 is what every program has, 2 is what Windows takes from first
    internal static bool Priority(int id, uint to) { IntPtr h = OpenProcess(0x0200, false, id); if (h == IntPtr.Zero) return false; try { return SetProcessInformation(h, 0, ref to, 4); } finally { CloseHandle(h); } }
    internal static void Now() { App.Log("music light: player '" + Media.App + "' " + Media.HasSession + " " + Media.Playing + ", program '" + Player() + "', in front " + Ahead() + ", on " + On); Look(); }
    static void Look()
    {
        string b = Player(); if (App.Tracing && b.Length > 0) App.Log("music light: " + b + " plays, " + Ahead() + " is in front"); if (b.Length == 0) { before.Clear(); Release(); return; } if (busy) return; if (Ahead() == b || AppVolume.Still(b)) { before.Clear(); Release(); return; } busy = true;   // nothing is taken from one that is stuck
        held = b; front.Start();
        Task.Run(() =>
        {
            var now = new Dictionary<int, double>(); double mb = 0; int me; using (var self = Process.GetCurrentProcess()) me = self.SessionId; foreach (var p in Process.GetProcessesByName(b)) using (p) try
            {
                if (p.SessionId != me) continue; if (Priority(p.Id, 2)) lock (low) low.Add(p.Id); if (p.MainWindowHandle != IntPtr.Zero) continue; double cpu = p.TotalProcessorTime.TotalMilliseconds, was; now[p.Id] = cpu; if (App.Tracing) { double w0; bool k0 = before.TryGetValue(p.Id, out w0); App.Log("music light: " + p.Id + " " + (k0 ? (cpu - w0).ToString("0") + " ms" : "new") + " " + (p.WorkingSet64 >> 20) + " MB, own " + Ram.Private(p.Id).ToString("0")); } if (!before.TryGetValue(p.Id, out was) || !Idle(cpu - was, tick.Interval.TotalMilliseconds, p.WorkingSet64)) continue; double had = Ram.Private(p.Id); if (had < 12) continue; Ram.HandBack(p.Id); mb += had;
            } catch (Exception) { }   // ended meanwhile
            before = now; return mb;
        }).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { busy = false; if (held.Length == 0) { held = b; Release(); } if (t.Exception == null && t.Result > 40) { saved += t.Result; from = b; } if (t.Exception == null && t.Result > 40) App.Log("music: idle processes of " + b + " handed back up to " + Math.Round(t.Result) + " MB"); })));
    }
    static void Release() { front.Stop(); held = ""; int[] l; lock (low) { l = low.ToArray(); low.Clear(); } if (l.Length > 0) Task.Run(() => { foreach (int id in l) Priority(id, 5); }); }
    static double saved; static string from = ""; public static string Says { get { return saved < 1 ? "" : " Since the start, " + char.ToUpper(from[0]) + from.Substring(1) + " handed back " + (saved < 1000 ? Math.Round(saved / 10) * 10 + " MB" : (saved / 1024).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB") + " in all."; } }
    // for a test: what these processes hold, before and after
    internal static void Rehearse(int[] ids) { double had = ids.Sum(i => Ram.Private(i)); foreach (int i in ids) { Priority(i, 2); Ram.HandBack(i); } App.Log("music light: " + ids.Length + " processes, " + Math.Round(had) + " MB, now " + Math.Round(ids.Sum(i => Ram.Private(i))) + " MB"); }
}
