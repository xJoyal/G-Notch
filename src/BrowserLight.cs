using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

// While a browser plays your music, its tabs that do nothing hand back the memory they only hold. The tab that plays, and the browser in front, keep theirs.
// Nothing is closed or reloaded: a tab takes back what it needs the moment you go to it.
static class BrowserLight
{
    static readonly string[] names = { "chrome", "msedge", "brave", "opera", "vivaldi" }; static readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) }; static Dictionary<int, double> before = new Dictionary<int, double>(); static bool busy;
    public static bool On { get { return Settings.Bool("browser.light", true); } }
    public static void Start() { tick.Tick += (s, e) => Look(); tick.Start(); }
    internal static string Browser(string app) { app = (app ?? "").ToLowerInvariant(); return names.FirstOrDefault(app.Contains); }
    // idle: under a third of a percent of one core since the last look, and holding enough to be worth it
    internal static bool Idle(double msUsed, double msPassed, long bytes) { return msPassed > 0 && msUsed / msPassed < .0033 && bytes > 45L << 20; }
    static void Look()
    {
        string b = On && Settings.Enabled && Media.HasSession && Media.Playing ? Browser(Media.App) : null; if (b == null) { before.Clear(); return; } if (busy) return; busy = true; uint front; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out front); string ahead = ""; try { ahead = Process.GetProcessById((int)front).ProcessName.ToLowerInvariant(); } catch (Exception) { }
        Task.Run(() =>
        {
            var now = new Dictionary<int, double>(); double mb = 0; int me = Process.GetCurrentProcess().SessionId; foreach (var p in Process.GetProcessesByName(b)) using (p) try
            {
                if (p.SessionId != me || p.MainWindowHandle != IntPtr.Zero) continue; double cpu = p.TotalProcessorTime.TotalMilliseconds, was; now[p.Id] = cpu; if (!before.TryGetValue(p.Id, out was) || !Idle(cpu - was, tick.Interval.TotalMilliseconds, p.WorkingSet64) || ahead == b) continue; double had = Ram.Private(p.Id); if (had < 25) continue; Ram.HandBack(p.Id); mb += had;
            } catch (Exception) { }   // ended meanwhile
            before = now; return mb;
        }).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { busy = false; if (t.Exception == null && t.Result > 40) App.Log("browser: idle tabs handed back up to " + Math.Round(t.Result) + " MB"); })));
    }
}
