using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// Settings > General > Mode: how much G-Notch does, in one tap. A mode is nothing but these settings, so changing one of them makes it "Yours" again.
static class Mode
{
    internal static readonly string[] Names = { "Normal", "Expert", "Battery saver", "Yours" };
    static readonly string[] says = {
        "The quiet one: your wallpaper and the clock on the desktop, songs and lyrics in the notch, no extras. Voice control and the touchpad stay as you have them.",
        "Everything at once: living wallpaper, music and lyrics on the desktop, seasons, Germu out and about, the ring, window tricks, and voice control if you have its speech model. Best on a strong PC, with the charger in.",
        "As little work as possible, with or without the charger: a still desktop, plain fades, no extras and no listening for its name. Without the charger the wallpaper and music on the desktop rest.",
        "Your own mix of settings. It is kept when you try a mode, and waits here." };
    // key, what it is when never touched, Normal, Expert, Battery saver. *: anything but off will do, yours if you had one. =: as you have it in Yours
    // Not in here: what sends something out or needs your OK (phone, frame rate), and what gets in the way of work (dimmed windows, a cursor trail)
    static readonly string[][] all = @"live.on 0 0 1 0
ascii.on 0 0 0 0
music.tpl off off *planet off
music.style off off *kinetic off
music.lyrics 0 = 1 =
season.mode Automatic Off *Automatic Off
clock.on 1 1 1 1
sky.on 1 1 1 0
confetti.on 1 1 1 0
title.song 0 0 1 0
pet.on 0 0 1 0
pet.paws 0 0 1 0
ring.on 0 0 1 0
toss.on 0 0 1 0
altdrag.on 0 0 1 0
shelf.shake 0 0 1 0
pad.on 0 = 1 =
voice.on 0 = 1 0
standby.after 0 0 *5 0
world.smooth 1 1 1 0
motion.calm 0 0 0 0
light.mode 0 0 2 1
battery.less 0 0 0 1
desk.keep 1 1 1 0".Split('\n').Select(l => l.Trim().Split(' ')).ToArray();
    static bool Off(string v) { return v == "" || v == "0" || v.Equals("off", StringComparison.OrdinalIgnoreCase); }
    static bool Fits(string want, string has) { return want == "=" || (want[0] == '*' ? !Off(has) : want == has); }
    // which one these settings are; 3: none of them. A PC where nothing was ever changed is Normal
    internal static int Of(Func<string, string, string> get, bool ears) { if (all.All(a => Has(get, a) == a[1])) return 0; for (int m = 0; m < 3; m++) if (all.All(a => a[0] == "voice.on" && m == 1 && !ears || Fits(a[m + 2], Has(get, a)))) return m; return 3; }
    static string Has(Func<string, string, string> get, string[] a) { string v = get(a[0], a[1]); return v == "" ? a[1] : v; }
    internal static int Now { get { return Of(Settings.Get, Whisper.Here); } }
    static Dictionary<string, string> Own(string kept) { return kept.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2 && all.Any(a => a[0] == x[0])).ToDictionary(x => x[0], x => x[1]); }
    // the settings to write for a mode, yours kept first
    internal static List<object> Change(int to, Func<string, string, string> get, bool ears)
    {
        string kept = get("mode.own", ""); if (Of(get, ears) == 3) kept = string.Join(";", all.Select(a => a[0] + "=" + Has(get, a))); var own = Own(kept); var l = new List<object> { "mode.own", kept };
        foreach (var a in all)
        {
            string has = Has(get, a), mine, want = to == 3 ? (own.TryGetValue(a[0], out mine) ? mine : has) : a[to + 2]; if (a[0] == "voice.on" && to == 1 && !ears) continue;
            if (want == "=") want = own.TryGetValue(a[0], out mine) ? mine : has; else if (to < 3) { if (Fits(want, has)) continue; if (want[0] == '*') want = own.TryGetValue(a[0], out mine) && !Off(mine) ? mine : want.Substring(1); }
            if (want != has) { l.Add(a[0]); l.Add(want); }
        }
        return l;
    }
    static void Pick(int to) { var l = Change(to, Settings.Get, Whisper.Here); Settings.Set((string)l[0], l[1], l.Skip(2).ToArray()); }

    internal static void Card(StackPanel p, Action again)
    {
        int now = Now; p.Children.Add(Set.Head("Mode")); Set.Gallery(p, 4, now == 3 || Settings.Get("mode.own", "") != "" ? Names : Names.Take(3).ToArray(), Picture, now, n => { Pick(n); again(); }, .62); p.Children.Add(Set.Note(says[now]));
    }
    static UIElement Picture(int n)
    {
        var notch = new Border { Width = 44, Height = 9, CornerRadius = new CornerRadius(0, 0, 5, 5), Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center };
        if (n == 1) { var g = new Grid { Children = { Set.Thumb("music-planet"), notch } }; return g; }
        if (n == 0) return Set.Screen(new TextBlock { Text = "9:41", FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, notch);
        var icon = UI.Glyph(n == 2 ? "\uE83F" : "\uE77B", 26, n == 2 ? new SolidColorBrush(Color.FromRgb(52, 199, 89)) : Brushes.White); if (n == 3) return Set.Screen(icon, notch);
        return new Grid { Background = new SolidColorBrush(Color.FromRgb(16, 18, 20)), Children = { icon, notch } };
    }

    internal static void Test(Action<string, bool> check)
    {
        var s = new Dictionary<string, string> { { "live.on", "1" }, { "music.tpl", "half" }, { "music.style", "kinetic" }, { "season.mode", "Off" }, { "voice.on", "1" } }; Func<string, string, string> get = (k, d) => { string v; return s.TryGetValue(k, out v) ? v : d; }; Action<int> go = n => { var l = Change(n, get, true); for (int i = 0; i < l.Count; i += 2) s[(string)l[i]] = (string)l[i + 1]; };
        bool ok = Of(get, true) == 3; var was = all.ToDictionary(a => a[0], a => Has(get, a)); for (int m = 0; m < 3; m++) { go(m); ok &= Of(get, true) == m; if (m == 0) ok &= s["voice.on"] == "1"; if (m == 1) ok &= s["music.tpl"] == "half" && s["season.mode"] == "Automatic"; } go(3); check("mode: each one is recognised, Expert takes your own music template, and yours comes back as it was", ok && all.All(a => Has(get, a) == was[a[0]]));
        go(0); s["voice.on"] = "0"; go(0); check("mode: Normal picked again brings your voice control back", s["voice.on"] == "1"); go(3); go(1); s["ring.on"] = "0"; go(0); go(3); check("mode: a changed mode is yours, and an untouched PC is Normal", s["ring.on"] == "0" && s["toss.on"] == "1" && Of((k, d) => k == "season.mode" ? "Off" : d, false) == 0 && Of((k, d) => d, false) == 0);
        check("mode: every value is one its setting knows", all.All(a => a.Length == 5) && Scene.Templates.Contains("planet") && Scene.Styles.Contains("kinetic") && AutoStandby.Minutes.Contains(5));
    }
}
