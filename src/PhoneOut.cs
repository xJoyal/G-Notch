using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// Words and links from the phone: a card in the notch with Copy, and Open for a link. Nothing opens or is copied by itself.
static class PhoneIn
{
    static DateTime last; internal static string Clean(string s) { s = new string((s ?? "").Where(c => c == '\n' || c == '\t' || !char.IsControl(c)).ToArray()).Trim(); return s.Length > 4000 ? s.Substring(0, char.IsHighSurrogate(s[3999]) ? 3999 : 4000) : s; }
    // what the card says: short and on one line
    internal static string Short(string s) { s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " "); return s.Length > 46 ? s.Substring(0, char.IsHighSurrogate(s[44]) ? 44 : 45) + "\u2026" : s; }
    internal static Http.Res Take(string s, string who)
    {
        s = Clean(s); if (s.Length == 0) return Http.Res.No(400); lock (typeof(PhoneIn)) { if (DateTime.UtcNow - last < TimeSpan.FromMilliseconds(600)) return Http.Res.No(429); last = DateTime.UtcNow; }
        App.UI.BeginInvoke(new Action(() => Show(s, who))); return new Http.Res();
    }
    internal static void Show(string s, string who)
    {
        Action copy = () => { try { System.Windows.Clipboard.SetText(s); Osd.Show("\uE8C8", "Copied", -1); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy, try again", -1); } }; var acts = new List<Tuple<string, Action>> { Tuple.Create("Copy", copy) };
        if (PhoneOut.Link(s)) acts.Insert(0, Tuple.Create<string, Action>("Open", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(s) { UseShellExecute = true }))); Notify.Own("germu.phone.text", PhoneOut.Link(s) ? new Uri(s).Host : Short(s), PhoneOut.Link(s) ? "A link from " + who : "From " + who, acts.ToArray());
    }
}

// Files on their way to the phone. Only what you dropped into the Phone pocket, only for phones that scanned the code, on the same Wi-Fi, and only for ten minutes.
static class PhoneOut
{
    public class Item { public string Id, Path, Name, Text; public long Size; public DateTime At; public bool Taken; public bool Picture { get { return Text == null && ShelfWork.IsPicture(Path); } } }
    static readonly List<Item> all = new List<Item>(); static readonly object gate = new object(); internal static readonly TimeSpan Lasts = TimeSpan.FromMinutes(10); const int Most = 12;
    public static bool Can(string[] f) { return Phone.On && Phone.Url.Length > 0 && f.Length <= Most && f.All(File.Exists); }
    internal static List<Item> Now(DateTime at) { lock (gate) { all.RemoveAll(i => at - i.At > Lasts); return all.ToList(); } }
    public static void Clear() { lock (gate) all.Clear(); }
    internal static List<Item> Add(string[] files, DateTime at)
    {
        var l = files.Where(File.Exists).Select(p => new Item { Id = Http.Secret(), Path = p, Name = System.IO.Path.GetFileName(p), Size = new FileInfo(p).Length, At = at }).ToList(); lock (gate) { all.RemoveAll(i => l.Any(n => i.Path != null && string.Equals(n.Path, i.Path, StringComparison.OrdinalIgnoreCase))); all.AddRange(l); while (all.Count > Most) all.RemoveAt(0); } return l;
    }
    public static void Give(string[] files)
    {
        var l = Add(files, DateTime.UtcNow); if (l.Count == 0) return; string what = l.Count == 1 ? l[0].Name : l.Count + " files"; if (Phone.Connected) { Osd.Show("\uE8EA", what + " on the way to your phone", -1); return; }
        Osd.Show("\uE8EA", "Scan the code to get " + (l.Count == 1 ? "it" : "them"), -1); App.Open(new QrPanel(Phone.Url));
    }
    // words or a link; the phone copies or opens them
    internal static Item AddText(string s, DateTime at) { s = (s ?? "").Trim(); if (s.Length == 0) return null; if (s.Length > 4000) s = s.Substring(0, char.IsHighSurrogate(s[3999]) ? 3999 : 4000); var i = new Item { Id = Http.Secret(), Text = s, Name = Link(s) ? new Uri(s).Host : "Text", At = at }; lock (gate) { all.RemoveAll(x => x.Text == s); all.Add(i); while (all.Count > Most) all.RemoveAt(0); } return i; }
    internal static bool Link(string s) { Uri u; return s.Length < 2000 && !s.Any(char.IsWhiteSpace) && Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https"); }
    static void Ready(string what) { if (Phone.Connected) { Osd.Show("\uE8EA", what + " on the way to your phone", -1); return; } Osd.Show("\uE8EA", "Scan the code to get it", -1); App.Open(new QrPanel(Phone.Url)); }
    // what you copied last: files, a picture, a link or words. A password a password manager marked stays here
    public static void Copied()
    {
        if (!Phone.On || Phone.Url.Length == 0) { Osd.Show("\uE8EA", "Turn on Phone sharing in the settings first", -1); return; }
        try
        {
            var d = System.Windows.Clipboard.GetDataObject(); if (d == null) return; if (ClipHistory.Secret(d)) { Osd.Show("\uE72E", "A password stays on this PC", -1); return; } if (System.Windows.Clipboard.ContainsFileDropList()) { var f = System.Windows.Clipboard.GetFileDropList().Cast<string>().ToArray(); if (Can(f)) Give(f); else Osd.Show("\uE783", "Folders and more than " + Most + " files don't fit", -1); return; }
            if (System.Windows.Clipboard.ContainsText()) { var i = AddText(System.Windows.Clipboard.GetText(), DateTime.UtcNow); if (i != null) { Ready(Link(i.Text) ? "The link is" : "The text is"); return; } }
            var pic = System.Windows.Clipboard.ContainsImage() ? System.Windows.Clipboard.GetImage() : null; if (pic == null) { Osd.Show("\uE783", "Copy something first", -1); return; }
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "G-Notch to phone"), to; Directory.CreateDirectory(dir); foreach (var old in Directory.GetFiles(dir, "Copied *.png")) if (DateTime.UtcNow - File.GetLastWriteTimeUtc(old) > Lasts) File.Delete(old); to = System.IO.Path.Combine(dir, "Copied " + DateTime.Now.ToString("HH.mm.ss") + ".png"); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pic)); using (var f = File.Create(to)) e.Save(f); Give(new[] { to });
        }
        catch (Exception e) { App.Log("to the phone: " + e.Message); Osd.Show("\uE783", "The clipboard is busy, try again", -1); }
    }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = System.Text.RegularExpressions.Regex.Match(q, "^(?:(?:send |copy )?to (?:my )?phone|send (?:this|it|clipboard) to (?:my )?phone)(?:\\s*:?\\s+(.+))?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (!m.Success) yield break; string t = m.Groups[1].Value.Trim();
        yield return new Orders.Order { Glyph = "\uE8EA", Text = t.Length > 0 ? "Send to your phone: " + (t.Length > 50 ? t.Substring(0, 49) + "\u2026" : t) : "Send what you copied to your phone", Kind = "Over your own Wi-Fi", Act = () => { if (t.Length == 0 || !Phone.On || Phone.Url.Length == 0) Copied(); else { AddText(t, DateTime.UtcNow); Ready("It is"); } } };
    }
    // for the phone's page: no paths, only what it needs to show
    internal static object[] Say() { return Now(DateTime.UtcNow).Select(i => (object)new Dictionary<string, object> { { "id", i.Id }, { "name", i.Name }, { "size", i.Text != null ? "" : FileCell.Words(i.Size) }, { "pic", i.Picture }, { "text", i.Text }, { "link", i.Text != null && Link(i.Text) } }).ToArray(); }
    static Item Of(string id) { return Now(DateTime.UtcNow).FirstOrDefault(i => Http.Same(i.Id, id)); }
    internal static Http.Res Look(string id) { var i = Of(id); if (i == null || !i.Picture) return Http.Res.No(404); try { int w, h; return new Http.Res { Body = ShelfWork.Jpeg(i.Path, 640, 78, out w, out h), Type = "image/jpeg" }; } catch (Exception) { return Http.Res.No(404); } }
    internal static Http.Res File_(string id, Func<bool> welcome, string who)
    {
        var i = Of(id); if (i == null || i.Path == null) return Http.Res.No(404); FileStream f; try { f = new FileStream(i.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; return Http.Res.No(404); }
        return new Http.Res { Source = f, Size = f.Length, Go = welcome, Type = "application/octet-stream", Extra = "Content-Disposition: attachment; filename*=UTF-8''" + Uri.EscapeDataString(i.Name) + "\r\n", Done = () => { bool first = !i.Taken; i.Taken = true; if (first && App.UI != null) App.UI.BeginInvoke(new Action(() => Osd.Show("\uE73E", i.Name + " is on " + who, -1))); } };
    }
}
