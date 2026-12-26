using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// What kind of music a song is, for the scene that grows out of the record (lively\genres.js). The words of the title say it, or Apple's free music
// search, asked once per song and only when you allowed it (music.kinds.ask). "pop" and "?" leave it to the ears of the page.
static class Kinds
{
    public static readonly string[] Ids = { "drive", "club", "stage", "street", "cafe", "opera", "love", "beach", "mela", "xmas", "chapel" }, Names = { "Night drive", "Club", "Rock concert", "Hip-hop street", "Rain cafe", "Orchestra", "Love garden", "Beach island", "Festival", "Christmas village", "Chapel" };
    static readonly Dictionary<string, string> known = new Dictionary<string, string>(); static bool read; static string asking = ""; static DateTime quiet; static HttpClient http;
    static string FilePath { get { return Path.Combine(Settings.DataDir, "kinds.txt"); } } const int Most = 600;

    const RegexOptions I = RegexOptions.IgnoreCase;
    // the genre as Apple writes it
    internal static string OfGenre(string g)
    {
        g = (g ?? "").ToLowerInvariant(); Func<string, bool> has = w => Regex.IsMatch(g, @"\b(" + w + ")");
        if (g.Length == 0) return "?";
        if (has("holiday|christmas")) return "xmas"; if (has("christian|gospel|worship|praise|ccm|hymn")) return "chapel";
        if (has("bollywood|indian|tamil|telugu|malayalam|hindi|punjabi|kannada|bengali|marathi|devotional|sufi|ghazal|desi|bhangra|carnatic|hindustani")) return "mela";
        if (has("lo-?fi|jazz|blues|bossa|easy listening|lounge|vocal|coffee|r&b|soul")) return "cafe";
        if (has("hip-?hop|rap|trap|drill|grime")) return "street";
        if (has("rock|metal|punk|grunge|hardcore")) return "stage";
        if (has("reggae|dancehall|ska|latin|latino|afro|caribbean|samba|salsa|hawaii|surf|africa|m.sica|tropical")) return "beach";
        if (has("classical|soundtrack|orchestra|opera|score|instrumental|anime|new age|choral|piano|video game")) return "opera";
        if (has("dance|house|techno|trance|edm|dubstep|drum|disco|k-?pop|j-?pop|electro house|hyperpop")) return "club";
        if (has("electronic|synth|phonk|vaporwave|alternative|indie|country|americana|ambient|downtempo")) return "drive";
        if (has("singer|folk|acoustic|romance|ballad")) return "love";
        return has("pop|worldwide|world|new wave|music") ? "pop" : "?";
    }
    // the title, where it says more than the genre does
    internal static string OfTitle(string title, string genre)
    {
        Func<string, bool> has = w => Regex.IsMatch(title ?? "", @"\b(" + w + @")\b", I); bool open = genre == "?" || genre == "pop" || genre == "drive" || genre == "";
        if (has("christmas|xmas|x-mas|jingle bells?|silent night|santa( claus)?|feliz navidad|noel|carols?|let it snow|winter wonderland")) return "xmas";
        if (has("lo-?fi|jazz|rainy (day|night|mood)|coffee ?shop|chillhop")) return "cafe"; if (has("phonk|synth-?wave|night ?drive|nightcall|retrowave")) return "drive";
        if (!open) return genre;
        if (has("hymns?|worship|gospel|psalms?|praise|hosanna|hallelujah|amazing grace|ave maria|jesus|holy")) return "chapel";
        if (has("orchestra|symphony|sonata|nocturne|concerto|soundtrack|theme")) return "opera"; if (has("rap|freestyle|cypher|hip-?hop")) return "street"; if (has("house|techno|trance|remix|club mix|party|dance ?floor|edm")) return "club";
        if (has("rock|metal|guitar solo")) return "stage"; if (has("beach|summer|island|ocean|tropical|reggae")) return "beach"; if (has("midnight|highway|driving|drive|car|road|city|neon|night")) return "drive"; if (has("love|heart|kiss|darling|valentine|marry|lover")) return "love";
        return genre.Length > 0 ? genre : "?";
    }
    // Now: a scene, "pop" or "?" (the page listens), or nothing yet while Apple is asked. Called once a second.
    public static string Now(string title, string artist)
    {
        if (!Settings.Bool("music.kinds", true) || !Settings.Bool("music.worlds", true) || !(Stage.Letters && Stage.Room) && Settings.Get("music.tpl", "off") != "cascade") return ""; string only = Settings.Get("music.kinds.only", ""); if (Ids.Contains(only)) return only;
        bool wait; string g = Look(title, artist, out wait); return wait ? "" : OfTitle(title, OfGenre(g));
    }
    // the genre as far as it is known: "" when Apple has no such song, null when nobody was asked. wait: the answer is on its way
    static string Look(string title, string artist, out bool wait)
    {
        wait = false; var t = Lyrics.Tries(title, artist)[0]; string key = Lyrics.Norm(t.Item2) + "|" + Lyrics.Norm(t.Item1), g; if (key.Length < 3) return null;
        lock (known) { Read(); if (known.TryGetValue(key, out g)) return g; }
        if (!Settings.Bool("music.kinds.ask", false) || DateTime.UtcNow < quiet) return null;
        wait = true; if (asking != key) { asking = key; Ask(key, t.Item1, t.Item2); } return null;
    }
    // what Apple called it, for your month in music; null when nobody asked or there is no such song
    public static string Of(string title, string artist) { var t = Lyrics.Tries(title, artist)[0]; string g; lock (known) { Read(); return known.TryGetValue(Lyrics.Norm(t.Item2) + "|" + Lyrics.Norm(t.Item1), out g) && g.Length > 0 ? g : null; } }
    // Is it music? A browser plays films, lessons and advertisements too, and Windows calls all of them songs. Not known yet counts as no.
    public static bool Music(string title, string artist, string app, double seconds)
    {
        bool? sure = Sure(title, artist, app, seconds); if (sure.HasValue) return sure.Value; bool wait; string g = Look(title, artist, out wait); return !wait && (g == null || g.Length > 0);
    }
    internal static bool? Sure(string title, string artist, string app, double seconds)
    {
        if (!Sources.Odd(app ?? "") && !Regex.IsMatch(app ?? "", "chrome|msedge|firefox|brave|opera|vivaldi", I)) return true;
        if (Regex.IsMatch(artist ?? "", @"\s-\sTopic$|VEVO$", I) || Regex.IsMatch(title ?? "", @"\bofficial (music |lyrics? |hd )?(video|audio|visuali[sz]er)\b|\blyric(s| video)\b", I)) return true;
        if (Regex.IsMatch(title ?? "", @"https?://|\bt\.co/|(^|\s)#\w", I) || seconds > 0 && seconds < 45) return false; return null;
    }
    static async void Ask(string key, string title, string artist)
    {
        try
        {
            await Task.Delay(900); if (asking != key) return;   // skipping through songs asks nothing
            if (http == null) { http = new HttpClient { Timeout = TimeSpan.FromSeconds(6), MaxResponseContentBufferSize = 1 << 20 }; http.DefaultRequestHeaders.UserAgent.ParseAdd("G-Notch"); }
            string js = await http.GetStringAsync("https://itunes.apple.com/search?media=music&entity=song&limit=8&term=" + Uri.EscapeDataString((artist + " " + title).Trim())).ConfigureAwait(false);
            Keep(key, Genre(js, title, artist));
        }
        catch (Exception e) { quiet = DateTime.UtcNow.AddMinutes(3); App.Log("genre: " + (e is TaskCanceledException ? "Apple's search didn't answer in time" : e is HttpRequestException ? "Apple's search can't be reached" : e.Message)); }
        finally { if (asking == key) asking = ""; }
    }
    // the genre of this very song, otherwise of another one by the same artist
    internal static string Genre(string json, string title, string artist)
    {
        var o = new JavaScriptSerializer { MaxJsonLength = 1 << 20 }.DeserializeObject(json) as Dictionary<string, object>; object l; if (o == null || !o.TryGetValue("results", out l) || !(l is object[])) return "";
        Func<Dictionary<string, object>, string, string> s = (d, n) => { object v; return d.TryGetValue(n, out v) ? v as string ?? "" : ""; }; string a = Lyrics.Norm(artist), t = Lyrics.Norm(title);
        var all = ((object[])l).OfType<Dictionary<string, object>>().Where(d => { string b = Lyrics.Norm(s(d, "artistName")); return a.Length == 0 ? Lyrics.Norm(s(d, "trackName")) == t : b.Length > 0 && (b.Contains(a) || a.Contains(b) || b.Length > 3 && t.Contains(b)); }).ToList();   // a video names the singer in its title, and who uploaded it as the artist
        var best = all.FirstOrDefault(d => Lyrics.Norm(s(d, "trackName")).StartsWith(t)) ?? all.FirstOrDefault(); return best == null ? "" : s(best, "primaryGenreName").Replace("\t", " ").Replace("\n", " ");
    }
    static void Read()
    {
        if (read) return; read = true;
        try { if (File.Exists(FilePath)) foreach (var line in File.ReadAllLines(FilePath)) { int i = line.IndexOf('\t'); if (i > 0) known[line.Substring(0, i)] = line.Substring(i + 1); } } catch (Exception e) { App.Log("genre file: " + e.Message); }
    }
    static void Keep(string key, string genre)
    {
        lock (known)
        {
            known[key] = genre; if (known.Count > Most) foreach (var k in known.Keys.Take(known.Count - Most).ToList()) known.Remove(k);
            try { Settings.Write(FilePath, string.Join("\n", known.Select(p => p.Key + "\t" + p.Value))); } catch (Exception e) { App.Log("genre file: " + e.Message); }
        }
    }

    internal static void Test(Action<string, bool> check)
    {
        check("genres: Apple's names lead to a scene", new[] { "Bollywood|mela", "Hip-Hop/Rap|street", "Hard Rock|stage", "Dance|club", "Electronic|drive", "Jazz|cafe", "R&B/Soul|cafe", "Reggae|beach", "Soundtrack|opera", "Classical|opera", "Singer/Songwriter|love", "Pop|pop", "K-Pop|club", "Holiday|xmas", "Christian & Gospel|chapel", "Comedy|?", "|?" }.All(p => OfGenre(p.Split('|')[0]) == p.Split('|')[1]));
        check("genres: a title says more than pop, and less than a clear genre", OfTitle("Midnight City", "pop") == "drive" && OfTitle("Lofi beats to study to", "pop") == "cafe" && OfTitle("Endless Love", "?") == "love" && OfTitle("Love me", "stage") == "stage" && OfTitle("Silent Night", "stage") == "xmas" && OfTitle("Amazing Grace", "pop") == "chapel" && OfTitle("Glove", "pop") == "pop" && OfTitle("Clubhouse", "?") == "?" && OfTitle("", "") == "?");
        string js = "{\"resultCount\":3,\"results\":[{\"artistName\":\"Someone\",\"trackName\":\"Harbour Lights\",\"primaryGenreName\":\"Rock\"},{\"artistName\":\"The Tides\",\"trackName\":\"Other\",\"primaryGenreName\":\"Pop\"},{\"artistName\":\"The Tides & Mara\",\"trackName\":\"Harbour Lights (Live)\",\"primaryGenreName\":\"Jazz\"}]}";
        check("genres: the song itself, then the artist, never somebody else", Genre(js, "Harbour Lights", "The Tides") == "Jazz" && Genre(js, "New one", "The Tides") == "Pop" && Genre(js, "Harbour Lights", "Nobody") == "" && Genre("{}", "a", "b") == "" && Genre("[]", "a", "b") == "");
        check("genres: advertisements and posts are no music, songs are", Sure("Any film", "Someone", "Spotify.exe", 20) == true && Sure("Harbour Lights", "The Tides - Topic", "Chrome", 200) == true && Sure("The Tides - Harbour Lights (Official Video)", "North", "Chrome", 200) == true && Sure("New chocolate, milky and soft", "Sweets", "Chrome", 20) == false && Sure("Look at this https://t.co/abc", "Someone", "Chrome", 90) == false && Sure("Slides, sorted", "Office", "MSEdge", 300) == null && Genre(js, "The Tides Harbour Lights full song", "North Label") == "Pop");
        string page = File.ReadAllText(Path.Combine(Wallpaper.Live, "genres.js")), index = File.ReadAllText(Path.Combine(Wallpaper.Live, "index.html"));
        check("genres: every scene is in the page, with a name and a command", Ids.Length == Names.Length && Ids.All(k => page.Contains("\n    " + k + "(g)")) && index.IndexOf("genres.js") > 0 && index.IndexOf("genres.js") < index.IndexOf("letters.js\"") && Ids.All(k => File.Exists(Path.Combine(Wallpaper.Root, "thumbs", "kind-" + k + ".jpg"))) && Names.All(n => Stage.Say("scene " + n.ToLowerInvariant()).Count() == 1) && !Stage.Say("scene nothing").Any() && Stage.Say("next scene").Count() == 1);
    }
}
