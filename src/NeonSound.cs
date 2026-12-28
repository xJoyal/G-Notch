using System;
using System.Threading.Tasks;

// What a message sounds like: a robot. A servo winds up, a machine voice says three syllables in stepped notes, and two beeps confirm. Made here the first time it is needed; each pair of colours has its own key.
static class NeonSound
{
    const int Rate = 44100; static float[] wave; static readonly int[] Keys = { 0, 3, 5, -2, 7, -4 }; internal static readonly double[] Louds = { 0, .22, .45, .8 };
    public static int Level { get { return (int)Settings.Num("note.sound", 2, 0, 3); } }
    public static void Play(int pair) { double loud = Louds[Level]; if (loud == 0 || Notch.Force != null) return; double step = Math.Pow(2, Keys[Math.Max(0, pair) % Keys.Length] / 12.0); Task.Run(() => { if (wave == null) wave = Make(); TypeSound.Note(wave, step, loud, .5); }); }

    // one syllable: when, how long, which note, and the vowel's three resonances at its start and its end
    static readonly double[][] Says = { new[] { .15, .15, 146.8, 270, 2290, 3010, 570, 840, 2410 }, new[] { .34, .13, 220, 730, 1090, 2440, 730, 1090, 2440 }, new[] { .50, .34, 174.6, 300, 870, 2240, 270, 2290, 3010 } };
    internal static float[] Make()
    {
        const double Tau = 6.28318530718; int n = (int)(1.45 * Rate); var o = new double[n]; Func<double, double, double, double> env = (t, len, soft) => t < 0 || t > len ? 0 : Math.Min(1, Math.Min(t, len - t) / soft);
        double servo = 0; for (int i = 0; i < n && i < .15 * Rate; i++) { double t = i / (double)Rate, hz = 260 * Math.Pow(2, Math.Floor(t / .0185) * 4 / 12.0); servo += hz / Rate; o[i] += .15 * env(t, .148, .004) * (servo % 1 < .5 ? 1 : -1); }   // climbs in steps, as a motor does
        foreach (var y in Says)
        {
            double p = 0; var a = new double[3]; var b = new double[3]; int from = (int)(y[0] * Rate), len = (int)(y[1] * Rate);
            for (int i = 0; i < len + 2000 && from + i < n; i++)
            {
                double t = i / (double)Rate, k = Math.Min(1, t / y[1]), v = 0; p += y[2] / Rate; double buzz = i < len ? (p % 1 < .22 ? .78 : -.22) + .5 * (2 * (p * 1.007 % 1) - 1) : 0;   // no vibrato, no glide: that makes it a machine
                for (int f = 0; f < 3; f++) { double hz = y[3 + f] + (y[6 + f] - y[3 + f]) * k, r = Math.Exp(-Math.PI * (70 + 45 * f) / Rate), x = (1 - r) * 2 * Math.Sin(Tau * hz / Rate) * buzz + 2 * r * Math.Cos(Tau * hz / Rate) * a[f] - r * r * b[f]; b[f] = a[f]; a[f] = x; v += x * (f == 0 ? 1 : f == 1 ? 1.7 : 2); }
                o[from + i] += 2.5 * v * env(t, y[1] + .04, .006) * (.45 + .55 * Math.Sin(Tau * 62 * t));   // the ring of metal
            }
            for (int i = from; i < n && i < from + .12 * Rate; i++) { double t = (i - from) / (double)Rate; o[i] += .45 * Math.Exp(-t * 40) * Math.Sin(Tau * (70 * t + 2.2 * (1 - Math.Exp(-t * 45)))); }   // a relay behind each syllable
        }
        foreach (var e in new[] { new[] { .88, 1760 }, new[] { .965, 2637 } }) for (int i = (int)(e[0] * Rate); i < n && i < (e[0] + .07) * Rate; i++) { double t = i / (double)Rate - e[0]; o[i] += .27 * env(t, .065, .003) * (Math.Sin(Tau * e[1] * t) + .3 * Math.Sin(Tau * 3 * e[1] * t)); }
        double held = 0, mild = 0; for (int i = 0; i < n; i++) { if (i % 4 == 0) held = Math.Round(o[i] * 24) / 24; mild += .62 * (held - mild); o[i] = .45 * o[i] + .55 * mild; }   // few bits, few samples
        int late = (int)(.125 * Rate); for (int i = late; i < n; i++) o[i] += .27 * o[i - late];   // a steel room
        double top = 0; for (int i = 0; i < n; i++) { o[i] = Math.Tanh(1.4 * o[i]) * Math.Min(1, (n - i) / (.25 * Rate)); top = Math.Max(top, Math.Abs(o[i])); }
        var w = new float[n]; for (int i = 0; i < n; i++) w[i] = (float)(o[i] / top); return w;
    }
}
