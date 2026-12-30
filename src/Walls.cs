using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Wallpapers by kind or by your own words: photos from Wallhaven's open interface (only what it marks as safe), moving ones from motionbgs.com. Nothing is asked before you open this, and every file goes through Microsoft Defender.
static class Walls
{
    public class Item { public string Title = "", Thumb = "", File = "", Page = "", Size = ""; public bool Film; }
    // the name you see, what Wallhaven is asked, its kinds (general, anime, people), and the page of moving ones
    public static readonly string[][] Kinds = { new[] { "Nature", "nature landscape", "100", "tag:nature/" }, new[] { "Anime", "", "010", "tag:anime/" }, new[] { "Space", "space", "100", "tag:space/" }, new[] { "Movies", "movies", "100", "tag:superhero/" }, new[] { "Games", "video games", "110", "tag:games/" }, new[] { "City", "cityscape", "110", "tag:city/" }, new[] { "Cars", "car", "100", "tag:car/" }, new[] { "Fantasy", "fantasy art", "110", "tag:fantasy/" }, new[] { "Animals", "animals", "100", "tag:animal/" }, new[] { "Abstract", "abstract", "100", "tag:abstract/" }, new[] { "Minimal", "minimalism", "100", "search?q=minimal" } };
    const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"; static HttpClient Http(int seconds) { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(seconds) }; h.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", Agent); return h; }
    static bool From(string url, string host) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && (u.Host == host || u.Host.EndsWith("." + host, StringComparison.Ordinal)); }

    // kind: a number of Kinds, or -1 for your own words
    static string PhotoUrl(int kind, string words, int page, int seed) { string q = kind < 0 ? words : Kinds[kind][1]; return "https://wallhaven.cc/api/v1/search?purity=100&atleast=1920x1080&ratios=16x9,16x10&categories=" + (kind < 0 ? "110" : Kinds[kind][2]) + "&page=" + page + (seed > 0 ? "&sorting=random&seed=" + seed : kind < 0 ? "&sorting=relevance" : LessAi ? "&sorting=favorites" : "&sorting=toplist&topRange=1y") + (q.Length > 0 ? "&q=" + Uri.EscapeDataString(q) : ""); }
    internal static string FilmUrl(int kind, string words, int page) { string at = kind < 0 ? "search?q=" + Uri.EscapeDataString(words) : Kinds[kind][3]; return "https://motionbgs.com/" + (page <= 1 ? at : at.StartsWith("tag:") ? at + page + "/" : at + "&page=" + page); }
    // The site already leaves out what is marked as AI, and marks nothing else. What always holds is the date: a picture from before mid-2022 is older than the AI picture makers
    public static bool LessAi { get { return Settings.Bool("walls.lessai", false); } }
    internal static bool Older(string added) { return string.CompareOrdinal(added, "2022-07") < 0 && added.Length > 9; }
    // black with white words, and lit up white with black words when it is on
    // photos: asked at the click. Only photos from the web carry a date, elsewhere the switch is kept for them and says so
    public static Border AiPill(Func<bool> photos, Action changed, Action<string> tell)
    {
        Border b = null; Action paint = () => { bool on = LessAi; b.Background = on ? Brushes.White : Brushes.Black; ((TextBlock)b.Child).Foreground = on ? Brushes.Black : Brushes.White; b.Effect = on ? new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.White, BlurRadius = 20, ShadowDepth = 0, Opacity = .85 } : null; };
        b = Kit.Pill("Less AI", () => { Settings.Set("walls.lessai", !LessAi); paint(); if (photos()) changed(); else tell(LessAi ? "Less AI is on, for web photos only" : ""); }); ((Tap)b).Hands.On = () => LessAi; b.CornerRadius = new CornerRadius(15); b.BorderBrush = Mat.S(Color.FromArgb(0x3C, 255, 255, 255)); b.BorderThickness = new Thickness(1); b.Margin = new Thickness(10, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = "Only photos added before July 2022, before AI pictures"; paint(); return b;
    }
    internal static List<Item> Photos(string json, out bool more, bool old = false)
    {
        var l = new List<Item>(); var d = new JavaScriptSerializer { MaxJsonLength = 8000000 }.Deserialize<Dictionary<string, object>>(json); object o, m; more = false; if (!d.TryGetValue("data", out o) || !(o is ArrayList)) return l; if (d.TryGetValue("meta", out m) && m is Dictionary<string, object>) { var x = (Dictionary<string, object>)m; more = Convert.ToInt32(x["current_page"], CultureInfo.InvariantCulture) < Convert.ToInt32(x["last_page"], CultureInfo.InvariantCulture); }
        foreach (var x in ((ArrayList)o).OfType<Dictionary<string, object>>()) { Func<string, string> g = k => { object v; return x.TryGetValue(k, out v) ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }; object t; string thumb = x.TryGetValue("thumbs", out t) && t is Dictionary<string, object> && ((Dictionary<string, object>)t).ContainsKey("large") ? ((Dictionary<string, object>)t)["large"] as string : ""; if (g("purity") != "sfw" || !From(g("path"), "wallhaven.cc") || !From(thumb, "wallhaven.cc") || old && !Older(g("created_at"))) continue; l.Add(new Item { Thumb = thumb, File = g("path"), Page = g("url"), Size = g("resolution").Replace("x", " \u00D7 ") }); } return l;
    }
    // the large tiles of the page; the small round ones beside them are only its menu
    internal static List<Item> Films(string html) { var l = new List<Item>(); foreach (Match m in Regex.Matches(html, @"/i/c/364x205/media/(\d{1,9})/([a-z0-9-]{2,120})(?:\.\d+x\d+)?\.jpg(?!\.)")) { string id = m.Groups[1].Value, name = m.Groups[2].Value; if (l.Any(i => i.File.EndsWith("/" + id))) continue; l.Add(new Item { Film = true, Title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.Replace('-', ' ')), Thumb = "https://motionbgs.com" + m.Value, File = "https://motionbgs.com/dl/hd/" + id, Page = "https://motionbgs.com/" + name, Size = "Full HD" }); } return l; }
    public class Found { public List<Item> Items; public bool More; public int Page; }   // Page: the last one it looked at
    // null: no answer
    // Now and then a connection to such a site just hangs. So: a few seconds, then another one, three times. null: there is no such page
    // Eight at a time over connections that stay open: sixty new ones at once for the pictures of a page, and the site let a third of them wait. The preview film has its own
    static readonly HttpClient pages = Http(100), films = Http(100); static readonly SemaphoreSlim eight = new SemaphoreSlim(8);
    static async Task<byte[]> Get(string url, int seconds) { System.Net.ServicePointManager.FindServicePoint(new Uri(url)).ConnectionLimit = 18; for (int n = 1; ; n++) { if (n > 1) await Task.Delay(700 * (n - 1)); await eight.WaitAsync(); try { using (var late = new CancellationTokenSource(seconds * 1000)) using (var r = await pages.GetAsync(url, late.Token)) { if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return null; r.EnsureSuccessStatusCode(); return await r.Content.ReadAsByteArrayAsync(); } } catch (Exception) { if (n == 3) throw; } finally { eight.Release(); } } }
    // a page can have nothing old enough: then the next one, a few times
    public static async Task<Found> Ask(bool film, int kind, string words, int page, int seed = 0) { for (int n = 0; ; n++, page++) { var f = await Ask_(film, kind, words, page, seed); if (f == null) return null; f.Page = page; if (f.Items.Count > 0 || !f.More || n == 4) return f; } }
    static async Task<Found> Ask_(bool film, int kind, string words, int page, int seed) { try { var b = await Get(film ? FilmUrl(kind, words, page) : PhotoUrl(kind, words, page, seed), 6); if (b == null) return new Found { Items = new List<Item>() }; string s = Encoding.UTF8.GetString(b); if (!film) { bool more; var l = Photos(s, out more, LessAi); return new Found { Items = l, More = more }; } var f = Films(s); return new Found { Items = f, More = f.Count >= 20 && Regex.IsMatch(s, @"href=""?/[^ >""]*[/=]" + (page + 1) + @"/?[ >""]") }; } catch (Exception e) { App.Log("wallpapers: " + e.Message); return null; } }
    // What a window shows, a new selection at every opening: it begins at any page of a kind, goes on to the last and around to where it began, and what you have not had yet comes first.
    // Only the names of what was shown are kept, never a picture. shortcut: 24 pages of videos and 14 of photos to begin in, more when the sites show their real number
    public class Tour
    {
        int start, page; bool round; static readonly string File_ = Path.Combine(Settings.DataDir, "walls-shown.txt"); static List<string> had; static readonly Dictionary<string, int> ends = new Dictionary<string, int>();   // the last page of a kind, once it was met
        public async Task<Found> Next(bool film, int kind, string words, bool first)
        {
            if (had == null) try { had = System.IO.File.Exists(File_) ? System.IO.File.ReadAllLines(File_).ToList() : new List<string>(); } catch (IOException) { had = new List<string>(); }
            Found f; if (!first) f = await Ask(film, kind, words, page + 1);
            else
            {
                bool one = kind < 0 || film && !Kinds[kind][3].StartsWith("tag:"); string key = film + "" + kind; int last; if (!ends.TryGetValue(key, out last)) last = film ? 24 : 14; start = one ? 1 : 1 + Quick.Any(last); round = false;
                for (int n = 0; ; n++) { f = await Ask(film, kind, words, start); if (f == null || start == 1) break; if (f.Items.Count == 0) { ends[key] = last = start - 1; start = (start + 1) / 2; continue; } if (!f.More) { ends[key] = last = start; if (f.Items.Count < 12) { start--; continue; } } if (n > 5 || f.Items.Count(i => had.Contains(Id(i))) * 2 <= f.Items.Count) break; start = 1 + Quick.Any(last); }
            }
            if (f == null) return null; page = f.Page; if (round && page >= start - 1) f.More = false; else if (!round && !f.More && start > 1) { round = true; page = 0; f.More = true; }
            f.Items = Order(f.Items, had, kind < 0 ? 0 : 1 + Quick.Any(9999)); foreach (var i in f.Items) { had.Remove(Id(i)); had.Add(Id(i)); } if (had.Count > 900) had.RemoveRange(0, had.Count - 900); try { System.IO.File.WriteAllLines(File_, had); } catch (IOException) { } catch (UnauthorizedAccessException) { } return f;
        }
        static string Id(Item i) { return i.File.Substring(i.File.LastIndexOf('/') + 1); }
        // new ones first; mixed, unless dice is 0 (your own words: the best match stays in front)
        internal static List<Item> Order(List<Item> l, List<string> had, int dice) { var r = new Random(dice); return l.OrderBy(i => had.Contains(Id(i))).ThenBy(i => dice == 0 ? 0 : r.Next()).ToList(); }
    }
    // A picture holds on to the stream it came from, with the whole file in it (an original can be 20 MB), so the stream is emptied once the pixels are there
    internal static BitmapSource Decode(byte[] raw, int wide) { var m = new MemoryStream(); m.Write(raw, 0, raw.Length); m.Position = 0; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = wide; b.StreamSource = m; b.EndInit(); b.Freeze(); m.SetLength(0); m.Capacity = 0; return b; }
    public static async Task<BitmapSource> Small(string url, int wide) { try { var raw = await Get(url, 7); if (raw == null) return null; return await Task.Run(() => Decode(raw, wide)); } catch (Exception) { return null; } }

    // the small film the site shows for a moving one: about 1.5 MB. null: this is not one of its own
    internal static string Glimpse(Item i) { var m = Regex.Match(i.File, @"^https://motionbgs\.com/dl/hd/(\d{1,9})$"); var n = Regex.Match(i.Page, @"^https://motionbgs\.com/([a-z0-9-]{2,120})$"); return i.Film && m.Success && n.Success ? "https://motionbgs.com/media/" + m.Groups[1].Value + "/" + n.Groups[1].Value + ".960x540.mp4" : null; }
    // The site sends about 200 KB a second over one connection, and now and then one hangs: so in pieces at the same time, each asked again after eight seconds
    const int Piece = 125000; static readonly SemaphoreSlim turns = new SemaphoreSlim(10);   // the eight seconds begin when a piece has its turn, not while it waits in line
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long[]> parts = new System.Collections.Concurrent.ConcurrentDictionary<string, long[]>();   // there already, and the whole
    public static double Part(Item i) { long[] v; string url = Glimpse(i); return url != null && parts.TryGetValue(url, out v) && v[1] > 0 ? Math.Min(1, v[0] / (double)v[1]) : 0; }
    // how long the whole film is, and this piece of it: empty when it lies behind the end
    static async Task<KeyValuePair<long, byte[]>> Part(string url, long from) { for (int n = 1; ; n++) { await turns.WaitAsync(); try { using (var late = new CancellationTokenSource(8000)) using (var q = new HttpRequestMessage(HttpMethod.Get, url)) { q.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(from, from + Piece - 1); using (var r = await films.SendAsync(q, late.Token)) { if (r.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable) return new KeyValuePair<long, byte[]>(0, new byte[0]); r.EnsureSuccessStatusCode(); var c = r.Content.Headers.ContentRange; if (c == null || c.From != from || c.Length == null) throw new InvalidOperationException("not the piece asked for"); var got = await r.Content.ReadAsByteArrayAsync(); parts.AddOrUpdate(url, new[] { got.Length, c.Length.Value }, (k, v) => new[] { v[0] + got.Length, c.Length.Value }); return new KeyValuePair<long, byte[]>(c.Length.Value, got); } } } catch (Exception) { if (n == 3) throw; } finally { turns.Release(); } } }
    internal static IEnumerable<long> Starts(long from, long to) { for (long at = from; at < to; at += Piece) yield return at; }
    static async Task<byte[]> Pieces(string url, long from, long to) { return (await Task.WhenAll(Starts(from, to).Select(at => Part(url, at)))).SelectMany(p => p.Value).ToArray(); }
    // The first 500 KB, three or four seconds, are enough for a small tile when the film's index comes before its pictures. Else, or for the whole screen: all of it
    internal static bool Begins(byte[] b) { for (long at = 0; at + 8 <= b.Length; ) { string kind = Encoding.ASCII.GetString(b, (int)at + 4, 4); long size = (long)b[at] << 24 | (long)b[at + 1] << 16 | (long)b[at + 2] << 8 | b[at + 3]; if (kind == "moov") return at + size < b.Length; if (kind == "mdat" || size < 8) return false; at += size; } return false; }
    static async Task<byte[]> Film(string url, bool whole) { System.Net.ServicePointManager.FindServicePoint(new Uri(url)).ConnectionLimit = 18; var one = await Task.WhenAll(Starts(0, 4 * Piece).Select(at => Part(url, at))); long all = one[0].Key; var b = one.SelectMany(p => p.Value).ToArray(); if (all > 12 << 20) return null; if (b.Length < all && (whole || !Begins(b))) b = b.Concat(await Pieces(url, 4 * Piece, all)).ToArray(); return b.Length == all || b.Length == 4 * Piece ? b : null; }
    // on this PC and checked, or null
    static readonly Dictionary<string, Task<string>> seeing = new Dictionary<string, Task<string>>();   // left and entered again while it loads: the same one, not a second
    public static Task<string> See(Item i, bool whole = true) { Task<string> t; string k = i.File + whole; if (seeing.TryGetValue(k, out t) && !t.IsCompleted) return t; return seeing[k] = See_(i, whole); }
    static async Task<string> See_(Item i, bool whole) { string url = Glimpse(i), at = url == null ? null : Path.Combine(Path.GetTempPath(), "gnotch-see-" + Regex.Match(url, @"\d+").Value + (whole ? "" : "-begin") + ".mp4"); if (at == null) return null; if (System.IO.File.Exists(at)) return at; long[] was; parts.TryRemove(url, out was); try { var b = await Film(url, whole); if (b == null || b.Length < 12 || b.Length > 12 << 20 || Encoding.ASCII.GetString(b, 4, 4) != "ftyp") return null; return await Task.Run(() => { System.IO.File.WriteAllBytes(at, b); if (Wallpaper.Clean(at)) return at; System.IO.File.Delete(at); return null; }); } catch (Exception e) { App.Log("wallpaper preview: " + e.Message); return null; } }
    public static void Unsee() { try { foreach (var f in Directory.GetFiles(Path.GetTempPath(), "gnotch-see-*.mp4")) System.IO.File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    // ---- taking one ----
    static async Task Fetch(string url, string to, Action<double> part) { using (var h = Http(600)) using (var r = await h.GetAsync(url, HttpCompletionOption.ResponseHeadersRead)) { r.EnsureSuccessStatusCode(); long all = r.Content.Headers.ContentLength ?? 0, got = 0; if (all > 300L << 20) throw new InvalidOperationException("larger than 300 MB"); int n, shown = -1; var b = new byte[81920]; using (var s = await r.Content.ReadAsStreamAsync()) using (var f = System.IO.File.Create(to)) while ((n = await s.ReadAsync(b, 0, b.Length)) > 0) { f.Write(b, 0, n); got += n; if (got > 300L << 20) throw new InvalidOperationException("larger than 300 MB"); int p = all > 0 ? (int)(got * 100 / all) : 0; if (p != shown && part != null) { shown = p; part(p / 100.0); } } } }
    // beside the desktop page for a look, checked. Its name there, or null
    public static async Task<string> Trial(Item i, Action<double> part)
    {
        string name = "try-" + DateTime.UtcNow.Ticks + (i.Film ? ".mp4" : ".jpg"), to = Path.Combine(Wallpaper.Live, name), at = Path.Combine(Path.GetTempPath(), "gnotch-wall-" + Guid.NewGuid().ToString("N") + ".part"); try
        {
            WallTry.Clear(); if (i.Film) { string f = await See(i); if (f == null) return null; await Task.Run(() => System.IO.File.Copy(f, to)); return name; }
            if (i.File.StartsWith("http")) await Fetch(i.File, at, part); else await Task.Run(() => System.IO.File.Copy(i.File, at)); if (!await Task.Run(() => Wallpaper.Clean(at))) return null; System.IO.File.Move(at, to); return name;
        }
        catch (Exception e) { App.Log("wallpaper preview: " + e.Message); return null; } finally { try { System.IO.File.Delete(at); } catch (IOException) { } }
    }
    static readonly string Kept = Path.Combine(Wallpaper.Root, "wallpapers", "videos");
    // null when it is on the desktop, else what went wrong
    public static async Task<string> Take(Item i, Action<double> part)
    {
        if (!Wallpaper.On) return "Wallpapers are off in the settings"; string at = Path.Combine(Path.GetTempPath(), "gnotch-wall-" + Guid.NewGuid().ToString("N") + ".part"); try
        {
            await Fetch(i.File, at, part); if (!i.Film) { bool ok = await Task.Run(() => Wallpaper.Put(at, "own-" + DateTime.UtcNow.Ticks, new DateTime(2000, 1, 1))); if (!ok) return "Defender did not like this file"; Settings.Set("live.on", false, "ascii.on", false, "wallpaper.keep", true); await App.NextWallpaper(); return null; }
            string to = Path.Combine(Kept, Regex.Replace(i.Page.Substring(i.Page.LastIndexOf('/') + 1), "[^a-z0-9-]", "") + ".mp4"); bool good = await Task.Run(() => { Directory.CreateDirectory(Kept); using (var f = System.IO.File.OpenRead(at)) { var b = new byte[12]; if (f.Read(b, 0, 12) < 12 || Encoding.ASCII.GetString(b, 4, 4) != "ftyp") throw new InvalidOperationException("not a video"); } if (!Wallpaper.Clean(at)) return false; if (System.IO.File.Exists(to)) return true; System.IO.File.Move(at, to); return true; }); if (!good) return "Defender did not like this file"; Settings.Set("live.video", to, "live.on", true, "ascii.on", false); Tidy(to); return null;
        }
        catch (Exception e) { App.Log("wallpaper: " + e.Message); return "It could not be loaded"; } finally { try { System.IO.File.Delete(at); } catch (IOException) { } }
    }
    // ---- a new moving one every day: any of these kinds, one you have not had lately, drawn in letters if you like it so ----
    public static readonly string[] Sizes = { "Fine", "Medium", "Large" }; static readonly string[] Daily_ = { "Space", "City", "Fantasy", "Nature", "Movies", "Anime", "Abstract" }; static bool looking;
    internal static bool Due(string last, DateTime now) { return last != now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    internal static Item Choose(List<Item> l, string[] had, int dice) { var fresh = l.Where(i => !had.Contains(i.Page)).ToList(); return fresh.Count == 0 ? null : fresh[Math.Abs(dice % fresh.Count)]; }
    // called now and then; tries again the next time when there is no internet
    public static async Task<string> Daily(bool now = false)
    {
        if (looking || !Wallpaper.On || !now && (!Settings.Bool("live.daily", false) || !Settings.Bool("live.on", false) || !Due(Settings.Get("live.day", ""), DateTime.Now))) return "not now"; looking = true;
        try
        {
            var had = Settings.Get("live.had", "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); for (int n = 0; n < 4; n++) { int kind = Array.FindIndex(Kinds, k => k[0] == Daily_[Quick.Any(Daily_.Length)]); var f = await Ask(true, kind, "", Kinds[kind][3].StartsWith("tag:") ? 1 + Quick.Any(4) : 1); if (f == null) return "No answer from the web"; var i = Choose(f.Items, had, Quick.Any(9999)); if (i == null) continue; string wrong = await Take(i, null); if (wrong != null) return wrong; Settings.Set("live.day", DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "live.had", string.Join(" ", new[] { i.Page }.Concat(had).Take(40))); App.Log("today's video: " + i.Page); return null; }
            return "Nothing new today";
        }
        finally { looking = false; }
    }
    public static void Start() { var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) }; t.Tick += async (s, e) => { t.Interval = TimeSpan.FromMinutes(30); await Daily(); }; t.Start(); }

    // the one before stays too, so going back to it is quick; a film can be 40 MB
    static void Tidy(string now) { try { foreach (var f in new DirectoryInfo(Kept).GetFiles("*.mp4").Where(f => !f.FullName.Equals(now, StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => f.LastWriteTimeUtc).Skip(1)) f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static async Task<string> Own(string file) { if (Trim.Film(file)) { Settings.Set("live.video", file, "live.on", true, "ascii.on", false); return null; } try { bool ok = await Task.Run(() => { string at = Path.GetTempFileName(); try { System.IO.File.Copy(file, at, true); return Wallpaper.Put(at, "own-" + DateTime.UtcNow.Ticks, new DateTime(2000, 1, 1)); } finally { System.IO.File.Delete(at); } }); if (!ok) return "Defender did not like this file"; Settings.Set("live.on", false, "ascii.on", false, "wallpaper.keep", true); await App.NextWallpaper(); return null; } catch (Exception e) { App.Log("wallpaper: " + e.Message); return "This picture can't be read"; } }
    // the photos and nature videos G-Notch begins with
    public static void Back(bool film) { if (film) Settings.Set("live.video", "", "live.on", true, "ascii.on", false); else { Settings.Set("wallpaper.from", "", "wallpaper.keep", false, "live.on", false, "ascii.on", false); App.NextWallpaper(); } }

    // from the trace commands: one moving and one still, then this picture again
    internal static async void Test(string back) { foreach (bool film in new[] { true, false }) { var f = await Ask(film, 1, "", 1); if (f == null || f.Items.Count == 0) { App.Log("walls test: none"); continue; } var w = System.Diagnostics.Stopwatch.StartNew(); string wrong = await Take(f.Items[film ? 2 : 3], null); App.Log("walls test: " + (film ? "film " : "photo ") + (wrong ?? "taken") + " after " + w.ElapsedMilliseconds + " ms, live " + Settings.Get("live.on", "") + " " + Path.GetFileName(Settings.Get("live.video", "")) + ", now " + Path.GetFileName(Wallpaper.Current() ?? "")); await Task.Delay(9000); } string r = await Own(back); App.Log("walls test: back " + (r ?? "ok")); }

    // with the real sites: every kind opened three times, then one kind to its end. How much of what comes first was there before?
    internal static async Task TourTest(string to)
    {
        var o = new StringBuilder(); foreach (bool film in new[] { !System.IO.File.Exists(to + "-photos") }) for (int k = 0; k < Kinds.Length; k++)
        {
            var had = new HashSet<string>(); int again = 0, all = 0; string at = ""; for (int n = 0; n < 3; n++) { var w = System.Diagnostics.Stopwatch.StartNew(); var f = await new Tour().Next(film, k, "", true); if (f == null || f.Items.Count == 0) { at += " nothing"; continue; } var l = f.Items.Take(16).Select(i => i.File).ToList(); again += l.Count(had.Contains); all += l.Count; foreach (var x in l) had.Add(x); at += " " + f.Page + " (" + f.Items.Count + ", " + w.ElapsedMilliseconds + " ms)"; await Task.Delay(700); }
            o.AppendLine((film ? "video " : "photo ") + Kinds[k][0] + ": " + again + " of " + all + " again; pages" + at); System.IO.File.WriteAllText(to, o.ToString());
        }
        var t = new Tour(); var seen = new List<string>(); int pages = 0; Found g; do { g = await t.Next(true, 5, "", pages == 0); if (g == null) break; pages++; seen.AddRange(g.Items.Select(i => i.File)); } while (g.More && pages < 40); o.AppendLine("all of City: " + pages + " pages, " + seen.Count + " videos, " + seen.Distinct().Count() + " different"); System.IO.File.WriteAllText(to, o.ToString());
    }

    // ---- a new one at every sign-in: from is a kind's name, or ?words ----
    public static string Slug(string from) { return Regex.Replace(from.ToLowerInvariant(), @"[^\p{L}\d]+", "-").Trim('-'); }
    public static async Task<int> Refill(string from) { int kind = from.StartsWith("?") ? -1 : Array.FindIndex(Kinds, k => k[0] == from), added = 0; if (kind < 0 && !from.StartsWith("?")) return 0; var f = await Ask(false, kind, from.TrimStart('?'), 1, Quick.Any(900000) + 1); if (f == null) return 0; foreach (var i in f.Items.Take(5)) { string at = Path.GetTempFileName(); try { await Fetch(i.File, at, null); if (await Task.Run(() => Wallpaper.Put(at, "kind-" + DateTime.UtcNow.Ticks, DateTime.UtcNow))) added++; } catch (Exception e) { App.Log("wallpaper refill: " + e.Message); } finally { try { System.IO.File.Delete(at); } catch (IOException) { } } } return added; }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^(?:(live )?wallpapers?|backgrounds?)(?: (?:of )?(.+))?$", RegexOptions.IgnoreCase); if (!m.Success || Regex.IsMatch(m.Groups[2].Value, "^(next|off|on)$", RegexOptions.IgnoreCase)) yield break; if (Regex.IsMatch(m.Groups[2].Value, "^(show|picker|gallery)$", RegexOptions.IgnoreCase)) { yield return new Orders.Order { Glyph = "\uE8B9", Text = "Wallpaper show", Kind = "Over the whole screen, in eleven styles", Act = WallShow.Start }; yield break; } string w = m.Groups[2].Value.Trim(); bool film = m.Groups[1].Success; yield return new Orders.Order { Glyph = "\uE8B9", Text = w.Length == 0 ? "Browse wallpapers" : "Find " + (film ? "live " : "") + "wallpapers: " + w, Kind = "Anime, space, movies and more", Act = () => App.Open(new WallsPanel(film, w)) }; }
}

class WallsPanel : DropPanel
{
    const double Wide = 201, Tall = 113; readonly TextBox find = Kit.Input("Your own words: samurai, cherry blossom, Spirited Away"); readonly WrapPanel kinds = new WrapPanel { Margin = new Thickness(0, 10, 0, 8) }, ways = new WrapPanel(), grid = new WrapPanel(); readonly StackPanel under = new StackPanel { Margin = new Thickness(0, 4, 0, 4) }; readonly ScrollViewer view; readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.SemiBold); readonly Border auto, ai; readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) }; bool film, more, busy, loading; int kind, turn, shown; Walls.Tour tour;
    public WallsPanel(bool film, string words) : base(900)
    {
        Title = "Wallpapers"; ConfigWindow.ThinBars(this); this.film = film; kind = Math.Max(0, Array.FindIndex(Walls.Kinds, k => k[0] == Settings.Get("walls.kind", "Anime"))); var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(ways, Dock.Right); head.Children.Add(ways); ways.Children.Add(Kit.Pill("Full screen", () => { bool f = this.film; string w = Words; Close(); App.Open(new WallShow(f, w)); })); foreach (string s in new[] { "Photos", "Live videos" }) { bool f = s != "Photos"; ways.Children.Add(Kit.Pill(s, () => { if (this.film == f) return; this.film = f; Look(); })); } var shut = UI.IconButton("\uE711", 13, Leave, "Close"); System.Windows.Automation.AutomationProperties.SetName(shut, "Close"); shut.VerticalAlignment = VerticalAlignment.Top; ways.Children.Add(shut); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); Body.Children.Add(find);
        for (int i = 0; i < Walls.Kinds.Length; i++) { int n = i; kinds.Children.Add(Kit.Pill(Walls.Kinds[i][0], () => { kind = n; Settings.Set("walls.kind", Walls.Kinds[n][0]); wait.Stop(); find.Text = ""; wait.Stop(); Look(); })); } Body.Children.Add(kinds); view = new ScrollViewer { Content = new StackPanel { Children = { grid, under } }, Height = Math.Max(300, Math.Min(500, Scr.H - 330)), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Body.Children.Add(view);
        var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; var left = new WrapPanel(); left.Children.Add(Kit.Pill("Upload my own", Pick)); left.Children.Add(Kit.Pill("Back to G-Notch's own", () => { Walls.Back(this.film); says.Text = this.film ? "The nature videos are back" : "The daily photos are back"; Mark(); })); auto = Kit.Pill("New one at every sign-in", Auto); left.Children.Add(auto); foot.Children.Add(left); ai = Walls.AiPill(() => !this.film, Look, s => says.Text = s); ai.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ai, Dock.Right); foot.Children.Add(ai); says.HorizontalAlignment = HorizontalAlignment.Right; says.VerticalAlignment = VerticalAlignment.Center; foot.Children.Add(says); Body.Children.Add(foot);
        find.TextChanged += (s, e) => { wait.Stop(); wait.Start(); }; wait.Tick += (s, e) => { wait.Stop(); Look(); }; view.ScrollChanged += (s, e) => { if (more && !loading && view.ScrollableHeight > 0 && view.VerticalOffset > view.ScrollableHeight - 260) Load_(false); }; AllowDrop = true; Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Mine(f[0]); }; Closed += (s, e) => { wait.Stop(); turn++; Unsee(); Walls.Unsee(); }; Loaded += (s, e) => find.Focus(); find.Text = words ?? ""; wait.Stop(); Look();
    }
    string Words { get { return find.Text.Trim(); } } string From { get { return Words.Length > 0 ? "?" + Words : Walls.Kinds[kind][0]; } }
    static void Lit(Border b, bool on) { b.Background = on ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; }
    void Mark() { Lit((Border)ways.Children[1], !film); Lit((Border)ways.Children[2], film); for (int i = 0; i < kinds.Children.Count; i++) Lit((Border)kinds.Children[i], Words.Length == 0 && i == kind); auto.Visibility = film ? Visibility.Collapsed : Visibility.Visible; Lit(auto, !Settings.Bool("wallpaper.keep", false) && Settings.Get("wallpaper.from", "") == From); }
    void Look() { if (Words.Length == 1) return; shown = 0; Unsee(); grid.Children.Clear(); view.ScrollToTop(); says.Text = ""; Mark(); Load_(true); }
    void Note(string s, bool upload) { under.Children.Clear(); if (s == null) return; var t = UI.Text(s, 14, UI.Grey, FontWeights.SemiBold); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(20, grid.Children.Count == 0 ? 130 : 8, 20, 12); under.Children.Add(t); if (!upload) return; var b = Kit.Pill("Upload my own", Pick); b.HorizontalAlignment = HorizontalAlignment.Center; under.Children.Add(b); }
    async void Load_(bool first)
    {
        int my = first ? ++turn : turn; loading = true; if (first) tour = new Walls.Tour();   /* its own: a late answer for the kind before must not turn its pages */ Note(first ? "Looking\u2026" : "More\u2026", false); string q = Words; var f = await tour.Next(film, q.Length > 0 ? -1 : kind, q, first); if (my != turn) return; loading = false; if (f == null) { more = false; Note(grid.Children.Count == 0 ? "No answer from the web. Are you online?" : "No more for now", grid.Children.Count == 0); return; } more = f.More; foreach (var i in f.Items) Tile(i); shown += f.Items.Count;
        Note(shown == 0 ? "The web has no " + (film ? "live wallpapers" : "wallpapers") + " for " + (q.Length > 0 ? "\u201C" + q + "\u201D" : Walls.Kinds[kind][0]) + ". You can add your own picture or video." : null, shown == 0); if (more && view.ScrollableHeight <= 0 && grid.Children.Count < 60) Load_(false);
    }
    void Tile(Walls.Item i)
    {
        var zoom = new ScaleTransform(1, 1); var im = new Image { Opacity = 0, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5), RenderTransform = zoom }; Show(im, i.Thumb); var name = UI.Text(i.Title.Length > 0 ? i.Title : i.Size, 11.5, Brushes.White, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis; var foot = new Border { VerticalAlignment = VerticalAlignment.Bottom, Padding = new Thickness(11, 20, 11, 8), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0xD0, 0, 0, 0), 90), Opacity = 0, Child = name };
        var word = UI.Text("", 12.5, Brushes.White, FontWeights.Bold); word.HorizontalAlignment = HorizontalAlignment.Center; word.VerticalAlignment = VerticalAlignment.Center; word.TextWrapping = TextWrapping.Wrap; word.TextAlignment = TextAlignment.Center; word.Margin = new Thickness(8); var fill = new Border { Background = Mat.S(Color.FromArgb(0x70, UI.Accent.Color.R, UI.Accent.Color.G, UI.Accent.Color.B)), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; var veil = new Grid { Background = Mat.S(Color.FromArgb(0xA0, 0, 0, 0)), Visibility = Visibility.Collapsed, Children = { fill, word } }; var g = new Grid { Width = Wide, Height = Tall, Background = UI.Tile, Clip = new RectangleGeometry(new Rect(0, 0, Wide, Tall), 15, 15), Children = { im, foot, veil } }; if (i.Film) { var play = UI.Glyph("\uE768", 11, Brushes.White); play.Margin = new Thickness(0, 9, 10, 0); play.HorizontalAlignment = HorizontalAlignment.Right; play.VerticalAlignment = VerticalAlignment.Top; g.Children.Insert(2, play); }
        double at = 0, to = 0; g.Unloaded += (s, e) => Peek.Stop(g); SpringRun run = null; run = new SpringRun(dt => { at += (to - at) * Math.Min(1, dt * 9); zoom.ScaleX = zoom.ScaleY = 1 + at * .07; foot.Opacity = at; return Math.Abs(to - at) > .005; }); g.MouseEnter += (s, e) => { to = 1; if (Motions.Any) run.Go(); else foot.Opacity = 1; }; g.MouseLeave += (s, e) => { to = 0; if (Motions.Any) run.Go(); else foot.Opacity = 0; }; if (i.Film) { g.MouseEnter += (s, e) => Glimpse(g, i, zoom); g.MouseLeave += (s, e) => Unsee(); }
        var card = UI.Clickable(g, 16, async () => { if (busy) return; busy = true; veil.Visibility = Visibility.Visible; word.Text = "Loading\u2026"; fill.Width = 0; string wrong = await Walls.Take(i, p => { fill.Width = Wide * p; word.Text = p >= 1 ? "Checking\u2026" : Math.Round(p * 100) + "%"; }); busy = false; fill.Width = 0; word.Text = wrong ?? "On your desktop"; says.Text = wrong == null ? i.Film ? "It pauses while windows cover the desktop" : "It stays until you choose another" : ""; Mark(); await Task.Delay(wrong == null ? 1800 : 3200); veil.Visibility = Visibility.Collapsed; }, null); System.Windows.Automation.AutomationProperties.SetName(card, i.Title.Length > 0 ? i.Title : "Wallpaper " + (grid.Children.Count + 1)); card.Margin = new Thickness(0, 0, 8, 8); card.MouseRightButtonUp += (s, e) => { e.Handled = true; Close(); AppId.Launch(i.Page); }; card.ToolTip = "Click to use it. Right-click for its page"; if (i.Film) ToolTipService.SetInitialShowDelay(card, 3000); grid.Children.Add(card); int k = grid.Children.Count; if (Motions.Any && k <= 24) Mat.Pop(card, 30 + k * 22);
    }
    // the moving one under the cursor plays in its tile: a small film of about 1.5 MB, fetched only when you stay on it
    int glimpse; Grid seenIn; Border loads;
    async void Glimpse(Grid g, Walls.Item i, Transform zoom)
    {
        Unsee(); int my = ++glimpse; await Task.Delay(260); if (my != glimpse) return;
        var line = new Border { Height = 3, Width = 0, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Background = UI.Accent, IsHitTestVisible = false }; loads = line; seenIn = g; g.Children.Add(line); UI.Animate(line, WidthProperty, Wide * .9, 2600);
        string f = await Walls.See(i, false); g.Children.Remove(line); if (f == null || my != glimpse || !IsLoaded) return;
        Peek.Play(g, 1, f, zoom);
    }
    void Unsee() { glimpse++; if (loads != null) seenIn.Children.Remove(loads); loads = null; Peek.Stop(seenIn); }
    // from the trace commands: as if the cursor lay on the first four, one after the other
    internal async void TryGlimpse(string to)
    {
        for (int n = 0; n < 130 && grid.Children.Count == 0; n++) await Task.Delay(200); if (grid.Children.Count == 0) { App.Log("glimpse: no tiles"); return; }
        for (int n = 0; n < 4 && n < grid.Children.Count; n++)
        {
            var g = (Grid)((Border)grid.Children[n]).Child; var w = System.Diagnostics.Stopwatch.StartNew(); g.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent }); while ((Peek.Now == null || Peek.Now.Position.Ticks == 0) && w.ElapsedMilliseconds < 15000) await Task.Delay(30); long ms = w.ElapsedMilliseconds; await Task.Delay(1200);
            App.Log("glimpse " + n + ": " + (Peek.Now == null ? "nothing" : "plays after " + ms + " ms, at " + Peek.Now.Position.TotalSeconds.ToString("0.0") + " s") + ", pictures " + grid.Children.OfType<Border>().Count(b => ((Image)((Grid)b.Child).Children[0]).Source != null) + " of " + grid.Children.Count);
            var all = (FrameworkElement)Content; var r = new RenderTargetBitmap((int)all.ActualWidth, (int)all.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(all); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(r)); using (var o = System.IO.File.Create(to + n + ".png")) enc.Save(o); g.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent }); if (Peek.Now != null) App.Log("glimpse: still plays");
        }
        // and the whole films, as the full-screen show takes them
        var l = await Walls.Ask(true, 1, "", 1); foreach (var i in l == null ? new List<Walls.Item>() : l.Items.Take(4).ToList()) { var w = System.Diagnostics.Stopwatch.StartNew(); string f = await Walls.See(i); App.Log("whole film: " + (f == null ? "none" : new System.IO.FileInfo(f).Length + " bytes") + " after " + w.ElapsedMilliseconds + " ms " + Walls.Glimpse(i)); }
        if (!App.Shooting) Close();
    }
    async void Show(Image im, string url) { int my = turn; var b = await Walls.Small(url, (int)(Wide * Scr.K * 1.15)); if (b == null || my != turn) return; im.Source = b; UI.Animate(im, OpacityProperty, 1, 260); }
    void Auto() { bool on = !Settings.Bool("wallpaper.keep", false) && Settings.Get("wallpaper.from", "") == From; if (on) { Settings.Set("wallpaper.keep", true); says.Text = "This one stays"; } else { Settings.Set("wallpaper.from", From, "wallpaper.keep", false, "live.on", false, "ascii.on", false); says.Text = "Getting the first one\u2026"; App.NextWallpaper().ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => says.Text = "A new one from " + (Words.Length > 0 ? "\u201C" + Words + "\u201D" : Walls.Kinds[kind][0]) + " at every sign-in"))); } Mark(); }
    void Pick() { Hold = true; var d = new Microsoft.Win32.OpenFileDialog { Filter = film ? "Videos|*.mp4;*.webm;*.mov;*.mkv|Pictures|*.jpg;*.jpeg;*.png;*.bmp" : "Pictures|*.jpg;*.jpeg;*.png;*.bmp|Videos|*.mp4;*.webm;*.mov;*.mkv" }; bool ok = d.ShowDialog(this) == true; Hold = false; if (ok) Mine(d.FileName); }
    async void Mine(string f) { if (busy) return; busy = true; says.Text = "One moment\u2026"; string wrong = await Walls.Own(f); busy = false; says.Text = wrong ?? "On your desktop"; Mark(); }
}
