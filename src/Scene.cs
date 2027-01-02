using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

// Everything Germu draws on the desktop lives in the desktop page (lively\index.html, shown by Desk): live video, the ASCII
// theme, music templates and word-by-word lyrics. Germu only writes two small files the page polls:
//   scene.js  what to show (video file, ASCII photo and look, accent, music template, lyric style)
//   music.js  the song, its cover and its synced lyric lines
// The web engine plays the video (hardware decoding when there is a GPU, software otherwise) and Desk rests the page
// while windows cover the desktop.
static class Scene
{
    static readonly string Dir = Wallpaper.Live;
    public static readonly string[] Videos = { ".mp4", ".webm", ".mov", ".mkv" };
    public static readonly string[] Templates = { "off", "orbit", "edge", "dots", "vinyl", "cassette", "half", "cascade", "stage", "desk", "planet" };
    // Half record, Cascade and Stage are whole scenes that show the sung words themselves, so the lyric style steps aside
    // scenes the page draws itself (lively\worlds.js)
    public static readonly string[] Worlds = { "", "auto", "sky", "sea", "city", "train", "space", "forest", "village", "pond", "aurora", "lanterns", "drive", "earth", "room", "fuji", "balloons", "reef", "sound", "photo" }, WorldNames = { "Off", "Automatic", "Anime sky", "Night sea", "Rainy city", "Night train", "Space", "Firefly forest", "Snowy village", "Koi pond", "Northern lights", "Lantern festival", "Neon drive", "The Earth now", "Lofi room", "Fuji in blossom", "Balloon valley", "Coral reef", "Sea of sound", "Your wallpaper, alive" }; 
    // the same everywhere, or one for each virtual desktop: a desktop that has none of its own shows the common one
    internal static string Key(bool each, string desktop) { return each && desktop != null && desktop.Length > 9 ? "world.at." + desktop.Substring(1, 8).ToLowerInvariant() : null; }
    static string Own { get { return Key(Settings.Bool("world.each", false), Desktops.Now); } }
    public static string Chosen { get { string common = Settings.Get("wallpaper.world", ""), own = Own, w = own == null ? common : Settings.Get(own, common); return Array.IndexOf(Worlds, w) > 0 ? w : ""; } }
    public static void Pick(string w) { Settings.Set(Own ?? "wallpaper.world", w); }

    public static string World { get { string w = Chosen; return w == "auto" ? Media.Playing ? "sound" : ByItself(Weather.Code, DateTime.Now) : w; } }
    // what a scene sounds like: rain at the window, waves, a fire in the village
    internal static string Sound(string world, int hour, int sky = 0) { if (Rains(sky)) return "rain"; switch (world) { case "city": case "room": return "rain"; case "sea": case "pond": case "sound": case "fuji": return "waves"; case "village": return "fire"; case "train": case "drive": return "fan"; case "space": case "aurora": case "earth": case "balloons": case "reef": return "brown"; case "forest": case "lanterns": return "night"; case "sky": return hour < 5 || hour >= 20 ? "night" : null; default: return null; } }
    // the season on the desktop is heard before the scene behind it: rain falls in front
    internal static string Heard(string season, string world) { return season == "Rain" ? "rain" : season == "Fireflies" ? "night" : Sound(world, DateTime.Now.Hour, SkyFor(world)); }
    static string playing;   // begun here, so only this is ended here
    // only while you see the desktop, and never over your music or a sound you chose yourself
    public static void Listen() { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; t.Tick += (s, e) => { string want = Settings.Enabled && Settings.Bool("world.sound", false) && Desk.Awake && !Media.Playing ? Heard(Season.OnDesk, World) : null; if (playing != null && Sounds.Now != playing) playing = null; if (want == playing) return; if (App.Tracing) App.Log("scene sound: " + (want ?? "none") + ", now " + (Sounds.Now ?? "quiet")); if (playing != null) { Sounds.Stop(); playing = null; } if (want != null && Sounds.Now == null) { Sounds.Begin(want); playing = Sounds.Now; } }; t.Start(); }
    // something on the desktop page answers your cursor and your clicks: a scene, or a season
    internal static readonly string[] Tones = { "", "green", "amber", "ice", "accent" }, ToneNames = { "Night", "Green", "Amber", "Ice", "Your colour" };   // the room in letters, all in one colour
    internal static string Tone(string t, System.Windows.Media.Color a) { return t == "green" ? "70,255,130" : t == "amber" ? "255,176,46" : t == "ice" ? "140,214,255" : t == "accent" ? a.R + "," + a.G + "," + a.B : ""; }
    // a theme's world with a map of its blocks (taps.txt) answers too: lively/taps.js
    static string land = ""; internal static string Land(string film) { if (!film.StartsWith(Costume.Dir + "\\", StringComparison.OrdinalIgnoreCase)) return ""; string d = Path.GetDirectoryName(film); return File.Exists(Path.Combine(d, "taps.txt")) ? new Uri(d + "\\").AbsoluteUri : ""; }
    // the page asks for the map with the first touch. It comes from a download, so it is handed over as text to read, never as script
    static string MapCall(string at) { return "window.germuLand&&germuLand(" + new JavaScriptSerializer().Serialize(at) + ",JSON.parse(" + new JavaScriptSerializer { MaxJsonLength = 9000000 }.Serialize(File.ReadAllText(new Uri(at + "taps.txt").LocalPath)) + "))"; }
    internal static bool Answers { get { return World.Length > 0 || land.Length > 0 || Stage.Letters && Stage.Pieces || Settings.Get("music.tpl", "off") == "planet" && Media.HasSession || Season.OnDesk.Length > 0; } }
    // The Earth now: hold it and turn it, the wheel brings it nearer. An icon you drag stays an icon you drag
    static DispatcherTimer hand; static bool held;
    internal static bool Turns { get { return World == "earth" && !(Settings.Get("music.tpl", "off") == "planet" && Media.HasSession); } }
    static void Turn(int how, double x, double y) { Desk.Page(string.Format(System.Globalization.CultureInfo.InvariantCulture, "window.germuGrab&&germuGrab({0},{1:0.0000},{2:0.0000})", how, x, y)); }
    internal static void Grab(double x, double y)
    {
        if (!DeskClick.Bare()) return; held = true; Turn(1, x, y); if (hand == null) { hand = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) }; hand.Tick += (s, e) => { if (!held) { hand.Stop(); return; } var p = System.Windows.Forms.Control.MousePosition; var r = Scr.Px; Turn(2, (p.X - r.X) / (double)r.Width, (p.Y - r.Y) / (double)r.Height); }; } hand.Start();
    }
    internal static void LetGo() { if (!held) return; held = false; Turn(0, 0, 0); }
    internal static void Near(double clicks) { Desk.Page(string.Format(System.Globalization.CultureInfo.InvariantCulture, "window.germuZoom&&germuZoom({0:0.00})", clicks)); }
    // the scene answers your cursor while the desktop is open
    public static void Hand() { var last = new System.Drawing.Point(-1, -1); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; t.Tick += (s, e) => { bool live = Settings.Enabled && Answers && Desk.Awake; t.Interval = TimeSpan.FromMilliseconds(live ? 45 : 600); if (!live) return; var p = System.Windows.Forms.Control.MousePosition; if (p == last) return; last = p; var r = Scr.Px; Desk.Page(string.Format(System.Globalization.CultureInfo.InvariantCulture, "window.germuHand&&germuHand({0:0.0000},{1:0.0000})", (p.X - r.X) / (double)r.Width, (p.Y - r.Y) / (double)r.Height)); }; t.Start(); }
    internal static string After(string w) { var l = Worlds.Skip(2).ToArray(); return l[(Array.IndexOf(l, w) + 1) % l.Length]; }
    public static void Next() { string w = After(World); Pick(w); Osd.Show("\uE91B", WorldNames[Array.IndexOf(Worlds, w)], -1); }
    // the page says what was hit, so it is heard: "tap scene 0.52" or "tap pet 0.40"
    internal static bool Heard(string m) { if (m == "land?") { string at = land; if (at.Length > 0) Task.Run(() => { try { string js = MapCall(at); App.UI.BeginInvoke(new Action(() => Desk.Page(js))); } catch (Exception e) { App.Log("theme map: " + e.Message); } }); return true; } var p = (m ?? "").Split(' '); double x; if (p.Length != 3 || p[0] != "tap" || !double.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x)) return false; App.UI.BeginInvoke(new Action(() => { TapSound.Play(p[1] == "pet" || p[1] == "Far" || p[1] == "pond" || p[1] == "city" || p[1] == "room" || Season.Names.Contains(p[1]) ? p[1] : World, Math.Max(0, Math.Min(1, x))); if (p[1] == "player") Turntable(); })); return true; }
    // the record player in the lofi room: stops or goes on with what plays, or puts on your last radio station
    internal static string Needle(bool radio, bool session, bool last) { return radio ? "stop" : session ? "music" : last ? "radio" : "choose"; }
    static void Turntable()
    {
        var last = NetRadio.Last; string what = Needle(NetRadio.On, Media.HasSession, last != null); if (what == "stop") { NetRadio.Stop(); Osd.Show("\uE769", "The record stops", -1); } else if (what == "music") Media.PlayPause(); else if (what == "radio") { NetRadio.Play(last); Osd.Show("\uE768", last.Name, -1); } else App.Open(new RadioPanel(null, "Lofi"));
    }
    // a click on the open desktop: a rocket, a shooting star, fireflies, petals, food for the koi
    public static void Tap(double x, double y) { if (!Settings.Enabled || !Answers) return; Desk.Page(string.Format(System.Globalization.CultureInfo.InvariantCulture, "window.germuTap&&germuTap({0:0.0000},{1:0.0000})", x, y)); }
    // the sky by day, which shows your weather; at night rain at the window when it rains, the village when it snows and on the evenings around Christmas, and at night the sea, the train, space or the forest, another one each day
    internal static bool Rains(int code) { return code >= 51 && code <= 67 || code >= 80 && code <= 82 || code >= 95; }
    // the weather code a scene needs; 0 for one that shows none, so a change of weather does not write the file for nothing
    internal static int SkyFor(string world) { return new[] { "sky", "room", "train", "pond", "fuji", "balloons", "sea", "drive" }.Contains(world) || Stage.Room ? Weather.Code : 0; }
    internal static string ByItself(int code, DateTime now) { if (Season.Eve(now)) return "city"; if (Rains(code)) return now.Hour >= 6 && now.Hour < 18 ? Of(WetDay, now) : Of(WetNight, now.AddHours(-12)); if (code >= 71 && code <= 77 || code == 85 || code == 86 || Season.Festive(now) && (now.Hour < 6 || now.Hour >= 17)) return "village"; if (now.Hour >= 5 && now.Hour < 20) return Of(Day, now); return Of(Night, now.AddHours(-12)); }
    static string Of(string[] list, DateTime day) { return list[(int)(day.Date.Ticks / TimeSpan.TicksPerDay % list.Length)]; }   // another one every day
    static readonly string[] WetDay = { "sky", "train", "pond", "fuji", "balloons" }, WetNight = { "city", "sea", "train", "drive", "room" };
    internal static readonly string[] Day = { "sky", "balloons", "reef", "train", "fuji" }, Night = { "sea", "train", "space", "forest", "balloons", "aurora", "lanterns", "drive", "reef", "earth", "room", "fuji" };
    public static IEnumerable<Orders.Order> Say(string q) { if (System.Text.RegularExpressions.Regex.IsMatch(q, "^(?:standby|screen ?saver)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE7F4", Text = "Standby", Kind = "A living scene and the clock over the whole screen", Act = () => new Standby().Show() }; if (System.Text.RegularExpressions.Regex.IsMatch(q, "^(?:focus|study) scene$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE823", Text = "Focus scene", Kind = "Your focus timer in the sky of a living scene, with its sound", Act = Standby.Focus }; var m = System.Text.RegularExpressions.Regex.Match(q, "^(?:living|anime) (" + string.Join("|", Worlds.Skip(1)) + "|next|off)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (!m.Success) yield break; string w = m.Groups[1].Value.ToLowerInvariant(); if (w == "next") w = After(World); if (w == "off") w = ""; yield return new Orders.Order { Glyph = "\uE91B", Text = w == "" ? "No living wallpaper" : "Living wallpaper: " + WorldNames[Array.IndexOf(Worlds, w)], Kind = "Drawn live behind your desktop", Act = () => Pick(w) }; }
    // the playing video, or the cover, drawn in letters: "", "colour" or "accent"
    // the glow round the screen, with any template and lyrics. "" goes by the template: soft edges with Edge glow, none with the others
    public static readonly string[] Glows = { "", "off", "soft", "line", "full" }, GlowNames = { "By the template", "Off", "Soft edges", "Thin line", "Whole screen" };
    public static string Glow { get { string g = Settings.Get("music.glow", ""); return Array.IndexOf(Glows, g) > 0 ? g : ""; } }
    // colour, letters and light of the templates and lyrics, each "" as the template has it
    public static readonly string[] Tints = { "", "song", "warm", "ice", "pink", "lime", "violet" }, TintNames = { "Yours", "The song's", "Warm", "Ice", "Pink", "Lime", "Violet" }, Fonts = { "", "book", "tall", "hand", "mono", "poster" }, FontNames = { "Its own", "Book", "Narrow", "Handwritten", "Typed", "Poster" }, Halos = { "", "none", "soft", "strong" }, HaloNames = { "Its own", "None", "Soft", "Strong" };
    internal static string One(string key, string[] of) { string v = Settings.Get(key, ""); return Array.IndexOf(of, v) > 0 ? v : ""; }
    public static string Paint { get { string p = Settings.Get("music.paint", ""); return p == "colour" || p == "accent" ? p : ""; } }
    public static bool OwnWords { get { string t = Settings.Get("music.tpl", "off"); return t == "half" || t == "cascade" || t == "stage" || t == "desk"; } }
    // the clock's letters; the page knows them as ck- and the same names (index.html), all of them come with Windows
    public static readonly string[] ClockFonts = { "", "road", "book", "fine", "soft", "mono", "poster", "hand", "script", "fun", "curl", "slim" }, ClockFontNames = { "Its own", "Road sign", "Book", "Elegant", "Friendly", "Typed", "Poster", "Handwritten", "Script", "Playful", "Curly", "Narrow" }, ClockFaces = { "Segoe UI Semibold", "Bahnschrift", "Georgia", "Cambria", "Trebuchet MS", "Cascadia Mono", "Impact", "Ink Free", "Segoe Script", "Comic Sans MS", "Gabriola", "Bahnschrift Condensed" };
    public static double ClockThick { get { return Settings.Num("clock.thick", 1, .4, 1.6); } } public static double ClockLight { get { return Settings.Num("clock.light", 1, .3, 1.7); } }
    public static readonly string[] Clocks = { "glass", "flip", "analog", "stack", "words", "ring", "neon", "month" };
    public static readonly string[] Styles = { "off", "kinetic", "fisheye", "code", "chat", "stars", "clock", "page", "poster", "roll", "lens", "wheel", "corner", "echoes", "fill", "tilt", "thrown", "prism", "focus", "hinge", "stamp", "rush", "tiles", "glide", "wake", "elastic", "arc", "recoil", "iris", "spiral", "typeset", "cuttings", "silver", "portal", "frames", "handwritten", "cutscene" };
    static string lastScene = "", lastMusic = "", artFile = "";
    static int artHash;
    static string artDots = "", artColor = "";
    static bool fetching, replaceOld;
    // the download, step by step, for the button in Settings: look, load, check, set (it is on the desktop now), none, fail; "" when there is nothing to say
    public static string Step = ""; public static double Part; public static event Action Moved;
    static void Tell(string step, double part = 0) { App.UI.BeginInvoke(new Action(() => { Step = step; Part = part; Moved.Each(); })); }
    // "Ship Tracks over the sea" from .../Ship_Tracks_over_the_sea.webm
    internal static string Title(string url) { if (url.Length == 0) return ""; string n = Uri.UnescapeDataString(url.Split('?')[0]); return Path.GetFileNameWithoutExtension(n.Substring(n.LastIndexOf('/') + 1)).Replace('_', ' '); }
    public static string VideoName { get { try { return shownVideo.StartsWith("live-wm-") ? Title(LastUrl()) : ""; } catch (IOException) { return ""; } } }
    static volatile string shownVideo = "";
    static string shownAscii = "";

    // ---- colours follow the live video ----
    // A still frame of the shown video (its "poster", live-xxx.jpg next to it). Theme takes the accent from it while
    // live video is on, so the notch, dock icon and Windows accent match what you actually see.
    public static string ColourPhoto()
    {
        string ph = Settings.Get("ascii.photo", "");   // the ASCII theme covers the photo and the video: its photo sets the colours
        if (Settings.Bool("ascii.on", false) && ph.Length > 0 && File.Exists(ph)) return ph;
        string v = shownVideo;
        if (v.Length == 0 || !Settings.Bool("live.on", false)) return null;
        string poster = Path.Combine(Dir, Path.ChangeExtension(v, ".jpg"));
        return File.Exists(poster) ? poster : null;
    }

    static async Task FollowVideo(string video)
    {
        try
        {
            if (video.Length > 0)
            {
                string poster = Path.Combine(Dir, Path.ChangeExtension(video, ".jpg"));
                if (!File.Exists(poster)) await Frame(Path.Combine(Dir, video), poster);
            }
        }
        catch (Exception e) { App.Log("live colours: " + e.Message); }
        Theme.Reapply();   // live off (or no frame): back to the photo's colours
    }

    // A frame of the video: the same picture File Explorer shows as its thumbnail (any format Windows can play).
    static async Task Frame(string video, string jpg)
    {
        var file = await WinRt.Run(Windows.Storage.StorageFile.GetFileFromPathAsync(video));
        var thumb = await WinRt.Run(file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 480));
        if (thumb == null || thumb.Type != Windows.Storage.FileProperties.ThumbnailType.Image) throw new InvalidOperationException("Windows has no frame for this video");
        File.WriteAllBytes(jpg, await WinRt.ReadAll(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(thumb)));
    }

    // "Next video" in the config: download another Commons video; the old one goes once the new one is ready.
    public static void NextVideo()
    {
        if (fetching) { Status("Still downloading the next video…"); return; }
        Status("Downloading another video…");
        replaceOld = true; FetchCommons();
    }
    public static bool Fetching { get { return fetching; } }
    static string LastUrl() { string f = Path.Combine(Dir, "live-wm-source.txt"); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; }

    public static void Start()
    {
        bool played = false; Media.Changed += () => { if (Media.Playing == played) return; played = Media.Playing; if (Chosen == "auto") Write(); }; Desktops.Moved += c => { if (Settings.Bool("world.each", false)) Write(); }; Settings.Changed += Write; Weather.Changed += () => { if (Chosen.Length > 0) Write(); };
        Theme.Changed += Write;
        Notch.Second += WriteMusic;
        Write();
    }

    // ---- scene.js ----
    internal static void Paced() { Write(); }
    static void Write()
    {
        try
        {
            string video = "";
            if (Settings.Bool("live.on", false))
            {
                string own = Settings.Get("live.video", "");
                if (own.Length > 0 && File.Exists(own)) video = Copy(own, "live-");
                else
                {
                    video = Existing("live-wm-");
                    if (video == "") FetchCommons();
                }
            }
            string world = World; if (world.Length > 0) video = "";   // a living scene takes the place of the video and the picture
            string ascii = "";
            string photo = Settings.Get("ascii.photo", "");
            if (world.Length == 0 && Settings.Bool("ascii.on", false) && photo.Length > 0 && File.Exists(photo)) ascii = AsciiData(photo);
            Sweep("live-", video);
            if (video != shownVideo) { shownVideo = video; Task.Run(() => FollowVideo(video)); }
            string asciiNow = ascii.Length > 0 ? photo : "";
            if (asciiNow != shownAscii) { shownAscii = asciiNow; Task.Run(() => Theme.Reapply()); }   // ASCII on, off or a new photo: colours follow
            land = video.Length > 0 && ascii.Length == 0 && !Settings.Bool("live.letters", false) ? Land(Settings.Get("live.video", "")) : "";
            var a = Theme.Accent;
            var scene = new Dictionary<string, object>
            {
                { "video", video }, { "taps", land }, { "world", world }, { "sky", SkyFor(world) }, { "calm", !Settings.Bool("world.smooth", true) }, { "season", Season.OnDesk }, { "much", Season.Much }, { "here", world.Length > 0 && !double.IsNaN(Weather.Lat) ? new[] { Math.Round(Weather.Lat, 1), Math.Round(Weather.Lon, 1) } : null }, { "ascii", ascii }, { "look", Settings.Get("ascii.look", "photo") }, { "lettered", Stage.Letters }, { "worlds", Settings.Bool("music.worlds", true) }, { "kinds", Settings.Bool("music.kinds", true) }, { "tone", Tone(Settings.Get("music.letters.tone", ""), a) }, { "letters", video.Length > 0 && Settings.Bool("live.letters", false) }, { "size", Math.Max(0, Array.IndexOf(Walls.Sizes, Settings.Get("live.size", "Fine"))) },
                { "accent", string.Format("#{0:X2}{1:X2}{2:X2}", a.R, a.G, a.B) },
                { "ink", Theme.DeskInk() },
                { "glow", Glow }, { "tint", One("music.tint", Tints) }, { "font", One("words.font", Fonts) }, { "halo", One("words.halo", Halos) }, { "paint", Settings.Get("music.tpl", "off") == "stage" ? Paint : "" }, { "template", Settings.Get("music.tpl", "off") }, { "style", Settings.Get("music.style", "off") }, { "clock", Settings.Bool("clock.on", true) ? Settings.Get("clock.style", "glass") : "off" }, { "clockfont", One("clock.font", ClockFonts) }, { "clockthick", ClockThick }, { "clocklight", ClockLight }, { "beat", Beat.Url }, { "low", Settings.Bool("dock.on", true) && Settings.DockSide == 0 }
            };
            string js = "window.GERMU_PACE = " + LightMode.Now + "; window.GERMU_LOW = " + (LightMode.Low ? "true" : "false") + "; window.GERMU_SCENE = " + new JavaScriptSerializer().Serialize(scene) + ";";
            if (js == lastScene) return;
            lastScene = js;
            File.WriteAllText(Path.Combine(Dir, "scene.js"), js);
            DeskLayout.Write();   // the player stands higher over a dock at the bottom
            Desk.Stale(); Desk.Page("window.germuScene && germuScene()");   // now, not at the page's next look (every 2 s)
        }
        catch (Exception e) { App.Log("scene: " + e.Message); }
    }

    // Your file is copied next to the page (the page can only load files beside it); re-copied only when it changes.
    static string Copy(string src, string prefix)
    {
        var fi = new FileInfo(src);
        string name = prefix + ((uint)(fi.FullName.ToLowerInvariant() + fi.Length + fi.LastWriteTimeUtc.Ticks).GetHashCode()).ToString("x8") + fi.Extension.ToLowerInvariant();
        string dest = Path.Combine(Dir, name);
        if (!File.Exists(dest)) File.Copy(src, dest);
        return name;
    }

    // The page can't read pixels of local images (Chromium blocks it), so Germu samples the photo: one colour per character cell.
    const int AsciiCols = 160, AsciiRows = 56;   // 16:9 screen, character cells about 1.6x taller than wide
    static string asciiKey = "";
    static string AsciiData(string photo)
    {
        var fi = new FileInfo(photo);
        string id = ((uint)(fi.FullName + fi.Length + fi.LastWriteTimeUtc.Ticks).GetHashCode()).ToString("x8");
        if (id == asciiKey) return id;
        string hex = Sample(File.ReadAllBytes(photo), AsciiCols, AsciiRows);
        File.WriteAllText(Path.Combine(Dir, "ascii.js"), "window.GERMU_ASCII = { id: \"" + id + "\", cols: " + AsciiCols + ", rows: " + AsciiRows + ", px: \"" + hex + "\" };");
        asciiKey = id;
        return id;
    }

    // Image cover-fitted into cols x rows, as "rrggbb" per cell, row by row.
    internal static string Sample(byte[] image, int cols, int rows)
    {
        using (var src = new System.Drawing.Bitmap(new MemoryStream(image)))
        using (var small = new System.Drawing.Bitmap(cols, rows))
        {
            using (var g = System.Drawing.Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                // cells are 1.6x taller than wide on screen, so the target's on-screen aspect is cols : rows*1.6
                double k = Math.Max(cols / (double)src.Width, rows * 1.6 / src.Height);
                double w = src.Width * k, h = src.Height * k / 1.6;
                g.DrawImage(src, (float)((cols - w) / 2), (float)((rows - h) / 2), (float)w, (float)h);
            }
            var sb = new System.Text.StringBuilder(cols * rows * 6);
            for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) { var c = small.GetPixel(x, y); sb.Append(c.R.ToString("x2")).Append(c.G.ToString("x2")).Append(c.B.ToString("x2")); }
            return sb.ToString();
        }
    }

    static string Existing(string prefix)
    {
        var f = Directory.GetFiles(Dir, prefix + "*").Where(p => Videos.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderByDescending(p => Path.GetFileName(p), StringComparer.Ordinal).FirstOrDefault();   // the name holds the moment it came
        return f == null ? "" : Path.GetFileName(f);
    }

    // Old copies go once they are no longer shown; the downloaded Commons video stays for the next time live is on.
    static void Sweep(string prefix, string keep)
    {
        foreach (var f in Directory.GetFiles(Dir, prefix + "*"))
        {
            string n = Path.GetFileName(f);
            if (n == keep || n.StartsWith("live-wm-") || (keep.Length > 0 && n == Path.ChangeExtension(keep, ".jpg"))) continue;
            try { File.Delete(f); } catch (IOException) { }   // the page still has it open: next change cleans it
        }
    }

    // ---- free video from Wikimedia Commons (when live is on and you picked none): WebM, 1280 px or wider, under 120 MB, Defender-scanned ----
    static async void FetchCommons()
    {
        if (fetching) return;
        fetching = true; bool done = false; Tell("look");
        string part = Path.Combine(Dir, "live-wm-download.part"), stem = "";
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("G-Notch/1.8 (desktop wallpaper)");   // Wikimedia asks every client for a User-Agent
                // a category listing, not a search: Commons search is often "too busy" for API clients
                string q = "https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=categorymembers&gcmtype=file&gcmlimit=50"
                         + "&gcmtitle=" + Uri.EscapeDataString("Category:Time-lapse videos of clouds")
                         + "&prop=videoinfo&viprop=url|size|mime&viurlwidth=640";   // viurlwidth adds a still frame (thumburl) for the colours
                // Commons answers video details for 50 files at a time, so walk the category page by page: the first
                // pages are old .ogv files the page cannot play, the WebM ones come later. At most 10 pages.
                var pages = new List<Dictionary<string, object>>();
                string cont = "";
                for (int page = 0; page < 10; page++)
                {
                    var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(await http.GetStringAsync(q + cont));
                    if (!root.ContainsKey("query")) { App.Log("commons: no answer (" + (root.ContainsKey("error") ? ((Dictionary<string, object>)root["error"])["code"] : "?") + "), retrying in 10 minutes"); Retry(); return; }
                    pages.AddRange(((Dictionary<string, object>)((Dictionary<string, object>)root["query"])["pages"]).Values.Cast<Dictionary<string, object>>());
                    if (!root.ContainsKey("continue")) break;
                    cont = string.Concat(((Dictionary<string, object>)root["continue"]).Select(kv => "&" + kv.Key + "=" + Uri.EscapeDataString(Convert.ToString(kv.Value))));
                }
                var picks = new List<string>(); var thumbs = new Dictionary<string, string>();
                foreach (var p in pages)
                {
                    if (!p.ContainsKey("videoinfo") || !(p["videoinfo"] is System.Collections.ArrayList)) continue;
                    var vi = (Dictionary<string, object>)((System.Collections.ArrayList)p["videoinfo"])[0];
                    string url = vi["url"] as string, mime = vi["mime"] as string ?? "";
                    if (!vi.ContainsKey("size") || !vi.ContainsKey("width")) continue;
                    long size = Convert.ToInt64(vi["size"]); int w = Convert.ToInt32(vi["width"]);
                    if (Pick(url, mime, size, w)) { picks.Add(url); string th = vi.ContainsKey("thumburl") ? vi["thumburl"] as string : null; if (th != null && (th.StartsWith("https://upload.wikimedia.org/") || th.StartsWith("https://thumb.wikimedia.org/"))) thumbs[url] = th; }
                }
                picks = picks.Distinct().ToList();
                if (picks.Count == 0) { App.Log("commons: no suitable video found"); Status("No new video found on Wikimedia Commons"); done = true; Tell("none"); return; }
                string chosen = picks[new Random().Next(picks.Count)];
                for (int tries = 0; tries < 5 && replaceOld && LastUrl() == chosen; tries++) chosen = picks[new Random().Next(picks.Count)];   // Next video: a different one
                using (var r = await http.GetAsync(chosen, HttpCompletionOption.ResponseHeadersRead))
                {
                    r.EnsureSuccessStatusCode();
                    long whole = r.Content.Headers.ContentLength ?? 0, got = 0; int shownAt = -1, n; var buf = new byte[81920];
                    using (var fs = File.Create(part)) using (var from = await r.Content.ReadAsStreamAsync())
                        while (true) { var next = from.ReadAsync(buf, 0, buf.Length); if (await Task.WhenAny(next, Task.Delay(30000)) != next) throw new IOException("the download stood still"); if ((n = next.Result) == 0) break;   // the client's own time limit ends at the first byte
                            await fs.WriteAsync(buf, 0, n); got += n; int pc = whole > 0 ? (int)(got * 100 / whole) : 0; if (pc != shownAt) { shownAt = pc; Tell("load", pc / 100.0); } }
                    if (whole > 0 && got != whole) throw new IOException("the download stopped early");
                }
                if (!IsWebm(part)) { File.Delete(part); App.Log("commons: download was not a WebM video, deleted"); return; }
                Tell("check", 1); bool clean = await Task.Run(() => Wallpaper.Clean(part));
                if (!clean) { File.Delete(part); App.Log("commons: Defender flagged the downloaded video, deleted: " + chosen); return; }
                stem = "live-wm-" + DateTime.UtcNow.Ticks;
                File.Move(part, Path.Combine(Dir, stem + ".webm"));
                File.WriteAllText(Path.Combine(Dir, "live-wm-source.txt"), chosen);
                string thumb;
                if (thumbs.TryGetValue(chosen, out thumb))
                    try
                    {
                        string jp = Path.Combine(Dir, stem + ".jpg");
                        File.WriteAllBytes(jp + ".part", await http.GetByteArrayAsync(thumb));
                        if (await Task.Run(() => Wallpaper.Clean(jp + ".part"))) File.Move(jp + ".part", jp); else File.Delete(jp + ".part");
                    }
                    catch (Exception e) { App.Log("commons: still frame: " + e.Message); }   // no frame: Windows' video API makes one
                if (replaceOld)
                    foreach (var f in Directory.GetFiles(Dir, "live-wm-*").Where(f => !Path.GetFileName(f).StartsWith(stem) && !f.EndsWith("source.txt")))
                        try { File.Delete(f); } catch (IOException) { }   // still open in the page: Sweep-free, deleted next time
                App.Log("commons: live wallpaper " + chosen);
            }
            lastScene = ""; Write(); done = true; bool set = shownVideo == stem + ".webm" && lastScene.Length > 0; Tell(set ? "set" : ""); Status(set ? "New live wallpaper is set" : "New live wallpaper ready");
        }
        catch (Exception e) { App.Log("commons: " + e.Message + ", retrying in 10 minutes"); Status("Video download failed, trying again in 10 minutes"); try { File.Delete(part); } catch (Exception) { } Retry(); }
        finally { fetching = false; replaceOld = false; if (!done) Tell("fail"); }
    }

    // a short line in the notch, so a click on Next video always gets an answer
    internal static void Status(string text) { App.UI.BeginInvoke(new Action(() => Osd.Show("\uE91B", text, -1))); }

    static async void Retry()
    {
        await Task.Delay(TimeSpan.FromMinutes(10));
        lastScene = ""; Write();   // fetches again only if live is still on with no video of your own
    }

    // only real Commons uploads, WebM (the web engine plays it), wide enough for a screen, at most 1080p (4K is heavy without a graphics card), small enough to download
    internal static bool Pick(string url, string mime, long size, int width)
    {
        return url != null && url.StartsWith("https://upload.wikimedia.org/") && mime == "video/webm" && width >= 1280 && width <= 1920 && size > 0 && size < 120L * 1024 * 1024;
    }

    static bool IsWebm(string file)
    {
        var b = new byte[4];
        using (var f = File.OpenRead(file)) if (f.Read(b, 0, 4) < 4) return false;
        return b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3;   // EBML header (WebM/Matroska)
    }

    // ---- music.js: written each second, only when something changed; the page moves the position on by itself ----
    static void WriteMusic()
    {
        try
        {
            bool want = Settings.Get("music.tpl", "off") != "off" || Settings.Get("music.style", "off") != "off" || Glow != "" && Glow != "off";
            if (Stage.On || Stage.Room) Stage.Note();
            var m = new Dictionary<string, object> { { "on", want && Media.HasSession } };
            if (want && Media.HasSession)
            {
                int h = Media.ArtBytes == null ? 0 : Media.ArtBytes.Length ^ Media.Title.GetHashCode();
                if (h != artHash)
                {
                    artHash = h;
                    string old = artFile;
                    artFile = Media.ArtBytes == null ? "" : "art-" + ((uint)h).ToString("x8") + ".img";
                    if (artFile.Length > 0) File.WriteAllBytes(Path.Combine(Dir, artFile), Media.ArtBytes);   // shown as an <img> (drawing is allowed, reading pixels is not)
                    if (old.Length > 0 && old != artFile) try { File.Delete(Path.Combine(Dir, old)); } catch (IOException) { }
                    artDots = ""; artColor = "";
                    try { if (Media.ArtBytes != null) { artDots = Sample(Media.ArtBytes, 24, 15); using (var b = new System.Drawing.Bitmap(new MemoryStream(Media.ArtBytes))) { var c = Theme.Dominant(b); artColor = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); } } } catch (Exception) { }   // 24x15 cells = a square cover in 1.6-tall cells
                }
                m["playing"] = Media.Playing; m["title"] = Media.Title; m["artist"] = Media.Artist; m["art"] = artFile; m["dots"] = artDots; m["color"] = artColor;
                m["dur"] = Media.Duration.TotalSeconds; m["kind"] = Kinds.Now(Media.Title, Media.Artist);
                m["lines"] = Lyrics.Lines.Select(l => new object[] { Math.Round(l.Item1.TotalSeconds, 2), l.Item2 }).ToArray();
            }
            string key = new JavaScriptSerializer().Serialize(m);
            // position only re-sent when it drifts (seek, pause): writing it every second would rewrite the file every second
            double pos = Media.LivePosition().TotalSeconds;
            if (key == lastMusic && Math.Abs(pos - Expected()) < 1.5) return;
            lastMusic = key; sentPos = pos; sentAt = DateTime.UtcNow; sentPlaying = Media.Playing;
            m["pos"] = Math.Round(pos, 2); m["stamp"] = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            File.WriteAllText(Path.Combine(Dir, "music.js"), "window.GERMU_MUSIC = " + new JavaScriptSerializer().Serialize(m) + ";");
        }
        catch (Exception e) { lastMusic = ""; artHash = -1; App.Log("music page: " + e.Message); }   // written again at the next look
    }
    // your shift of the lyrics: written at once, and the lines on the desktop give way like a tape
    public static void Nudge(int way, string says) { if (Media.HasSession && Wallpaper.On) { WriteMusic(); Desk.Latest("tape", "window.germuTape&&germuTape(" + way + ",'" + says + "')"); } }
    internal static void BenchMusic() { WriteMusic(); }
    static double sentPos; static DateTime sentAt; static bool sentPlaying;
    static double Expected() { return sentPlaying ? sentPos + (DateTime.UtcNow - sentAt).TotalSeconds : sentPos; }
}
