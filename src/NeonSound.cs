using System;
using System.Threading.Tasks;

// What a message sounds like: a riser, a hit with a deep drop, a chopped synth chord and five glass notes with an echo. Made here the first time it is needed; each pair of colours has its own key.
static class NeonSound
{
    const int Rate = 44100; static float[] wave; static readonly int[] Keys = { 0, 3, 5, -2, 7, -4 }; internal static readonly double[] Louds = { 0, .22, .45, .8 };
    public static int Level { get { return (int)Settings.Num("note.sound", 2, 0, 3); } }
    public static void Play(int pair) { double loud = Louds[Level]; if (loud == 0 || Notch.Force != null) return; double step = Math.Pow(2, Keys[Math.Max(0, pair) % Keys.Length] / 12.0); Task.Run(() => { if (wave == null) wave = Make(); TypeSound.Note(wave, step, loud, .5); }); }

    static double Saw(double p) { p -= Math.Floor(p); return 2 * p - 1; }
    internal static float[] Make()
    {
        const double Hit = .15, Tau = 6.28318530718; int n = (int)(1.7 * Rate); var o = new double[n]; var r = new Random(7); double lo = 0, band = 0, a = 0, b = 0, sub = 0, rise = 0;
        double[] chord = { 110, 110.7, 164.8, 220, 221.3, 261.6 }, glass = { 880, 1318.5, 1046.5, 1760, 2093 };
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate, h = t - Hit, s = 0;
            if (h < 0) { double k = t / Hit; lo += (.05 + .5 * k * k) * (r.NextDouble() * 2 - 1 - lo); rise += 180 * Math.Pow(9, k) / Rate; s += k * k * (.55 * lo + .16 * Saw(rise)); }
            else
            {
                sub += (46 + 120 * Math.Exp(-h * 22)) / Rate; s += .60 * Math.Exp(-h * 5.5) * Math.Sin(Tau * sub);                       // the deep drop
                band += .6 * (r.NextDouble() * 2 - 1 - band); s += .5 * Math.Exp(-h * 90) * band;                                          // its edge
                double c = 0; foreach (double f in chord) c += Saw(f * h); double cut = .03 + .5 * Math.Exp(-h * 7), gate = h < .09 || (int)(h / .0625) % 2 == 0 ? 1 : .18; a += cut * (c / 6 - a); b += cut * (a - b); s += .95 * b * gate * Math.Exp(-h * 3.4);   // the chord, closing and chopped
            }
            for (int j = 0; j < glass.Length; j++) { double g = h - .07 - j * .068; if (g < 0) continue; double m = Math.Sin(Tau * glass[j] * 2.01 * g) * 2.2 * Math.Exp(-g * 16); s += .36 * Math.Min(1, g * 900) * Math.Exp(-g * (j == 4 ? 5 : 9)) * Math.Sin(Tau * glass[j] * g + m); }
            o[i] = s;
        }
        int late = (int)(.17 * Rate); for (int i = late; i < n; i++) o[i] += .30 * o[i - late];   // echo
        double top = 0; for (int i = 0; i < n; i++) { o[i] = Math.Tanh(1.3 * o[i]) * Math.Min(1, (n - i) / (.25 * Rate)); top = Math.Max(top, Math.Abs(o[i])); }
        var w = new float[n]; for (int i = 0; i < n; i++) w[i] = (float)(o[i] / top); return w;
    }
}
