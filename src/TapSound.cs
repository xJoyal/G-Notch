using System;
using System.Collections.Generic;

// What a click on a living scene sounds like. Every sound is made here, the first time it is needed. Only with the scenes' sound on, and never over your music.
static class TapSound
{
    const int Rate = 44100; static readonly Dictionary<string, float[]> made = new Dictionary<string, float[]>();
    internal static string Kind(string world) { switch (world) { case "": return null; case "pet": return "purr"; case "room": return "lamp"; case "pond": case "photo": return "drop"; case "space": case "aurora": case "earth": return "chime"; case "sky": case "fuji": return "petals"; case "forest": return "flies"; case "lanterns": return "lantern"; default: return "rocket"; } }
    // x: 0 left to 1 right
    public static void Play(string world, double x) { string k = Kind(world); if (k == null || !Settings.Bool("world.sound", false) || Media.Playing) return; float[] w; if (!made.TryGetValue(k, out w)) made[k] = w = Make(k); TypeSound.Note(w, 1, .1 + .9 * Sounds.Volume * Sounds.Volume, x); }
    static void Bell(double[] o, double at, double hz, double loud, double life) { int a = (int)(at * Rate); for (int i = a; i < o.Length; i++) { double t = (i - a) / (double)Rate; if (t > life * 6) break; o[i] += loud * Math.Min(1, t * 300) * (Math.Exp(-t / life) * Math.Sin(6.28319 * hz * t) + .35 * Math.Exp(-t / life * 2.2) * Math.Sin(6.28319 * hz * 2.76 * t)); } }
    internal static float[] Make(string kind)
    {
        var r = new Random(3); double secs = kind == "lamp" ? .12 : kind == "drop" ? .7 : kind == "rocket" ? 2.0 : kind == "bell" ? 4.6 : 1.8; var o = new double[(int)(secs * Rate)]; double lo = 0, lo2 = 0; Func<double> noise = () => r.NextDouble() * 2 - 1;
        if (kind == "drop") foreach (var d in new[] { new[] { 0, 330, 1.0 }, new[] { .13, 520, .45 }, new[] { .23, 700, .22 } }) { double ph = 0; int a = (int)(d[0] * Rate); for (int i = a; i < o.Length; i++) { double t = (i - a) / (double)Rate; ph += 6.28319 * d[1] * (1 + 1.5 * (1 - Math.Exp(-t * 26))) / Rate; o[i] += .55 * d[2] * Math.Min(1, t * 700) * Math.Exp(-t * 19) * Math.Sin(ph); } }
        else if (kind == "chime") { var h = new[] { 1318.5, 1568, 1975.5, 2349.3, 2637 }; for (int i = 0; i < h.Length; i++) Bell(o, .30 + i * .055, h[i], .15, .34); for (int i = 0; i < o.Length; i++) { double t = i / (double)Rate; lo += .30 * (noise() - lo); lo2 += .04 * (lo - lo2); o[i] += .30 * (lo - lo2) * Math.Exp(-Math.Pow((t - .28) / .15, 2)); } }
        else if (kind == "bell") foreach (double at in new[] { 0, 1.5 }) { Bell(o, at, 220, .20, 1.1); Bell(o, at, 440, .30, .8); Bell(o, at, 523.3, .16, .6); Bell(o, at, 880, .10, .35); }   // a stroke has a low hum, the note, and a minor third above
        else if (kind == "lamp") foreach (double at in new[] { 0, .035 }) { int a = (int)(at * Rate); for (int i = a; i < o.Length; i++) { double t = (i - a) / (double)Rate; lo += .5 * (noise() - lo); o[i] += .6 * Math.Min(1, t * 9000) * Math.Exp(-t * 420) * (lo + .7 * Math.Sin(6.28319 * 1900 * t)); } }
        else if (kind == "purr") { Bell(o, 0, 784, .16, .22); Bell(o, .12, 1174.7, .14, .28); for (int i = 0; i < o.Length; i++) { double t = i / (double)Rate; lo += .035 * (noise() - lo); o[i] += 1.5 * lo * Math.Pow(.5 + .5 * Math.Sin(6.28319 * 25 * t), 2) * Math.Min(1, Math.Max(0, t - .15) * 5) * Math.Exp(-Math.Pow((t - .8) / .5, 2)); } }
        else if (kind == "flies") { var h = new[] { 1046.5, 1174.7, 1396.9, 1568, 1760, 2093 }; for (int i = 0; i < 9; i++) Bell(o, i * .10 + .05 * r.NextDouble(), h[r.Next(6)] * (r.Next(3) == 0 ? 2 : 1), .10, .16); }
        else if (kind == "petals" || kind == "lantern") { bool warm = kind == "lantern"; for (int i = 0; i < o.Length; i++) { double t = i / (double)Rate, up = Math.Min(1, t / (warm ? .25 : .06)); lo += (warm ? .05 : .22) * (noise() - lo); lo2 += (warm ? .006 : .05) * (lo - lo2); o[i] += (warm ? 1.5 : .55) * (lo - lo2) * up * Math.Exp(-t * (warm ? 2.6 : 5)) * (1 + .4 * Math.Sin(t * (warm ? 21 : 46))); } if (warm) { Bell(o, .12, 392, .10, .5); Bell(o, .24, 587.3, .08, .5); } }
        else { double ph = 0; for (int i = 0; i < o.Length; i++) { double t = i / (double)Rate; if (t < .42) { ph += 6.28319 * (900 + 1500 * t / .42) / Rate; o[i] += .07 * Math.Min(1, t * 20) * Math.Min(1, (.42 - t) * 20) * (Math.Sin(ph) + .6 * noise()); } } var b = Fireworks.Bang(); int at = (int)(.42 * Rate); for (int i = 0; i < b.Length && i + at < o.Length; i++) o[i + at] += .8 * b[i]; for (int c = 0; c < 26; c++) { int a = (int)((.75 + .8 * r.NextDouble()) * Rate); double l = .10 + .12 * r.NextDouble(); for (int i = 0; i < 260 && a + i < o.Length; i++) o[a + i] += l * noise() * Math.Exp(-i / 45.0); } }
        double top = 1e-6; foreach (double v in o) top = Math.Max(top, Math.Abs(v)); double g = Math.Min(1, .8 / top); var f = new float[o.Length]; int fade = Rate / 25; for (int i = 0; i < f.Length; i++) f[i] = (float)(o[i] * g * Math.Min(1, (f.Length - 1 - i) / (double)fade)); return f;
    }
}
