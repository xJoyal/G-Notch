using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;

// Right-click on the desktop while Stage is on: over a piece, its styles, Hide and Reset; over an empty spot, widgets, hidden
// pieces and Windows' own menu. Over a desktop icon Windows gets the click back and shows the icon's menu as always.
static class StageMenu
{
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr extra);
    public static readonly UIntPtr Ours = new UIntPtr(0x47E2);   // marks a click we give back to Windows, so the hook lets it through

    public class Piece { public string Id, Name; public string[] Looks, Says; }
    public static readonly Piece[] All = {
        new Piece { Id = "st.clock", Name = "Date and time", Looks = new[] { "metal", "outline", "neon", "stack", "thin", "day" }, Says = new[] { "Metal", "Outline", "Neon", "Stacked", "Thin", "Big day" } },
        new Piece { Id = "st.words", Name = "Lyrics", Looks = new[] { "line", "roll", "echo", "box" }, Says = new[] { "Whole line", "Barrel", "Echo", "Boxed word" } },
        new Piece { Id = "st.list", Name = "Recent songs", Looks = new[] { "tilt", "flat", "bare" }, Says = new[] { "Tilted glass", "Flat glass", "No card" } },
        new Piece { Id = "st.cover", Name = "Covers", Looks = new[] { "row", "fan", "round" }, Says = new[] { "Row", "Fanned out", "Round" } },
        new Piece { Id = "st.bar", Name = "Player", Looks = new[] { "glass", "colour", "bare" }, Says = new[] { "Glass", "Song's colour", "No bar" } },
        new Piece { Id = "st.film", Name = "Video", Looks = new[] { "full", "card", "polaroid", "tilt", "round" }, Says = new[] { "Over the whole screen", "In a card", "Polaroid", "Tilted screen", "Round window" } },
        new Piece { Id = "rm.wall", Name = "Lyrics on the wall", Looks = new[] { "wall", "line", "roll", "echo", "box" }, Says = new[] { "Written on the wall", "Glowing line", "Barrel", "Echo", "Boxed word" } },
        new Piece { Id = "rm.place", Name = "Room", Looks = new[] { "studio", "hifi", "winter" }, Says = new[] { "Sunny studio", "Hi-fi corner", "Winter cabin" } },
        new Piece { Id = "rm.light", Name = "Light", Looks = new[] { "auto", "morning", "evening", "night" }, Says = new[] { "By the hour", "Morning sun", "Golden evening", "Lamplight" } },
        new Piece { Id = "rm.view", Name = "View", Looks = new[] { "wide", "close", "top" }, Says = new[] { "The room", "Close to the record", "From above" } },
        new Piece { Id = "rm.wood", Name = "Wood and turntable", Looks = new[] { "walnut", "black", "cream" }, Says = new[] { "Walnut", "Black", "Cream" } } };
    public static bool Framed { get { return Settings.Get("st.film.look", "full") != "full"; } }   // the video has a place of its own
    static IEnumerable<Piece> Here { get { return All.Where(p => Stage.Letters ? p.Id == "rm.wall" && Stage.Room : p.Id[0] == (Stage.Room ? 'r' : 's')); } } static bool Fixed(Piece p) { return p.Id.StartsWith("rm.") && p.Id != "rm.wall" || p.Id == "st.film"; }   // the room is one picture; only the words move

    public static string Look(Piece p) { string l = Settings.Get(p.Id + ".look", p.Looks[0]); return p.Looks.Contains(l) ? l : p.Looks[0]; }
    public static bool Hidden(string id) { return Settings.Bool(id + ".hide", false); }
    public static string Js() { return "{ " + string.Join(", ", All.Select(p => p.Id.Substring(3) + ": \"" + (Hidden(p.Id) ? "off" : Look(p)) + "\"")) + (Settings.Bool("rm.dark", false) ? ", dark: 1" : "") + " }"; }
    static void Set(string key, object v) { Settings.Set(key, v); DeskLayout.Write(); }

    // called when the hook has held back a right-click at (x, y), in real pixels
    public static void Clicked(int x, int y)
    {
        var icon = Task.Run(() => { try { var e = AutomationElement.FromPoint(new Point(x, y)); return e != null && e.Current.ControlType == ControlType.ListItem; } catch (Exception) { return true; } });
        Task.WhenAny(icon, Task.Delay(700)).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (!icon.IsCompleted || icon.Result) GiveBack(); else Show(x, y); })));   // no answer in time: Windows' menu, as if we were not here
    }
    static void GiveBack() { mouse_event(0x8, 0, 0, 0, Ours); mouse_event(0x10, 0, 0, 0, Ours); }

    static void Show(int x, int y)
    {
        var b = Scr.Px; string id = DeskLayout.Hit(x - b.X, y - b.Y, b.Width, b.Height); var piece = All.FirstOrDefault(p => p.Id == id);
        double k = 1 / Scr.K; For(piece, x * k + 125, y * k).Show();
    }
    internal static PopMenu For(Piece p, double cx, double y)
    {
        var m = new PopMenu(cx, y) { Down = true }; const string Tick = "\uE73E", None = " ";
        if (p != null)
        {
            m.Header(p.Name); string now = Look(p);
            for (int i = 0; i < p.Looks.Length; i++) { string l = p.Looks[i]; m.Item(l == now ? Tick : None, p.Says[i], () => Set(p.Id + ".look", l)); } if (p.Id == "st.film" && Framed) m.Line().Item("\uE72C", "Reset", () => DeskLayout.Reset(p.Id)).Item("\uE90D", "Move and resize", LayoutEditor.Toggle); if (Fixed(p)) return m;
            m.Line(); m.Item("\uED1A", "Hide", () => Set(p.Id + ".hide", true)); m.Item("\uE72C", "Reset", () => { Set(p.Id + ".look", p.Looks[0]); DeskLayout.Reset(p.Id); }); m.Item("\uE90D", "Move and resize", LayoutEditor.Toggle); return m;
        }
        m.Header(Stage.Room ? "Record room" : Stage.Letters ? "Cassette" : "Stage"); if (Stage.Room || Stage.Letters) m.Item("\uE8D2", !Stage.Letters ? "Draw it in letters" : Stage.Room ? "Make it a real room" : "Draw it simply", () => Set(Stage.LettersKey, !Stage.Letters)); foreach (var q in Here.Where(Fixed)) { var pick = q; m.Item(q.Id == "st.film" ? "\uE714" : q.Id == "rm.light" ? "\uE706" : q.Id == "rm.view" ? "\uE722" : q.Id == "rm.wood" ? "\uE790" : "\uE80F", q.Name + ": " + q.Says[Array.IndexOf(q.Looks, Look(q))], () => For(pick, cx, y).Show()); } foreach (var q in Here.Where(q => Hidden(q.Id))) { var show = q; m.Item("\uE890", "Show " + q.Name.ToLowerInvariant(), () => Set(show.Id + ".hide", false)); }
        m.Item("\uE710", "Add a widget", () => AddWidget(cx, y).Show()); m.Item("\uE90D", "Move and resize", LayoutEditor.Toggle); m.Item("\uE713", "Settings", App.ShowConfig); m.Line(); m.Item("\uE712", "Windows' menu", () => { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; t.Tick += (s, e) => { t.Stop(); GiveBack(); }; t.Start(); }); return m;
    }
    internal static PopMenu AddWidget(double cx, double y)
    {
        var m = new PopMenu(cx, y) { Down = true }; m.Header("Add a widget"); for (int i = 0; i < DeskWidgets.Kinds.Length; i++) { string kind = DeskWidgets.Kinds[i]; m.Item("\uE710", DeskWidgets.Names[i], () => DeskWidgets.Add(kind, "")); }
        m.Line(); m.Item("\uE774", "Your own: web page or HTML file", () => ConfigWindow.OpenPage("Widgets")); return m;
    }
}
