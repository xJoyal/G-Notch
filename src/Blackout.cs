using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// The flight recorder. When the graphics driver is reset, or the screen is black although an app is open on it, the log gets what lay on the screen, window by window,
// so the cause can be read afterwards, also after a restart of the PC. And G-Notch renews its own windows that lie over the others, in case one of them lost its picture.
static class Blackout
{
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, int how); [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int m); [DllImport("gdi32.dll")] static extern int GetPixel(IntPtr dc, int x, int y); [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h); [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint how);
    const int W = 32, H = 18; static System.Threading.Timer look; static EventLog system; static DateTime told; static bool dark; static readonly object one = new object();
    public static void Start()
    {
        look = new System.Threading.Timer(x => { try { Look(); } catch (Exception e) { App.Log("black screen: " + e.Message); } }, null, 20000, 20000);
        System.Threading.Tasks.Task.Run(() => { try { system = new EventLog("System"); system.EntryWritten += (s, e) => { if (Driver(e.Entry.Source) && Fresh(e.Entry.TimeGenerated, DateTime.Now)) Reset(e.Entry); }; system.EnableRaisingEvents = true; } catch (Exception e) { App.Log("black screen: no word from Windows, " + e.Message); } });
    }
    // Windows now and then hands out entries again that are days old
    internal static bool Fresh(DateTime made, DateTime now) { return Math.Abs((now - made).TotalMinutes) < 3; }
    internal static bool Driver(string source) { return Regex.IsMatch(source ?? "", "^(nvlddmkm|Display|amdkmdag|amdwddmg|igfx.*|igdkmd.*|dxgkrnl)$", RegexOptions.IgnoreCase); }
    static void Reset(EventLogEntry e) { lock (one) { if (DateTime.UtcNow - told < TimeSpan.FromMinutes(1)) return; told = DateTime.UtcNow; } App.Log("graphics driver: " + e.Source + " " + (e.InstanceId & 0xFFFF) + " at " + e.TimeGenerated.ToString("HH:mm:ss") + Lying()); System.Threading.Thread.Sleep(4000); Renew(); }
    static void Renew() { App.UI.BeginInvoke(new Action(Season.Renew)); }
    // every 20 seconds, while you are at the PC and nothing is in full screen. Twice in a row it has to be black
    static void Look()
    {
        if (!Settings.Enabled || Native.IdleSeconds() > 40 || Native.GetForegroundWindow() == IntPtr.Zero || Native.ForegroundIsFullscreen() || Native.ForegroundCoversScreen()) { dark = false; return; }
        bool now = Black(Shot()) && Open(); if (!now) { dark = false; return; } if (!dark) { dark = true; look.Change(4000, 20000); return; }
        lock (one) { if (DateTime.UtcNow - told < TimeSpan.FromMinutes(20)) return; told = DateTime.UtcNow; } App.Log("black screen: black although an app is open" + Lying() + Heard()); Renew();
    }
    // the screen, 32 by 18 points of it
    static int[] Shot()
    {
        var b = Scr.Px; IntPtr s = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(s), bmp = CreateCompatibleBitmap(s, W, H), had = SelectObject(dc, bmp); try { SetStretchBltMode(dc, 3); StretchBlt(dc, 0, 0, W, H, s, b.X, b.Y, b.Width, b.Height, 0x00CC0020); var o = new int[W * H]; for (int i = 0; i < o.Length; i++) o[i] = GetPixel(dc, i % W, i / W); return o; }
        finally { SelectObject(dc, had); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, s); }
    }
    // snow, dock and notch still show: so nine points of ten are enough. Dark themes are grey, not black
    internal static bool Black(int[] px) { return px.Length > 0 && px.All(p => p != -1) && px.Count(p => (p & 255) + (p >> 8 & 255) + (p >> 16 & 255) <= 3) >= px.Length * .9; }
    class One { public string Who, Kind; public System.Drawing.Rectangle At; public bool Top, Mine, Layered; }
    static List<One> Windows()
    {
        var o = new List<One>(); uint me = (uint)Process.GetCurrentProcess().Id; int n = 0; for (IntPtr h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero && n < 900 && o.Count < 24; h = GetWindow(h, 2), n++)
        {
            Native.RECT r; if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || !Native.GetWindowRect(h, out r)) continue; int c; if (Native.DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0) continue; var at = System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom); if (at.Width < 200 || at.Height < 100) continue;
            uint pid; Native.GetWindowThreadProcessId(h, out pid); string who; try { using (var p = Process.GetProcessById((int)pid)) who = p.ProcessName; } catch (Exception) { who = "?"; } var k = new StringBuilder(64); Native.GetClassName(h, k, 64); int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE); o.Add(new One { Who = who, Kind = k.ToString().Split(';')[0], At = at, Top = (ex & 8) != 0, Layered = (ex & 0x80000) != 0, Mine = pid == me });
        }
        return o;
    }
    static bool Open() { double all = (double)Scr.Px.Width * Scr.Px.Height; return Windows().Any(w => !w.Mine && !w.Layered && w.Kind != "Progman" && w.Kind != "WorkerW" && w.At.Width * (double)w.At.Height > all * .2); }
    // from the front to the back. Only names of programs and sizes, no titles: they can be private
    internal static string Lying() { var m = new Microsoft.VisualBasic.Devices.ComputerInfo(); return ". Memory " + Math.Round(100 - 100.0 * m.AvailablePhysicalMemory / m.TotalPhysicalMemory) + "% used. On the screen, from the front: " + string.Join("; ", Windows().Select(w => w.Who + " " + w.Kind + " " + w.At.Width + "x" + w.At.Height + "@" + w.At.X + "," + w.At.Y + (w.Top ? " top" : "") + (w.Layered ? " layered" : ""))); }
    static string Heard()
    {
        try { using (var l = new EventLog("System")) { var got = new List<string>(); for (int i = l.Entries.Count - 1, n = 0; i >= 0 && n < 250; i--, n++) { var e = l.Entries[i]; if (DateTime.Now - e.TimeGenerated > TimeSpan.FromHours(1)) break; if (Driver(e.Source)) got.Add(e.Source + " " + (e.InstanceId & 0xFFFF) + " " + e.TimeGenerated.ToString("HH:mm:ss")); } return got.Count == 0 ? ". No word from the graphics driver in the last hour" : ". Graphics driver: " + string.Join(", ", got.Take(6)); } } catch (Exception) { return ""; }
    }
    internal static void Test(Action<string, bool> check)
    {
        var shot = Enumerable.Repeat(0, W * H).ToArray(); bool all = Black(shot); for (int i = 0; i < 50; i++) shot[i * 11] = 0xFFFFFF; bool snow = Black(shot); for (int i = 0; i < 90; i++) shot[i * 6] = 0x202020; bool some = Black(shot);
        check("black screen: told from a dark one, also with snow, dock and notch on it", all && snow && !some && !Black(Enumerable.Repeat(0x1F1F1F, W * H).ToArray()) && !Black(Enumerable.Repeat(-1, W * H).ToArray()));
        var w = Stopwatch.StartNew(); var px = Shot(); double ms = w.Elapsed.TotalMilliseconds; string says = Lying(); check("black screen: the recorder sees the screen (" + ms.ToString("0") + " ms) and what lies on it", px.Length == W * H && says.Contains("% used") && Heard().Length > 0 && Driver("nvlddmkm") && Driver("Display") && !Driver("Kernel-Power"));
    }
}
