using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// What G-Notch itself takes, its web engine included, and what of it is at work just now. The desktop's own look every ten seconds brings the numbers.
static class OwnCost
{
    static readonly Dictionary<int, double> had = new Dictionary<int, double>(); static DateTime at; public static double Mb { get; private set; } public static double Cpu { get; private set; }
    static OwnCost() { Cpu = -1; }
    // part of the whole processor, from the milliseconds each process has used
    internal static double Part(Dictionary<int, double> was, Dictionary<int, double> now, double passed, int cores) { return passed <= 0 ? 0 : Math.Max(0, now.Where(p => was.ContainsKey(p.Key)).Sum(p => Math.Max(0, p.Value - was[p.Key])) / passed / cores); }
    public static void Heard(List<int> ids, double mb)
    {
        var now = new Dictionary<int, double>(); foreach (int id in ids.Distinct()) try { using (var p = Process.GetProcessById(id)) now[id] = p.TotalProcessorTime.TotalMilliseconds; } catch (Exception) { } var t = DateTime.UtcNow; double passed = (t - at).TotalMilliseconds;
        if (had.Count > 0 && passed < 60000) Cpu = Part(had, now, passed, Environment.ProcessorCount); had.Clear(); foreach (var p in now) had[p.Key] = p.Value; at = t; Mb = mb;
    }
    static IEnumerable<string> AtWork()
    {
        if (Season.Snowing) yield return "snow and lights"; else if (Season.OnDesk.Length > 0) yield return "the season"; if (Season.Snowing && Season.World.TreeOn) yield return "the tree"; if (Scene.Chosen.Length > 0) yield return "a living wallpaper"; else if (Settings.Bool("live.on", false)) yield return "a video wallpaper"; if (Media.Playing && Settings.Get("music.tpl", "off") != "off") yield return "the desktop's music"; if (Settings.Bool("ascii.on", false)) yield return "the picture in letters"; if (Settings.Bool("pet.paws", false)) yield return "Germu typing along";
    }
    internal static string Says { get { var l = AtWork().ToList(); return l.Count == 0 ? "Nothing on the desktop moves just now." : "At work now: " + (l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1]) + "." + (LightMode.Aside ? " With fewer pictures, because other programs need the processor." : ""); } }
    internal static string Number { get { return Cpu < 0 ? "Measuring\u2026" : (Cpu * 100).ToString("0.0") + "%   " + Math.Round(Mb) + " MB"; } }
    // a row for the settings that follows along while you see it
    public static void Row(StackPanel card)
    {
        var n = UI.Text(Number, 15, null, FontWeights.SemiBold); n.Foreground = Skin.Text; n.VerticalAlignment = VerticalAlignment.Center; var row = Set.Row(card, "What G-Notch takes", Says, n); row.ToolTip = "Of the whole processor, and memory; its desktop engine included. A new number every ten seconds.";
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (s, e) => { if (!row.IsLoaded) { t.Stop(); return; } n.Text = Number; }; row.Loaded += (s, e) => t.Start(); row.Unloaded += (s, e) => t.Stop();
    }
}
