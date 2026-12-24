using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

// The International Space Station where it really is, for the living Earth. wheretheiss.at gives its next nine minutes in one answer, so it is asked once every eight, and only while you see the globe.
static class Station
{
    const int Step = 60, Many = 10; static long from; static List<double[]> path = new List<double[]>(); static bool busy; static DateTime wait;
    static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }
    internal static List<double[]> Parse(string json) { var l = new JavaScriptSerializer().DeserializeObject(json) as object[]; if (l == null) return new List<double[]>(); return l.OfType<Dictionary<string, object>>().Where(d => d.ContainsKey("latitude") && d.ContainsKey("longitude")).Select(d => new[] { Convert.ToDouble(d["latitude"], CultureInfo.InvariantCulture), Convert.ToDouble(d["longitude"], CultureInfo.InvariantCulture) }).Where(p => Math.Abs(p[0]) <= 90 && Math.Abs(p[1]) <= 180).ToList(); }
    static async Task<bool> Fresh()
    {
        if (path.Count == Many && Now - from < 8 * 60) return true; if (busy || DateTime.Now < wait) return false; busy = true; long t = Now;
        try { using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 200000 }) { http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "G-Notch"); var p = Parse(await http.GetStringAsync("https://api.wheretheiss.at/v1/satellites/25544/positions?timestamps=" + string.Join(",", Enumerable.Range(0, Many).Select(i => t + i * Step)))); if (p.Count != Many) throw new FormatException("not " + Many + " places"); path = p; from = t; return true; } }
        catch (Exception e) { App.Log("space station: " + e.Message); wait = DateTime.Now.AddMinutes(2); return false; } finally { busy = false; }
    }
    // what the page needs, or null
    public static async Task<string> Script() { return await Fresh() ? "window.germuOrbit&&germuOrbit(" + from + "," + Step + "," + "[" + string.Join(",", path.Select(p => string.Format(CultureInfo.InvariantCulture, "[{0:0.###},{1:0.###}]", p[0], p[1]))) + "])" : null; }
    public static void Start() { DateTime sent = DateTime.MinValue; bool was = false; var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; t.Tick += async (s, e) => { bool on = Settings.Enabled && Scene.World == "earth" && Desk.Awake; if (on && (!was || (DateTime.Now - sent).TotalSeconds > 40)) { sent = DateTime.Now; string js = await Script(); if (js != null) Desk.Page(js); } was = on; }; t.Start(); }

    // kilometres along the ground
    internal static double Far(double a1, double o1, double a2, double o2) { double k = Math.PI / 180, h = Math.Pow(Math.Sin((a2 - a1) * k / 2), 2) + Math.Cos(a1 * k) * Math.Cos(a2 * k) * Math.Pow(Math.Sin((o2 - o1) * k / 2), 2); return 12742 * Math.Asin(Math.Min(1, Math.Sqrt(h))); }
    static async void Tell()
    {
        Osd.Show("\uE774", "Looking for the space station\u2026", -1); if (!await Fresh()) { Osd.Show("\uE783", "No answer. Are you online?", -1); return; } var p = path[Math.Max(0, Math.Min(Many - 1, (int)((Now - from) / Step)))];
        Osd.Show("\uE774", "Above " + Math.Abs(p[0]).ToString("0") + "\u00B0 " + (p[0] < 0 ? "S" : "N") + ", " + Math.Abs(p[1]).ToString("0") + "\u00B0 " + (p[1] < 0 ? "W" : "E") + (double.IsNaN(Weather.Lat) ? "" : ", " + Far(p[0], p[1], Weather.Lat, Weather.Lon).ToString("N0", CultureInfo.InvariantCulture) + " km from you"), -1);
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(where(?:'?s| is) the (?:iss|space station)|iss|space station)\\??$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE774", Text = "Where is the space station?", Kind = "And how far from you", Act = Tell }; }
}
