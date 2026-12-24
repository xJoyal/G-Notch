using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

// "reopen": the folders you closed last, windows and tabs of File Explorer. Kept in memory only, gone when G-Notch ends.
static class Reopen
{
    const int Most = 8; static readonly List<string> closed = new List<string>(); static List<string> before = new List<string>(); static bool looking; static System.Windows.Threading.DispatcherTimer clock;
    public static void Start() { clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; clock.Tick += (s, e) => Look(); clock.Start(); }
    // fewer than before: those that are missing were closed. As many as before: you only went to another folder
    internal static List<string> Gone(List<string> before, List<string> now) { if (now.Count >= before.Count) return new List<string>(); var left = now.ToList(); return before.Where(b => !left.Remove(b)).ToList(); }
    internal static void Add(List<string> to, IEnumerable<string> paths) { foreach (string p in paths) { to.RemoveAll(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase)); to.Insert(0, p); } if (to.Count > Most) to.RemoveRange(Most, to.Count - Most); }
    static void Look()
    {
        if (looking || !Settings.Enabled) return; if (Native.FindWindow("CabinetWClass", null) == IntPtr.Zero) { Seen(new List<string>()); return; } looking = true;
        var t = new Thread(() =>
        {
            List<string> now = null; try { now = new List<string>(); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic w in shell.Windows()) { string u = w == null ? null : w.LocationURL; if (!string.IsNullOrEmpty(u) && u.StartsWith("file:")) now.Add(new Uri(u).LocalPath); } }
            catch (Exception) { now = null; }   // a window closed while it was asked: the next look tells
            App.UI.BeginInvoke(new Action(() => { looking = false; if (now != null) Seen(now); }));
        }) { IsBackground = true, Name = "folders" }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    static void Seen(List<string> now) { var gone = Gone(before, now); if (gone.Count > 0 && App.Tracing) App.Log("folders closed: " + gone.Count); Add(closed, gone); before = now; }
    static string Name(string p) { string n = Path.GetFileName(p.TrimEnd('\\')); return n.Length > 0 ? n : p; }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (!Regex.IsMatch(q, "^(reopen|open again|undo close|closed folders?|reopen folders?|last folders?)$", RegexOptions.IgnoreCase)) yield break; if (closed.Count == 0) { yield return new Orders.Order { Glyph = "\uE8B7", Text = "No folder closed yet", Kind = "Folders you close show up here", Act = () => { } }; yield break; }
        foreach (string c in closed.ToList()) { string p = c; yield return new Orders.Order { Glyph = "\uE8B7", Text = "Open " + Name(p) + " again", Kind = p, Act = () => { if (!Directory.Exists(p)) { Osd.Show("\uE783", "This folder is gone", -1); return; } string f = p.TrimEnd('\\'); System.Diagnostics.Process.Start("explorer.exe", "\"" + f + (f.EndsWith(":") ? "\\" : "") + "\""); closed.Remove(p); } }; }
    }
    internal static void Test(Action<string, bool> check)
    {
        Func<string, List<string>> l = s => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(); Func<string, string, string> gone = (a, b) => string.Join(" ", Gone(l(a), l(b))); var kept = new List<string>(); Add(kept, l("a b c d e f g h i")); Add(kept, l("C"));
        check("reopen: what was closed, not where you only went on", gone("a b", "a") == "b" && gone("a a b", "a b") == "a" && gone("a b", "a c") == "" && gone("a", "a b") == "" && gone("a b", "") == "a b"); check("reopen: the last eight, newest first, each once", string.Join(" ", kept) == "C i h g f e d b" && Say("reopen").Any() && !Say("re").Any());
    }
}
