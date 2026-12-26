using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Controls;

// Looks: the music scene, the lyrics, the glow and every piece as you arranged them, kept under a name and back with one click.
// Before one is put on, the desktop as it was is kept too, unless it is itself a look you can choose: so there is always a way back to your own.
static class Looks
{
    public class Look { public string Name, Pic; public Dictionary<string, string> Has = new Dictionary<string, string>(); public bool Ready; }
    const string Before = "\u0001before"; public const int Most = 12;
    static readonly string File_ = Path.Combine(Settings.DataDir, "looks.txt"); static List<Look> all;
    static List<Look> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(l => l != null).ToList()); } }
    static bool Old(Look l) { return l.Name.StartsWith(Before, StringComparison.Ordinal); }
    public static IEnumerable<Look> Mine { get { return All.Where(l => !Old(l)); } } public static bool Back { get { return All.Any(Old); } }

    // which settings belong to a look: the desktop's, nothing else
    internal static bool Ours(string key) { return Regex.IsMatch(key, @"^(st|rm|words|lyric|half|cascade|planet|pl|ca|glow|name)\.|^music\.(tpl|worlds|letters|letters\.tone|kinds|kinds\.only|style|paint|glow|glow\.power|tint|x|y|s)$|^clock\.(style|x|y|s)$"); }
    static readonly string[] always = { "music.tpl", "off", "music.style", "off", "clock.style", "glass", "music.letters", "1" };
    internal static string Write(Look l) { return Clean(l.Name, true) + "\t" + string.Join("\t", l.Has.Select(p => p.Key + "=" + p.Value.Replace('\t', ' '))); }
    internal static Look Read(string line)
    {
        var p = line.Split('\t'); int n; if (p.Length < 2 || p[0].Length == 0 || p[0].StartsWith(Before, StringComparison.Ordinal) && !int.TryParse(p[0].Substring(Before.Length), out n)) return null; var l = new Look { Name = p[0] }; foreach (var q in p.Skip(1)) { int i = q.IndexOf('='); if (i > 0 && Ours(q.Substring(0, i))) l.Has[q.Substring(0, i)] = q.Substring(i + 1); }
        string tpl; if (!l.Has.ContainsKey("music.letters") && l.Has.TryGetValue("music.tpl", out tpl) && (tpl == "desk" || tpl == "cassette")) l.Has["music.letters"] = "0";   // kept before there were letters
        return l.Has.Count == 0 ? null : l;
    }
    static string Clean(string s, bool raw = false) { s = Regex.Replace(s ?? "", raw ? @"[\t\r\n]" : @"[\x00-\x1F]", " ").Trim(' '); return s.Length > 28 ? s.Substring(0, 28).Trim() : s; }
    static Look Now(string name) { var l = new Look { Name = name }; foreach (var p in Settings.All) if (Ours(p.Key)) l.Has[p.Key] = p.Value; for (int i = 0; i < always.Length; i += 2) if (!l.Has.ContainsKey(always[i])) l.Has[always[i]] = always[i + 1]; return l; }
    static void Put(Look l) { All.RemoveAll(x => string.Equals(x.Name, l.Name, StringComparison.CurrentCultureIgnoreCase)); All.Add(l); Settings.Write(File_, All.Select(Write)); }

    public static string Save(string name) { name = Clean(name); if (name.Length == 0) return "Give it a name first"; if (Mine.Count() >= Most && !Mine.Any(l => string.Equals(l.Name, name, StringComparison.CurrentCultureIgnoreCase))) return "Twelve looks fit; remove one first"; Put(Now(name)); return "Saved."; }
    public static void Remove(string name) { All.RemoveAll(l => l.Name == name); Settings.Write(File_, All.Select(Write)); }
    static bool Leaves(Look l, string key) { return l.Ready && key.StartsWith("clock."); }   // the ready ones leave your clock alone
    // the settings that change from now to a look: what it does not name goes back to its default
    internal static List<object> Change(IEnumerable<KeyValuePair<string, string>> now, Look l) { var to = new List<object>(); foreach (var p in now) if (Ours(p.Key) && !l.Has.ContainsKey(p.Key) && p.Value != "" && !Leaves(l, p.Key)) { to.Add(p.Key); to.Add(""); } foreach (var p in l.Has) { to.Add(p.Key); to.Add(p.Value); } return to; }
    public static void Wear(Look l) { if (!Ready.Concat(Mine).Any(On)) Remember(Now("")); Put_(l); }
    // up to eight desktops you left; the first one stays longest, for that is most likely the one you made
    static void Remember(Look was) { Push(All, was); Settings.Write(File_, All.Select(Write)); }
    internal static void Push(List<Look> l, Look was) { var old = l.Where(Old).ToList(); if (old.Count >= 8) l.Remove(old[1]); was.Name = Before + ((old.Count == 0 ? 0 : old.Max(o => int.Parse(o.Name.Substring(Before.Length)))) + 1); l.Add(was); }
    internal static Look Last(List<Look> l) { return l.Where(Old).OrderBy(o => int.Parse(o.Name.Substring(Before.Length))).LastOrDefault(); }
    static void Put_(Look l)
    {
        var to = Change(Settings.All, l); if (to.Count < 2) return; Settings.Set((string)to[0], to[1], to.Skip(2).ToArray()); string style; if (!Old(l) && !Settings.Lyrics && (Scene.OwnWords || l.Has.TryGetValue("music.style", out style) && style != "off")) Osd.Show("\uE8D6", "Turn on Synced lyrics for the words", -1); DeskLayout.Write();
    }
    public static void GoBack() { var l = Last(All); if (l == null) return; Put_(l); Remove(l.Name); }
    public static bool On(Look l) { var now = Settings.All.Where(p => Ours(p.Key) && !Leaves(l, p.Key)).ToDictionary(p => p.Key, p => p.Value); for (int i = 0; i < always.Length; i += 2) if (l.Has.ContainsKey(always[i]) && !now.ContainsKey(always[i])) now[always[i]] = always[i + 1]; return l.Has.All(p => { string v; return now.TryGetValue(p.Key, out v) ? v == p.Value : p.Value == ""; }) && now.All(p => p.Value == "" || l.Has.ContainsKey(p.Key)); }

    static Look R(string name, string pic, string has) { var l = new Look { Name = name, Pic = pic, Ready = true }; foreach (var p in ("music.tpl=off " + "music.style=off " + has).Split(' ')) { int i = p.IndexOf('='); l.Has[p.Substring(0, i)] = p.Substring(i + 1); } return l; }
    public static readonly Look[] Ready = {
        R("Lamplight", "music-desk", "music.tpl=desk music.letters=0 rm.art.look=window rm.room.look=amber"),
        R("Night radio", "look-night", "music.tpl=desk music.letters=0 rm.room.look=night rm.table.look=black rm.deck.look=black rm.lamp.look=lava rm.tv.look=flat rm.art.look=window rm.now.look=frame rm.pile.look=crate rm.plant.look=cactus"),
        R("Sunny morning", "look-morning", "music.tpl=desk music.letters=0 rm.room.look=cream rm.table.look=white rm.deck.look=mint rm.lamp.look=shade rm.art.look=window rm.pile.look=spread rm.now.look=bare"),
        R("Neon", "look-neon", "music.style=kinetic music.tint=pink words.halo=strong words.font=tall music.glow=line lyric.x=0.5 lyric.y=0.45 lyric.s=1.5"),
        R("Quiet evening", "look-quiet", "music.tpl=vinyl music.style=page music.tint=warm words.font=book music.glow=soft music.glow.power=0.35 music.x=0.06 music.y=0.4 music.s=1 lyric.x=0.66 lyric.y=0.42 lyric.s=0.95"),
        R("Cinema", "look-cinema", "music.tpl=stage st.film.look=tilt st.words.look=line st.clock.x=0.07 st.clock.y=0.11 st.clock.s=1 st.words.x=0.05 st.words.y=0.62 st.words.s=0.85 st.film.x=0.3 st.film.y=0.2 st.film.s=0.95") };

    public static void Card(StackPanel p, Action again)
    {
        p.Children.Add(Set.Head("Looks")); var l = Ready.Concat(Mine).ToList(); int at = l.FindIndex(On);
        Set.Gallery(p, 3, l.Select(x => x.Name).ToArray(), i => Set.Thumb(l[i].Pic ?? Pic(l[i])), at, n => { Wear(l[n]); again(); }); p.Children.Add(Set.Note("A look is the music scene, the lyrics, the glow and where everything stands. Those with a room are always there, the others show while music plays. Trying one never loses yours: Go back brings it back."));
        var c = Set.Card(p); var name = Set.Input("A name", "", 190); TextBlock told = null; var row = (DockPanel)Set.Row(c, "Keep the desktop as it is now", "Under a name of your own, or paste a look someone gave you.", Set.Side(name, Set.Button("Paste one", () => { string s = Paste(); if (s == "Saved.") again(); else told.Text = s; }), Set.Button("Save", () => { string s = Save(Set.Box(name).Text); if (s == "Saved.") again(); else told.Text = s; }, true))); told = (TextBlock)((StackPanel)row.Children[1]).Children[1]; name.Margin = new System.Windows.Thickness(0, 0, 8, 0);
        if (Back) Set.Row(c, "Back to how it was", "Your own desktop, from before you tried a look.", Set.Button("Go back", () => { GoBack(); again(); }));
        var names = new[] { "" }.Concat(Mine.Concat(Ready).Select(x => x.Name)).ToArray(); Action<string, string, string> when = (key, title, says) => { TextBlock now = Set.T("", 12.5, true, null); Action paint = () => now.Text = Settings.Get(key, "") == "" ? "None" : Settings.Get(key, ""); paint(); now.VerticalAlignment = System.Windows.VerticalAlignment.Center; now.Margin = new System.Windows.Thickness(0, 0, 10, 0); Set.Row(c, title, says, Set.Side(now, Set.Button("Choose", () => { double z = Scr.K; var mp = System.Windows.Forms.Control.MousePosition; var menu = new PopMenu(mp.X / z, mp.Y / z + 6) { Down = true }.Header(title); foreach (string q in names) { string v = q; menu.Item(v == Settings.Get(key, "") ? "\uE73E" : " ", v == "" ? "None" : v, () => { Settings.Set(key, v); paint(); }); } menu.Show(); }))); };
        when("looks.day", "By day", "Put on at 7 in the morning."); when("looks.evening", "In the evening", "Put on at 6.");
        foreach (var m in Mine.ToList()) { var one = m; Set.Row(c, one.Name, "Saved by you.", Set.Side(Set.Button("Copy", () => { try { System.Windows.Clipboard.SetText(Pack(one)); Osd.Show("\uE8C8", "Copied: paste it to a friend", -1); } catch (System.Runtime.InteropServices.COMException) { Osd.Show("\uE783", "The clipboard is busy", -1); } }), Set.Button("Save over it", () => { Save(one.Name); again(); }), Set.Button("Remove", () => { Remove(one.Name); again(); }))); }
    }
    // ---- a look as text, to give to someone: "gnotch-look:" and the settings, packed. Only settings of a look are read back, and each is checked where it is used ----
    const string Mark = "gnotch-look:";
    internal static string Pack(Look l) { using (var m = new MemoryStream()) { using (var z = new System.IO.Compression.DeflateStream(m, System.IO.Compression.CompressionMode.Compress)) { var b = System.Text.Encoding.UTF8.GetBytes(Write(l)); z.Write(b, 0, b.Length); } return Mark + Convert.ToBase64String(m.ToArray()); } }
    internal static Look Unpack(string text)
    {
        var m = Regex.Match(text ?? "", Mark + "([A-Za-z0-9+/=]{8,8000})"); if (!m.Success) return null;
        try { using (var z = new System.IO.Compression.DeflateStream(new MemoryStream(Convert.FromBase64String(m.Groups[1].Value)), System.IO.Compression.CompressionMode.Decompress)) { var b = new byte[32768]; int n = 0, k; while (n < b.Length && (k = z.Read(b, n, b.Length - n)) > 0) n += k; if (n == b.Length) return null; var l = Read(System.Text.Encoding.UTF8.GetString(b, 0, n)); if (l == null || Old(l)) return null; l.Name = Clean(l.Name); if (l.Name.Length == 0) return null; foreach (var p in l.Has.Where(p => p.Value.Length > 24 || !Regex.IsMatch(p.Value, @"^[\w.\-]*$") || p.Value == "own").ToList()) l.Has.Remove(p.Key); return l.Has.Count == 0 ? null : l; } }
        catch (FormatException) { return null; } catch (InvalidDataException) { return null; }
    }
    static string Paste()
    {
        string t = ""; try { t = System.Windows.Clipboard.GetText(); } catch (System.Runtime.InteropServices.COMException) { } var l = Unpack(t); if (l == null) return "There is no look in the clipboard"; if (Mine.Count() >= Most) return "Twelve looks fit; remove one first"; string name = l.Name; for (int i = 2; Ready.Concat(Mine).Any(x => string.Equals(x.Name, l.Name, StringComparison.CurrentCultureIgnoreCase)); i++) l.Name = name + " " + i; Put(l); return "Saved.";
    }

    // ---- one by day, another in the evening ----
    static string part = "";
    public static void Start() { part = Part(DateTime.Now); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; t.Tick += (s, e) => Turn(DateTime.Now); t.Start(); if (Settings.Get("looks.part", "") != part) { part = ""; Turn(DateTime.Now); } }
    internal static string Part(DateTime n) { return n.Hour >= 7 && n.Hour < 18 ? "day" : "evening"; }
    static Look Called(string name) { return name == "" ? null : Mine.Concat(Ready).FirstOrDefault(l => l.Name == name); }
    // only when the day turns: what you change in between stays until then
    static void Turn(DateTime n) { string now = Part(n); if (now == part || !Settings.Enabled) return; part = now; if (Settings.Get("looks.part", "") != now) Settings.Set("looks.part", now); var l = Called(Settings.Get("looks." + now, "")); if (l != null && !On(l)) Wear(l); }
    static string Pic(Look l) { string t, s; l.Has.TryGetValue("music.tpl", out t); l.Has.TryGetValue("music.style", out s); return t != null && t != "off" && t != "" ? "music-" + t : s != null && s != "off" && s != "" ? "lyric-" + s : "music-orbit"; }
    // "look night radio", "looks", "look back"
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, @"^looks?(?:\s+(.*))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string w = m.Groups[1].Value.Trim(); if ("back".StartsWith(w, StringComparison.OrdinalIgnoreCase) && Back) yield return new Orders.Order { Glyph = "\uE72C", Text = "Desktop back to how it was", Kind = "Before the last look", Act = GoBack };
        foreach (var l in Mine.Concat(Ready).Where(x => x.Name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(8)) { var one = l; yield return new Orders.Order { Glyph = "\uE771", Text = "Look: " + one.Name, Kind = one.Ready ? "For your desktop" : "Saved by you", Act = () => Wear(one) }; }
    }
}
