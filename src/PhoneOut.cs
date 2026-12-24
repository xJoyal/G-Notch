using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// Files on their way to the phone. Only what you dropped into the Phone pocket, only for phones that scanned the code, on the same Wi-Fi, and only for ten minutes.
static class PhoneOut
{
    public class Item { public string Id, Path, Name; public long Size; public DateTime At; public bool Taken; public bool Picture { get { return ShelfWork.IsPicture(Path); } } }
    static readonly List<Item> all = new List<Item>(); static readonly object gate = new object(); internal static readonly TimeSpan Lasts = TimeSpan.FromMinutes(10); const int Most = 12;
    public static bool Can(string[] f) { return Phone.On && Phone.Url.Length > 0 && f.Length <= Most && f.All(File.Exists); }
    internal static List<Item> Now(DateTime at) { lock (gate) { all.RemoveAll(i => at - i.At > Lasts); return all.ToList(); } }
    public static void Clear() { lock (gate) all.Clear(); }
    internal static List<Item> Add(string[] files, DateTime at)
    {
        var l = files.Where(File.Exists).Select(p => new Item { Id = Http.Secret(), Path = p, Name = System.IO.Path.GetFileName(p), Size = new FileInfo(p).Length, At = at }).ToList(); lock (gate) { all.RemoveAll(i => l.Any(n => string.Equals(n.Path, i.Path, StringComparison.OrdinalIgnoreCase))); all.AddRange(l); while (all.Count > Most) all.RemoveAt(0); } return l;
    }
    public static void Give(string[] files)
    {
        var l = Add(files, DateTime.UtcNow); if (l.Count == 0) return; string what = l.Count == 1 ? l[0].Name : l.Count + " files"; if (Phone.Connected) { Osd.Show("\uE8EA", what + " on the way to your phone", -1); return; }
        Osd.Show("\uE8EA", "Scan the code to get " + (l.Count == 1 ? "it" : "them"), -1); App.Open(new QrPanel(Phone.Url));
    }
    // for the phone's page: no paths, only what it needs to show
    internal static object[] Say() { return Now(DateTime.UtcNow).Select(i => (object)new Dictionary<string, object> { { "id", i.Id }, { "name", i.Name }, { "size", FileCell.Words(i.Size) }, { "pic", i.Picture } }).ToArray(); }
    static Item Of(string id) { return Now(DateTime.UtcNow).FirstOrDefault(i => Http.Same(i.Id, id)); }
    internal static Http.Res Look(string id) { var i = Of(id); if (i == null || !i.Picture) return Http.Res.No(404); try { int w, h; return new Http.Res { Body = ShelfWork.Jpeg(i.Path, 640, 78, out w, out h), Type = "image/jpeg" }; } catch (Exception) { return Http.Res.No(404); } }
    internal static Http.Res File_(string id, Func<bool> welcome, string who)
    {
        var i = Of(id); if (i == null) return Http.Res.No(404); FileStream f; try { f = new FileStream(i.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; return Http.Res.No(404); }
        return new Http.Res { Source = f, Size = f.Length, Go = welcome, Type = "application/octet-stream", Extra = "Content-Disposition: attachment; filename*=UTF-8''" + Uri.EscapeDataString(i.Name) + "\r\n", Done = () => { bool first = !i.Taken; i.Taken = true; if (first && App.UI != null) App.UI.BeginInvoke(new Action(() => Osd.Show("\uE73E", i.Name + " is on " + who, -1))); } };
    }
}
