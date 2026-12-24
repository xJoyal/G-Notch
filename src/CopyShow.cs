using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;

// Files that Explorer copies, moves or deletes: how far it is, in the notch. Explorer writes the percentage in the title of its own window; only that is read.
static class CopyShow
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    const string Name = "Files"; static readonly DispatcherTimer tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = Rest }; static TimeSpan Rest { get { return TimeSpan.FromSeconds(1); } } static readonly Pace pace = new Pace(); static bool shown;
    public static void Start() { tick.Tick += (s, e) => Look(); tick.Start(); }

    // how fast it goes, from what was read so far
    internal class Pace
    {
        readonly List<Tuple<double, int>> had = new List<Tuple<double, int>>(); public int Now { get { return had.Count == 0 ? -1 : had[had.Count - 1].Item2; } }
        public void Clear() { had.Clear(); } public void Hear(double at, int percent) { if (percent < Now) had.Clear(); if (percent != Now) had.Add(Tuple.Create(at, percent)); if (had.Count > 12) had.RemoveAt(0); }
        double PerSecond { get { if (had.Count < 3) return 0; var a = had[0]; var b = had[had.Count - 1]; return b.Item1 - a.Item1 < .3 ? 0 : (b.Item2 - a.Item2) / (b.Item1 - a.Item1); } }
        // the window is gone: finished, or called off half-way?
        public bool Finished(double at) { return had.Count > 0 && Now + PerSecond * 1.2 >= 97; }
        public string Says(double at) { double v = PerSecond; if (v <= 0) return ""; double s = (100 - Now) / v - (at - had[had.Count - 1].Item1); return s < 1 ? "" : s < 55 ? Math.Ceiling(s / 5) * 5 + " s left" : s < 3300 ? Math.Ceiling(s / 60) + " min left" : (s / 3600).ToString("0.0", CultureInfo.InvariantCulture) + " h left"; }
    }
    internal static int Percent(string title) { var m = Regex.Match(title ?? "", @"(?<!\d)(\d{1,3})\s?%|%\s?(\d{1,3})(?!\d)"); int n; return m.Success && int.TryParse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, out n) && n <= 100 ? n : -1; }
    static void Look()
    {
        int p = -1; if (Settings.Enabled && Settings.Bool("copy.show", true)) for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "OperationStatusWindow", null)) != IntPtr.Zero;) { if (!IsWindowVisible(h)) continue; var s = new StringBuilder(200); GetWindowText(h, s, 200); p = Math.Max(p, Percent(s.ToString())); }
        double at = Environment.TickCount / 1000.0; if (p < 0) { if (!shown) return; shown = false; tick.Interval = Rest; bool good = pace.Finished(at); pace.Clear(); if (good) ScriptShow.Heard(new ScriptShow.Item { Name = Name, Text = "All done", Done = true }); else ScriptShow.Drop(Name); return; }
        if (!shown) { shown = true; tick.Interval = TimeSpan.FromMilliseconds(300); } pace.Hear(at, p); ScriptShow.Heard(new ScriptShow.Item { Name = Name, Percent = p, Text = pace.Says(at) });
    }
}
