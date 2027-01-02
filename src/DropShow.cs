using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Limited-time themes, the part you see: the list comes from the project's own page, the offer is a small window with the theme's film,
// and what you keep lies in data\themes: notch, dock and the moving world behind the icons.
static partial class Drops
{
    internal class Offer : Theme_ { public string Name, About, Zip, Sha, Film, FilmSha; public long Size, FilmSize; }
    const string List_ = "https://raw.githubusercontent.com/xJoyal/G-Notch/main/themes/catalog.json", Files = "https://github.com/xJoyal/G-Notch/releases/download/";
    public static bool On { get { return Settings.Bool("drop.on", true); } }
    internal static List<Offer> All = new List<Offer>(); static DateTime asked; static State state; static bool busy; public static event Action Changed;

    internal static List<Offer> Read(string json)
    {
        var all = new List<Offer>(); Func<Dictionary<string, object>, string, string> s = (d, k) => d.ContainsKey(k) ? Convert.ToString(d[k], CultureInfo.InvariantCulture) : "";
        foreach (var d in ((IEnumerable)new JavaScriptSerializer { MaxJsonLength = 1 << 20 }.DeserializeObject(json)).OfType<Dictionary<string, object>>())
        {
            DateTime from; long size, film; var o = new Offer { Id = s(d, "id"), Name = s(d, "name"), About = s(d, "about"), Zip = s(d, "zip"), Sha = s(d, "sha"), Film = s(d, "film"), FilmSha = s(d, "filmSha") };
            if (!Regex.IsMatch(o.Id, "^[a-z0-9-]{1,40}$") || all.Any(a => a.Id == o.Id) || o.Name.Length == 0 || !DateTime.TryParse(s(d, "from"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out from)) continue;
            if (!o.Zip.StartsWith(Files, StringComparison.Ordinal) || !o.Film.StartsWith(Files, StringComparison.Ordinal) || o.Sha.Length != 64 || o.FilmSha.Length != 64 || !long.TryParse(s(d, "size"), out size) || !long.TryParse(s(d, "filmSize"), out film) || size > 200 << 20 || film > 20 << 20) continue;
            o.From = from; o.Size = size; o.FilmSize = film; all.Add(o);
        }
        return all;
    }

    // what this PC remembers: its secret, the theme on offer, what it has and what it has seen
    internal static State Now_
    {
        get
        {
            if (state != null) return state; var s = new State { Secret = Settings.Get("drop.secret", "") }; if (s.Secret.Length == 0) { s.Secret = Http.Secret(); Settings.Set("drop.secret", s.Secret); }
            s.Round = (int)Settings.Num("drop.round", -1); s.Now = Settings.Get("drop.now", ""); long t; if (long.TryParse(Settings.Get("drop.until", ""), out t) && t > 0 && t < DateTime.MaxValue.Ticks) s.Until = new DateTime(t, DateTimeKind.Utc);
            foreach (string id in Settings.Get("drop.own", "").Split(',').Where(x => x.Length > 0)) s.Own.Add(id);
            foreach (var p in Settings.Get("drop.seen", "").Split(',').Select(x => x.Split(':')).Where(p => p.Length == 2)) if (long.TryParse(p[1], out t) && t > 0 && t < DateTime.MaxValue.Ticks) s.Seen[p[0]] = new DateTime(t, DateTimeKind.Utc);
            return state = s;
        }
    }
    static void Save() { var s = Now_; Settings.Set("drop.round", s.Round, "drop.now", s.Now, "drop.until", s.Until.Ticks, "drop.own", string.Join(",", s.Own.OrderBy(x => x)), "drop.seen", string.Join(",", s.Seen.Select(p => p.Key + ":" + p.Value.Ticks))); if (Changed != null) Changed(); }

    public static Offer Current { get { return On && Open(Now_, DateTime.UtcNow) ? All.FirstOrDefault(o => o.Id == Now_.Now) : null; } }
    public static string Left { get { var t = Now_.Until - DateTime.UtcNow; return Words(t); } }
    internal static string Words(TimeSpan t) { if (t.TotalHours >= 47) return Math.Round(t.TotalDays) + " days left"; if (t.TotalMinutes >= 90) return Math.Round(t.TotalHours) + " hours left"; return Math.Max(1, (int)t.TotalMinutes) + (t.TotalMinutes < 2 ? " minute left" : " minutes left"); }
    static string Path_(string id) { return Path.Combine(Costume.Dir, id); }
    static string FilmOf(string id) { return Path.Combine(Costume.Dir, "film-" + id + ".mp4"); }

    public static void Start() { var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(20) }; t.Tick += (s, e) => Tick(); t.Start(); var first = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) }; first.Tick += (s, e) => { first.Stop(); Tick(); }; first.Start(); }
    static async void Tick()
    {
        if (!On || busy || !Settings.Enabled) return; busy = true;
        try
        {
            if (DateTime.UtcNow - asked > TimeSpan.FromHours(12)) { using (var c = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(30) }) { c.DefaultRequestHeaders.Add("User-Agent", "G-Notch"); using (var r = await c.GetAsync(List_)) { if (r.StatusCode == System.Net.HttpStatusCode.NotFound) { asked = DateTime.UtcNow; return; } r.EnsureSuccessStatusCode(); All = Read(await r.Content.ReadAsStringAsync()); asked = DateTime.UtcNow; } } }
            if (Native.IdleSeconds() > 180 || Native.ForegroundIsFullscreen()) return;   // its three days begin when somebody is there to see it
            if (Look(Now_, All, DateTime.UtcNow) == null) return; Save(); var o = Current; if (o == null) return;
            Notify.Own("germu.drop", o.Name + " is here", "A theme for " + Stay + " days. Take it and it is yours for good.", Tuple.Create<string, Action>("Look", DropWindow.Open));
        }
        catch (System.Net.Http.HttpRequestException) { }   // no internet: again in 20 minutes
        catch (TaskCanceledException) { }
        catch (Exception e) { App.Log("themes: " + (e.InnerException ?? e).Message); }
        finally { busy = false; }
    }

    // the preview's film, once; those of earlier offers go
    internal static void Sweep(string keep) { if (Directory.Exists(Costume.Dir)) foreach (string f in Directory.GetFiles(Costume.Dir, "film-*")) if (f != keep) try { File.Delete(f); } catch (IOException) { } }   // one that still plays goes the next time
    internal static async Task<string> Preview(Offer o) { string to = FilmOf(o.Id); Sweep(to); if (File.Exists(to)) return to; Directory.CreateDirectory(Costume.Dir); string part = to + ".part"; try { await Update.Get(o.Film, o.FilmSize, o.FilmSha, part, p => { }); File.Move(part, to); } finally { if (File.Exists(part)) File.Delete(part); } return to; }

    internal static async Task Take(Offer o, Action<double> progress)
    {
        Directory.CreateDirectory(Costume.Dir); string zip = Path.Combine(Costume.Dir, o.Id + ".zip"), into = Path.Combine(Costume.Dir, o.Id + ".new");
        try
        {
            await Update.Get(o.Zip, o.Size, o.Sha, zip, progress); await Task.Run(() => { Unpack(zip, into); if (Directory.Exists(Path_(o.Id))) Directory.Delete(Path_(o.Id), true); /* not owned yet, so a broken one */ Directory.Move(into, Path_(o.Id)); });
            Costume.Load(Path_(o.Id)); Now_.Own.Add(o.Id); Save(); if (Worn(o.Id)) TakeOff(); Costume.Forget();
        }
        finally { if (File.Exists(zip)) File.Delete(zip); if (Directory.Exists(into)) Directory.Delete(into, true); }
    }
    // only pictures, the film and the one text file, all side by side
    internal static void Unpack(string zip, string into)
    {
        if (Directory.Exists(into)) Directory.Delete(into, true); Directory.CreateDirectory(into); long all = 0;
        using (var z = ZipFile.OpenRead(zip)) foreach (var e in z.Entries) { if (!Regex.IsMatch(e.FullName, @"^[a-z0-9]{1,20}\.(png|txt|mp4)$") || (all += e.Length) > 300 << 20) throw new InvalidDataException("This theme has something in it that does not belong there."); e.ExtractToFile(Path.Combine(into, e.FullName)); }
    }

    public static IEnumerable<string> Mine { get { return Now_.Own.Where(id => Whole(Path_(id)) && !(Worn(id) && Costume.Now == null)).OrderBy(x => x); } }   // worn and not to be read: a picture is broken
    internal static bool Whole(string dir) { return new[] { "skin.txt", "open.png", "card.png", "shut.png", "tray.png", "slot.png" }.All(f => { var i = new FileInfo(Path.Combine(dir, f)); return i.Exists && i.Length > 0; }); }
    // taken, but its files are gone from this PC (a cleaned disk, a broken folder): it can be fetched again
    internal static List<Offer> Lost(IEnumerable<string> own, IEnumerable<string> here, IEnumerable<Offer> all) { return all.Where(o => own.Contains(o.Id) && !here.Contains(o.Id)).ToList(); }
    public static string NameOf(string id) { try { return File.ReadLines(Path.Combine(Path_(id), "skin.txt")).First(l => l.StartsWith("name=")).Substring(5); } catch (Exception) { return id; } }
    public static bool Worn(string id) { return Notch.Style == "theme" && Settings.Get("notch.theme", "") == id; }
    static readonly string[] before = { "notch.style", "live.video", "live.on", "ascii.on" };
    // what to go back to. A theme's world is never that: then the wallpaper from before it counts
    internal static string Before(string[] now, string old) { var o = old.Split('|'); if (now[1].StartsWith(Costume.Dir, StringComparison.OrdinalIgnoreCase)) now = new[] { now[0] }.Concat(o.Length == before.Length ? o.Skip(1) : new[] { "", "0", "0" }).ToArray(); return string.Join("|", now); }
    public static void Wear(string id)
    {
        string film = Path.Combine(Path_(id), "world.mp4"); if (Settings.Get("notch.style", "") != "theme") Settings.Set("drop.before", Before(before.Select(k => Settings.Get(k, "")).ToArray(), Settings.Get("drop.before", "")));
        if (File.Exists(film)) Settings.Set("notch.theme", id, "notch.style", "theme", "live.video", film, "live.on", true, "ascii.on", false); else Settings.Set("notch.theme", id, "notch.style", "theme");
    }
    // back to what was there before
    public static void TakeOff()
    {
        var b = Settings.Get("drop.before", "").Split('|'); bool mine = Settings.Get("live.video", "").StartsWith(Costume.Dir, StringComparison.OrdinalIgnoreCase); if (b.Length != before.Length) b = new[] { "classic", "", "0", "0" };
        if (mine) Settings.Set("notch.style", b[0].Length > 0 ? b[0] : "classic", "live.video", b[1], "live.on", b[2].Length > 0 ? b[2] : "0", "ascii.on", b[3].Length > 0 ? b[3] : "0"); else Settings.Set("notch.style", b[0].Length > 0 ? b[0] : "classic");   // another wallpaper chosen meanwhile stays
    }

    // the part of the settings page, in the card of the notch's styles: what is on offer now, and all you have behind one arrow
    public static void Rows(StackPanel c, Action again)
    {
        var o = Current; if (o != null) Set.Row(c, o.Name, Left + ". Take it and it is yours for good.", Set.Button("Look", DropWindow.Open, true));
        var mine = Mine.ToList(); var lost = Lost(Now_.Own, mine, All); int on = mine.FindIndex(Worn);
        if (mine.Count + lost.Count > 0) Set.Row(c, "Limited-time theme", on >= 0 ? "You are wearing it, in front of the style above." : "Yours for good. Pick one to put it on.", Set.Pick(new[] { "None" }.Concat(mine.Select(NameOf)).Concat(lost.Select(l => l.Name + ", get it back")).ToArray(), on + 1, n => { if (n > mine.Count) { DropWindow.Open(lost[n - 1 - mine.Count]); return; } if (n == 0) TakeOff(); else Wear(mine[n - 1]); again(); }));
        Set.SwitchRow(c, "Tell me about new themes", "Now and then a theme with its own 3D notch, cursor and moving world comes by. You have three days to take it.", "drop.on", On);
    }

    internal static void TestShow(Action<string, bool> check, string temp)
    {
        string a = new string('a', 64), good = "{\"id\":\"red-moon\",\"name\":\"Red Moon\",\"about\":\"x\",\"from\":\"2027-01-02\",\"zip\":\"" + Files + "t/a.zip\",\"size\":9,\"sha\":\"" + a + "\",\"film\":\"" + Files + "t/a.mp4\",\"filmSize\":5,\"filmSha\":\"" + a + "\"}";
        var r = Read("[" + good + "," + good + "," + good.Replace("red-moon", "..") + "," + good.Replace("red-moon", "b").Replace("github.com/xJoyal", "github.com/other") + "]"); check("themes: the list is read, and only this project's own files", r.Count == 1 && r[0].Size == 9 && r[0].From == new DateTime(2027, 1, 2));
        check("themes: one you took whose files are gone can be fetched again, no other", Lost(new[] { "red-moon" }, new string[0], r).Count == 1 && Lost(new[] { "red-moon" }, new[] { "red-moon" }, r).Count == 0 && Lost(new[] { "orbit9" }, new string[0], r).Count == 0);
        { string d8 = Path.Combine(Costume.Dir, "zz-try"); Directory.CreateDirectory(d8); try { string film8 = Path.Combine(d8, "world.mp4"); bool none = Scene.Land(film8) == ""; File.WriteAllText(Path.Combine(d8, "taps.txt"), "{}"); check("themes: a world with a map answers clicks, another film does not", none && Scene.Land(film8).StartsWith("file:///") && Scene.Land(film8).EndsWith("/zz-try/") && Scene.Land("C:\\a\\world.mp4") == ""); } finally { Directory.Delete(d8, true); } }
        string world = Path.Combine(Costume.Dir, "red-moon", "world.mp4"); check("themes: your own wallpaper is remembered, never a theme's", Before(new[] { "ice", "a.mp4", "1", "0" }, "") == "ice|a.mp4|1|0" && Before(new[] { "ice", world, "1", "0" }, "classic|a.mp4|0|1") == "ice|a.mp4|0|1" && Before(new[] { "ice", world, "1", "0" }, "") == "ice||0|0");
        check("themes: the time left in words", Words(TimeSpan.FromDays(2.9)) == "3 days left" && Words(TimeSpan.FromHours(5)) == "5 hours left" && Words(TimeSpan.FromSeconds(20)) == "1 minute left");
        string zip = Path.Combine(temp, "drop-try.zip"), into = Path.Combine(temp, "drop-try"); Action<string> make = n => { File.Delete(zip); using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write("x"); };
        try { make("open.png"); Unpack(zip, into); bool ok = File.Exists(Path.Combine(into, "open.png")); foreach (string bad in new[] { "../a.png", "run.exe", "a/b.png" }) { make(bad); try { Unpack(zip, into); ok = false; } catch (InvalidDataException) { } } check("themes: nothing but pictures and films is unpacked", ok); }
        finally { File.Delete(zip); if (Directory.Exists(into)) Directory.Delete(into, true); }
    }
}

// The offer: the theme's film, its name, how long it is there, and one button.
class DropWindow : Window
{
    static DropWindow open; public static void Open() { Open(Drops.Current); } internal static void Open(Drops.Offer o) { if (o == null && open == null) { ConfigWindow.OpenPage("Notch"); return; } if (open == null) { open = new DropWindow(o); open.Closed += (s, e) => open = null; open.Show(); Motions.FadeIn(open); } open.Activate(); }
    readonly TextBlock left = Set.T("", 12.5, true, null), says = Set.T("Keep it", 14, true, Skin.OnPick), note = Set.T("", 12, false, Skin.Soft); readonly Border fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(23), Background = Skin.Track }; MediaElement film; bool busy, mine, gone;

    internal DropWindow(Drops.Offer o)
    {
        Skin.Refresh(); Title = o.Name; Width = 672; Height = 560; WindowStyle = WindowStyle.None; AllowsTransparency = true; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Brushes.Transparent; FontFamily = UI.Font; UseLayoutRounding = true; says.Foreground = Skin.OnPick;
        var stage = new Grid { Width = 610, Height = 343, Clip = new RectangleGeometry(new Rect(0, 0, 610, 343), 26, 26), Background = Brushes.Black }; var wait = UI.Text("The film is coming\u2026", 13, UI.Grey, FontWeights.Normal); wait.HorizontalAlignment = HorizontalAlignment.Center; wait.VerticalAlignment = VerticalAlignment.Center; stage.Children.Add(wait); var all = new StackPanel { Margin = new Thickness(14) }; all.Children.Add(stage);
        var x = UI.IconButton("\uE711", 11, Close, "Close"); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, 10, 10, 0); x.MouseLeftButtonDown += (s, e) => e.Handled = true; Panel.SetZIndex(x, 1); stage.Children.Add(x);
        var head = new DockPanel { Margin = new Thickness(10, 14, 10, 0) }; left.Text = Drops.Now_.Own.Contains(o.Id) ? "Yours" : Drops.Left; left.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(left, Dock.Right); head.Children.Add(left); head.Children.Add(Set.T(o.Name, 21, true, null)); all.Children.Add(head);
        var about = Set.T(o.About, 13, false, Skin.Soft); about.Margin = new Thickness(10, 3, 10, 12); all.Children.Add(about);
        says.HorizontalAlignment = HorizontalAlignment.Center; says.VerticalAlignment = VerticalAlignment.Center; var button = Set.Press(new Grid { Children = { fill, says } }, 23, () => Go(o), null); button.Height = 46; button.Background = Skin.Pick; all.Children.Add(button); note.TextAlignment = TextAlignment.Center; note.Margin = new Thickness(0, 7, 0, 0); note.Text = Update.Bytes(o.Size) + "  \u00B7  yours for good, on or off whenever you like"; all.Children.Add(note);
        Content = new Border { Margin = new Thickness(16), CornerRadius = new CornerRadius(38), Background = Skin.Back, BorderBrush = Skin.Line, BorderThickness = new Thickness(1), Child = all, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 3, Opacity = .4 } };
        MouseLeftButtonDown += (s, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove(); }; KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); }; Closed += (s, e) => { gone = true; if (film != null) film.Close(); if (mine) Drops.Sweep(null); };
        Play(o, stage);
    }
    async void Play(Drops.Offer o, Grid stage)
    {
        try { string file = await Drops.Preview(o); if (gone) return; film = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, IsMuted = true, Volume = 0, Stretch = Stretch.UniformToFill, Source = new Uri(file) }; film.MediaEnded += (s, e) => { film.Position = TimeSpan.Zero; film.Play(); }; film.MediaOpened += (s, e) => stage.Children[0].Visibility = Visibility.Collapsed; stage.Children.Insert(1, film); film.Play(); }
        catch (Exception e) { App.Log("themes: " + (e.InnerException ?? e).Message); }
    }
    async void Go(Drops.Offer o)
    {
        if (busy) return; if (mine) { Drops.Wear(o.Id); Close(); return; } busy = true;
        try { says.Text = "Coming\u2026"; double wide = ((FrameworkElement)fill.Parent).ActualWidth; await Drops.Take(o, p => fill.Width = Math.Max(0, Math.Min(1, p)) * wide); mine = true; fill.Width = 0; says.Text = "Put it on"; left.Text = "Yours"; }
        catch (Exception e) { App.Log("themes: " + (e.InnerException ?? e).Message); fill.Width = 0; says.Text = "Try again"; note.Text = (e.InnerException ?? e).Message; }
        finally { busy = false; }
    }
}
