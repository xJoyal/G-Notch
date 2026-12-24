using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Germu, as the dog she is. One drawing with moving parts, so one mood flows into the next. Drawn from numbers (Pose), sharp at any size.
// Love .. Stargaze are the acts Germu plays by herself (see DayActs / NightActs).
enum Mood { Idle, Blink, Happy, Sleep, Charge, Love, Surprised, Tilt, Treat, Yawn, Stargaze }

static partial class Mascot
{
    // by day and at night (19:00-6:00) she goes through these
    public static readonly Mood[] DayActs = { Mood.Idle, Mood.Idle, Mood.Tilt, Mood.Happy, Mood.Idle, Mood.Love, Mood.Surprised, Mood.Idle, Mood.Treat }, NightActs = { Mood.Idle, Mood.Stargaze, Mood.Tilt, Mood.Yawn, Mood.Idle, Mood.Love, Mood.Stargaze };
    public static bool Night(DateTime t) { return t.Hour >= 19 || t.Hour < 6; }
    // on: what she stands on. On a pale surface light can't glow, so the line is dark there.
    public enum On { Any, Pale, Black }

    // everything that can move. Drop: how low each ear hangs, below 0 it goes up; Flop: one ear raised; Lids 1 open; Smile: closed eyes curve up; Cut: a bite out of the eyes, so they look aside
    public class Pose
    {
        public double DropL, DropR, FlopL, FlopR, Lids = 1, Big = 1, Smile, Cut, X, Y, Tilt, Jaw; public Color Line, Glow;
        double[] All { get { return new[] { DropL, DropR, FlopL, FlopR, Lids, Big, Smile, Cut, X, Y, Tilt, Jaw, Line.R, Line.G, Line.B, Glow.R, Glow.G, Glow.B }; } }
        static byte Part(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
        public static Pose From(double[] v) { return new Pose { DropL = v[0], DropR = v[1], FlopL = v[2], FlopR = v[3], Lids = v[4], Big = v[5], Smile = v[6], Cut = v[7], X = v[8], Y = v[9], Tilt = v[10], Jaw = v[11], Line = Color.FromRgb(Part(v[12]), Part(v[13]), Part(v[14])), Glow = Color.FromRgb(Part(v[15]), Part(v[16]), Part(v[17])) }; }
        public double[] Numbers() { return All; }
    }
    static Color C(uint c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    public static Pose Of(Mood m, int look)
    {
        var p = new Pose { X = look * 1.5, Line = C(0xC9F0FA), Glow = C(0x4FC3F0) };
        switch (m)
        {
            case Mood.Blink: p.Lids = 0; break;
            case Mood.Happy: p.Lids = 0; p.Smile = 1; p.Jaw = .8; p.X = 0; p.Line = C(0xF9E3AE); p.Glow = C(0xF2B531); break;
            case Mood.Treat: p.DropL = p.DropR = -.35; p.Big = 1.15; p.Jaw = 1; p.Y = -.8; p.Line = C(0xF9E3AE); p.Glow = C(0xF2B531); break;
            case Mood.Love: p.Lids = 0; p.Smile = 1; p.X = 0; p.Line = C(0xFBCFDB); p.Glow = C(0xFF4F86); break;
            case Mood.Sleep: p.Lids = 0; p.X = 0; p.DropL = p.DropR = 1; p.Glow = C(0x3E9BFF); break;
            case Mood.Yawn: p.Lids = 0; p.X = 0; p.DropL = p.DropR = .55; p.Jaw = 1.9; p.Glow = C(0x3E9BFF); break;
            case Mood.Charge: p.Line = C(0x86F7A2); p.Glow = C(0x22D65A); break;
            case Mood.Surprised: p.DropL = p.DropR = -1; p.Big = 1.32; p.Line = C(0xDDF7FF); break;
            case Mood.Tilt: p.FlopR = 1; p.Tilt = 8; p.Cut = 1; p.X = look == 0 ? 1.5 : look * 1.5; break;
            case Mood.Stargaze: p.DropL = p.DropR = -.3; p.Big = 1.12; p.Y = -2.4; p.Cut = .8; p.X = 1.6; p.Line = C(0xDCD6FF); p.Glow = C(0x8A6CFF); break;
        }
        return p;
    }
    // how she takes a message, once its card is gone; a message from another app makes her look up
    internal static Mood Feels(string id) { if (id == null || !id.StartsWith("germu.") && id != "bills" && id != "limits") return Mood.Surprised; switch (id) { case "germu.download": case "germu.phone": case "germu.usb": case "germu.cards": return Mood.Treat; case "germu.phone.on": case "germu.task": case "germu.habit": case "germu.morning": case "germu.buds": return Mood.Happy; case "germu.recap": return Mood.Love; case "germu.battery": case "germu.busy": case "limits": return Mood.Yawn; default: return Mood.Surprised; } }
    // seconds one round of the hearts, the Zs or the sparks takes; 0: this mood has nothing that floats
    internal static double Round_(Mood m) { return m == Mood.Love ? 2.4 : m == Mood.Sleep ? 3.2 : m == Mood.Charge ? 1.4 : m == Mood.Surprised ? .9 : m == Mood.Stargaze ? 2.6 : 0; }

    static readonly Dictionary<string, DrawingImage> cache = new Dictionary<string, DrawingImage>(); public static void ClearCache() { cache.Clear(); }
    public static DrawingImage Get(Mood mood, int look, On ground = On.Any)
    {
        string key = (int)mood + "." + look + Bond.Wear + (int)ground; DrawingImage img; if (cache.TryGetValue(key, out img)) return img;
        var all = new DrawingGroup(); using (var g = all.Open()) Draw(g, Of(mood, look), mood, .55, ground); all.Freeze(); img = new DrawingImage(all); img.Freeze(); cache[key] = img; return img;
    }

    static Geometry Freeze(StreamGeometry g) { g.Freeze(); return g; }
    static Pen Line_(Color c, double w, byte a = 255) { var p = new Pen(Mat.S(Color.FromArgb(a, c.R, c.G, c.B)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static Geometry Lid(double x, double y, double bend) { var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(x - 5.2, y - bend * .32), false, false); c.QuadraticBezierTo(new Point(x, y + bend), new Point(x + 5.2, y - bend * .32), true, true); } return Freeze(s); }

    // ---- a dog, seen from the front: ears that hang, a long snout with a big nose, a tongue, a red collar ----
    static readonly Color fur = C(0xE0A05A), dark = C(0x4A3226), edge = C(0x2B1A12); static Brush G2(Color a, Color b, double way) { var g = new LinearGradientBrush(a, b, way); g.Freeze(); return g; }
    static readonly Brush furB = G2(C(0xF0B870), C(0xCC8A45), 90), darkB = G2(C(0x5E4232), C(0x38241A), 90), creamB = G2(C(0xFFF3DF), C(0xEBCFA6), 90), eyeB = G2(C(0x2A160C), C(0x6B3E1E), 90), noseB = G2(C(0x4A3A36), C(0x140C0A), 90), tongueB = G2(C(0xFF6E88), C(0xFF9FB0), 90), redB = G2(C(0xF2473F), C(0xB1202A), 90);
    static readonly Geometry head = Geometry.Parse("M40 7 C54 7 63.5 16 64.5 29 C65.2 38 62 46 56 52 C51 57 46 60 40 60 C34 60 29 57 24 52 C18 46 14.8 38 15.5 29 C16.5 16 26 7 40 7 Z"), mask = Geometry.Parse("M40 7 C54 7 63.5 16 64.5 29 C64.7 33 64.2 36 63.4 39 C61 31 56 26 50.6 25.6 C46.6 25.4 44 23 43 16 L40 11 L37 16 C36 23 33.4 25.4 29.4 25.6 C24 26 19 31 16.6 39 C15.8 36 15.3 33 15.5 29 C16.5 16 26 7 40 7 Z"), blaze = Geometry.Parse("M40 13 C42.4 20 43 28 45.6 36 H34.4 C37 28 37.6 20 40 13 Z"),
        ear = Geometry.Parse("M27 11 C17 5.6 8 11 4.6 23 C1.6 34 2.6 46 8.4 49.6 C14.6 53 20.6 45 23.4 36 C25 30.6 28.4 26 30.6 20 Z"), earIn = Geometry.Parse("M23 15.6 C15.6 12.4 10.4 17.4 8 26 C5.8 34.4 6.4 42 9.8 44.4 C13.6 46.4 18 40 20 33 Z"), muzzle = Geometry.Parse("M40 32.6 C45 32.6 47.6 36 50.4 40 C54.6 43.4 55.4 49.6 51 53.4 C48 56 43.6 56.4 40 54 C36.4 56.4 32 56 29 53.4 C24.6 49.6 25.4 43.4 29.6 40 C32.4 36 35 32.6 40 32.6 Z"), nose = Geometry.Parse("M40 34 C44.6 34 47.8 35.6 47.4 38.6 C47 41.6 43.4 44.4 40 44.4 C36.6 44.4 33 41.6 32.6 38.6 C32.2 35.6 35.4 34 40 34 Z"), lips = Geometry.Parse("M40 44.4 V48.4 M31 48.2 C33.4 52.2 38 52 40 48.4 C42 52 46.6 52.2 49 48.2"), collar = Geometry.Parse("M21.6 55 C28 64.4 52 64.4 58.4 55");
    static double Pulse(double t, double at, double len) { double u = (t - at) / len; return u <= 0 || u >= 1 ? 0 : Math.Sin(u * Math.PI); }

    // t: seconds since the mood began, or .55 for a still picture. alive: how much she moves by herself, 0 to 1
    public static void Draw(DrawingContext g, Pose p, Mood m, double t, On ground, double alive = 0)
    {
        bool pale = ground == On.Pale; double a = alive, beat = t * 7.4, pant = .5 + .5 * Math.Sin(t * 15), hop = 0, sway = 0, breath = Math.Sin(t * 2.1), lift = 0, flap = 0, lick = 0, jaw = p.Jaw, toss = 0;
        switch (m)
        {
            case Mood.Happy: case Mood.Love: hop = 3.4 * Math.Abs(Math.Sin(beat)) * a; sway = 6.5 * Math.Sin(beat) * a; flap = 15 * Math.Cos(beat * 2 - .9) * a; break;   // she dances; the ears come after
            case Mood.Treat: { double u = t % 1.7 / 1.7; toss = u; hop = 5 * Pulse(u, .05, .3) * a - 1.6 * Pulse(u, .84, .16) * a; jaw = a > 0 ? .3 + 1.2 * Pulse(u, .62, .36) * a + (1 - a) * jaw : jaw; flap = 22 * Math.Sin(u * 12.6 - .6) * a; break; }
            case Mood.Surprised: { double d = Math.Exp(-t * 2.6); hop = 13 * Math.Abs(Math.Sin(t * 8)) * d * a; flap = 30 * Math.Cos(t * 16) * d * a; break; }
            case Mood.Charge: hop = .7 * Math.Sin(t * 31) * a; flap = 16 + 7 * Math.Sin(t * 27) * a; break;   // the current runs through her
            case Mood.Tilt: sway = -16 * a * (.5 - .5 * Math.Cos(Math.Min(1, Math.Max(0, t % 3.4 - 1.5) * 3.4) * Math.PI)) * (t % 3.4 > 3.1 ? (3.4 - t % 3.4) / .3 : 1); flap = 9 * Pulse(t % 3.4, 1.5, .5) * a; break;   // to the other side, as if she didn't understand
            case Mood.Yawn: { double u = Pulse(t % 3.6, .3, 2.2); jaw = a > 0 ? jaw * (1 - a) + 2.3 * u * a : jaw; lift = -14 * u * a; sway = -4 * u * a; break; }
            case Mood.Stargaze: flap = 5 * Math.Sin(t * 1.9) * a; sway = 2.4 * Math.Sin(t * .9) * a; break;
            case Mood.Sleep: break;
            default: { double c = t % 5; sway = 2.2 * Math.Sin(t * 1.6) * a; flap = 24 * (Pulse(c, 1.2, .16) - .6 * Pulse(c, 1.36, .14)) * a; lick = Pulse(c, 3.1, .75) * a; break; }   // an ear twitches at a sound, and she licks her nose
        }
        bool open = jaw > .08 || m == Mood.Idle || m == Mood.Blink || m == Mood.Happy || m == Mood.Charge; double tongue = m == Mood.Sleep || m == Mood.Tilt || m == Mood.Stargaze ? 0 : m == Mood.Surprised || m == Mood.Yawn ? .25 : .8 + (.45 * pant - .1) * a;
        var frame = new Rect(0, 0, 80, 66); g.DrawRectangle(Brushes.Transparent, null, frame); g.PushClip(new RectangleGeometry(frame)); double bs = 1 + (m == Mood.Sleep ? .028 : .010) * breath * a; g.PushTransform(new MatrixTransform(.8 * (2 - bs), 0, 0, .8 * bs, 40 * (1 - .8 * (2 - bs)), 65.4 - 68.6 * .8 * bs - hop * .8 + (m == Mood.Sleep ? 3 : 0))); g.PushTransform(new RotateTransform(p.Tilt + sway, 40, 60));
        // a soft light in the colour of her mood behind her, and a thin light edge: dark ears are seen on black too
        var rim = Line_(pale ? edge : Between(p.Line, p.Glow, .25), pale ? 2.2 : 3.4, 255); var lp = p.X * .8; Action<bool, Action> side = (r, draw) => { double drop = r ? p.DropR : p.DropL, flop = r ? p.FlopR : p.FlopL, ang = 62 * Math.Max(0, -drop) - 5 * Math.Max(0, drop) + 34 * flop + lift + (r && m == Mood.Idle ? .25 : 1) * flap; if (r) g.PushTransform(new MatrixTransform(-1, 0, 0, 1, 80, 0)); ang = Math.Max(-30, Math.Min(46, ang)); g.PushTransform(new TranslateTransform(-1.8, 0)); g.PushTransform(new RotateTransform(ang, 25, 15)); g.PushTransform(new ScaleTransform(1, 1 - .2 * Math.Max(0, ang) / 46, 25, 12)); draw(); g.Pop(); g.Pop(); g.Pop(); if (r) g.Pop(); };
        if (!pale) { var g1 = Line_(p.Glow, 13, 26); var g2 = Line_(p.Glow, 7.5, 60); foreach (var q in new[] { g1, g2 }) { g.DrawGeometry(null, q, head); side(false, () => g.DrawGeometry(null, q, ear)); side(true, () => g.DrawGeometry(null, q, ear)); } } g.DrawGeometry(null, rim, head); g.DrawGeometry(null, rim, collar); side(false, () => g.DrawGeometry(null, rim, ear)); side(true, () => g.DrawGeometry(null, rim, ear));
        g.DrawGeometry(null, Line_(C(0x7E121A), 7.4), collar); g.DrawGeometry(null, new Pen(redB, 5.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, collar); g.DrawGeometry(furB, null, head); g.DrawGeometry(darkB, null, mask); g.DrawGeometry(creamB, null, blaze);
        foreach (double s in new[] { -1.0, 1 }) g.DrawEllipse(creamB, null, new Point(40 + s * 10.6 + lp * .6, 24.4 + p.Y * .6), 3, 2);   // the light dots over her eyes
        var thin = Line_(edge, 1.3); foreach (bool r in new[] { false, true }) side(r, () => { g.DrawGeometry(darkB, thin, ear); g.DrawGeometry(Mat.S(C(0x74533F)), null, earIn); });
        double ey = 31.4 + p.Y, lid = Math.Max(0, Math.Min(1.15, p.Lids)); foreach (double s in new[] { -1.0, 1 })
        {
            double x = 40 + s * 11.4 + lp; if (lid < .22) { g.DrawGeometry(null, Line_(edge, 2.6), Lid(x, ey + 1, 3.6 - 9.6 * p.Smile)); continue; } double rx = 5.1 * p.Big, ry = 5.6 * p.Big * Math.Min(1.1, lid); g.DrawEllipse(Mat.S(Color.FromArgb(120, 0xFF, 0xE6, 0xC2)), null, new Point(x, ey), rx + 1.2, ry + 1.2); g.DrawEllipse(eyeB, Line_(edge, 1), new Point(x, ey), rx, ry); double hx = x + p.X * .5 - 1.3, hy = ey - ry * .36; g.DrawEllipse(Brushes.White, null, new Point(hx, hy), rx * .36, ry * .34); g.DrawEllipse(UI.B(0xAAFFFFFF), null, new Point(hx + rx * .8, hy + ry * .85), rx * .17, ry * .17);
        }
        g.PushTransform(new TranslateTransform(lp * 1.4, p.Y * .5));
        if (jaw > .08 || open) { double jw = 6.2 + 1.2 * Math.Min(2, jaw), jh = 2.4 + 5.4 * jaw; g.DrawGeometry(creamB, thin, Geometry.Parse("M" + F(40 - jw - 2) + " 49 Q40 " + F(57 + jh * 1.7) + " " + F(40 + jw + 2) + " 49 Z")); g.DrawGeometry(Mat.S(C(0x5A1620)), null, Geometry.Parse("M" + F(40 - jw) + " 49 Q40 " + F(52 + jh * 1.8) + " " + F(40 + jw) + " 49 Z")); }
        if (tongue > 0) { double l = 51 + (9 + 3 * Math.Min(1.4, jaw)) * tongue; g.DrawGeometry(tongueB, Line_(C(0xB83A54), .9), Geometry.Parse("M35.6 48.6 L35.8 " + F(l - 2.6) + " C36 " + F(l + 2.2) + " 44 " + F(l + 2.2) + " 44.2 " + F(l - 2.6) + " L44.4 48.6 Z")); g.DrawLine(Line_(C(0xD9506A), .9), new Point(40, 49), new Point(40, l - 2.4)); }
        g.DrawGeometry(creamB, null, muzzle); g.DrawGeometry(null, Line_(edge, 1.7), lips); foreach (double s in new[] { -1.0, 1 }) { g.DrawEllipse(Mat.S(C(0xA98256)), null, new Point(40 + s * 7.6, 46), .8, .8); g.DrawEllipse(Mat.S(C(0xA98256)), null, new Point(40 + s * 10.4, 48.2), .7, .7); }
        g.DrawGeometry(noseB, null, nose); g.DrawEllipse(UI.B(0xB8FFFFFF), null, new Point(37.4, 36.8), 2.5, 1.2); if (lick > .02) g.DrawGeometry(tongueB, Line_(C(0xB83A54), .9), Geometry.Parse("M36 48.8 C35 " + F(48 - 9 * lick) + " 36.4 " + F(47 - 14 * lick) + " 40.6 " + F(47 - 14.6 * lick) + " C45 " + F(47 - 13 * lick) + " 45 " + F(48 - 8 * lick) + " 44 48.8 Z")); g.Pop();
        g.DrawEllipse(redB, null, new Point(40, 62.4), 0, 0); g.PushTransform(new RotateTransform(-sway * 2.2, 40, 60)); g.DrawEllipse(Mat.S(C(0xFFD25E)), Line_(C(0x9A6410), 1), new Point(40, 64.6), 3.8, 3.8); g.Pop();
        g.Pop(); g.Pop(); string wear = Bond.Wear; if (wear.Length > 0) { var d = new DrawingGroup(); Dress(d, wear); g.PushTransform(new TranslateTransform(0, -hop * .86)); g.PushTransform(new RotateTransform(p.Tilt + sway, 40, 61)); g.DrawDrawing(d); g.Pop(); g.Pop(); } Floats(g, m, t, pale, a, toss); g.Pop();
    }
    static Color Between(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    static Color Dark(Color glow) { return Between(glow, Color.FromRgb(18, 24, 40), .62); }
    static double Fade(double u) { return Math.Max(0, Math.Min(1, Math.Min(u / .18, (1 - u) / .3))); }

    // hearts, Zs, a bolt, sparks, stars: what is in the air around her
    static void Floats(DrawingContext g, Mood m, double t, bool pale, double alive, double toss)
    {
        double all = Round_(m); if (m == Mood.Treat)
        {
            // the bone flies up, turns over, and she catches it
            double u = toss, y = alive > 0 ? 34 - 118 * u * (1 - u) * alive : 9, turn = alive > 0 ? 540 * u * alive : 0; if (alive > 0 && u > .93) return; g.PushTransform(new TranslateTransform(40, Math.Max(5, y))); g.PushTransform(new RotateTransform(turn - 28)); foreach (bool under in new[] { true, false }) { double o = under ? 1.2 : 0; var ink = Mat.S(C(under ? 0x6B4E2Cu : 0xFFF6E2u)); g.DrawRoundedRectangle(ink, null, new Rect(-8 - o, -2 - o, 16 + 2 * o, 4 + 2 * o), 1, 1); foreach (int e in new[] { 0, 1, 2, 3 }) g.DrawEllipse(ink, null, new Point(e < 2 ? -8.6 : 8.6, e % 2 == 0 ? -2.5 : 2.5), 3 + o, 3 + o); } g.Pop(); g.Pop(); return; } if (all == 0) return; t = t % all / all;
        Action<Geometry, Color, double> lit = (s, c, a) => { if (a <= 0) return; g.PushOpacity(Math.Min(1, a)); if (!pale) { g.DrawGeometry(null, Line_(c, 5, 40), s); g.DrawGeometry(null, Line_(c, 2.2, 80), s); } g.DrawGeometry(Mat.S(pale ? Between(c, Colors.Black, .3) : c), null, s); g.Pop(); };
        if (m == Mood.Love) for (int i = 0; i < 2; i++) { double u = (t + i * .5) % 1, k = .75 + .75 * u; lit(Geometry.Parse(Heart(35.5 + i * 9 + 2.2 * Math.Sin(u * 5 + i * 2), 23 - 15 * u, k * .95)), i == 0 ? C(0xFF4F78) : C(0xFF8FAE), Fade(u)); }
        else if (m == Mood.Sleep) for (int i = 0; i < 2; i++) { double u = (t + i * .5) % 1, k = 1.8 + 2.8 * u, x = 48 + 23 * u + 1.2 * Math.Sin(u * 6), y = 24 - 19 * u; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(x - k * .7, y - k), false, false); c.LineTo(new Point(x + k * .7, y - k), true, true); c.LineTo(new Point(x - k * .7, y + k), true, true); c.LineTo(new Point(x + k * .7, y + k), true, true); } s.Freeze(); g.PushOpacity(Fade(u)); if (!pale) g.DrawGeometry(null, Line_(C(0x2E8BFF), 4.4, 70), s); g.DrawGeometry(null, Line_(C(pale ? 0x2459A8u : 0x7DBBFF), 1.5), s); g.Pop(); }
        else if (m == Mood.Surprised) { double a = t < .08 || t > .16 && t < .24 ? .35 : 1; g.PushTransform(new ScaleTransform(1 + .1 * Math.Sin(t * 12), 1 + .1 * Math.Sin(t * 12), 40, 15)); lit(Geometry.Parse("M42.6 5 L35.6 15.4 H39.6 L37.6 24 L45 12.6 H40.8 Z"), C(0xFFD84A), a); g.Pop(); }
        else if (m == Mood.Charge) { double[][] at = { new[] { 40, 14, -60.0 }, new[] { 5.5, 40, 50.0 }, new[] { 74.5, 33, -45.0 }, new[] { 52, 6, -75.0 }, new[] { 4, 20, 20.0 } }; for (int i = 0; i < at.Length; i++) { double u = (t + i * .37) % 1, w = at[i][2] * Math.PI / 180, r = 1.6 + 2.2 * u; g.PushOpacity(Fade(u)); g.DrawLine(Line_(C(pale ? 0x1A7F3Cu : 0x5BF08A), 1.5), new Point(at[i][0] - Math.Cos(w) * r, at[i][1] - Math.Sin(w) * r - 3 * u), new Point(at[i][0] + Math.Cos(w) * r, at[i][1] + Math.Sin(w) * r - 3 * u)); g.Pop(); } }
        else if (m == Mood.Stargaze) { double[][] at = { new[] { 40, 14, 1.0 }, new[] { 52, 7, .6 }, new[] { 30, 8, .5 } }; for (int i = 0; i < at.Length; i++) lit(Geometry.Parse(Star(at[i][0], at[i][1], at[i][2] * (.75 + .35 * Math.Sin((t + i * .33) * 6.283)))), C(0xFFE9A8), .55 + .45 * Math.Sin((t + i * .33) * 6.283)); }
    }
    static string F(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    static string Heart(double x, double y, double k) { return "M" + F(x) + " " + F(y + 3 * k) + " C" + F(x - 6 * k) + " " + F(y - 2 * k) + " " + F(x - 2 * k) + " " + F(y - 6 * k) + " " + F(x) + " " + F(y - 2.5 * k) + " C" + F(x + 2 * k) + " " + F(y - 6 * k) + " " + F(x + 6 * k) + " " + F(y - 2 * k) + " " + F(x) + " " + F(y + 3 * k) + " Z"; }
    static string Star(double x, double y, double k) { return "M" + F(x) + " " + F(y - 4 * k) + " Q" + F(x) + " " + F(y) + " " + F(x + 4 * k) + " " + F(y) + " Q" + F(x) + " " + F(y) + " " + F(x) + " " + F(y + 4 * k) + " Q" + F(x) + " " + F(y) + " " + F(x - 4 * k) + " " + F(y) + " Q" + F(x) + " " + F(y) + " " + F(x) + " " + F(y - 4 * k) + " Z"; }

    // for what she wears, and the living head in the breaks
    static Brush B(uint c) { return UI.B(c); }
    static void P(DrawingGroup g, string data, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, Geometry.Parse(data))); }
    static void S(DrawingGroup g, string data, uint stroke, double w) { var p = new Pen(B(stroke), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); g.Children.Add(new GeometryDrawing(null, p, Geometry.Parse(data))); }
    static void E(DrawingGroup g, double cx, double cy, double rx, double ry, uint fill) { g.Children.Add(new GeometryDrawing(B(fill), null, new EllipseGeometry(new Point(cx, cy), rx, ry))); }
}

// Her in the notch: she moves from one mood to the next, and lives for the first seconds of a mood. Then nothing runs until something changes.
class Pup : FrameworkElement
{
    const double Plays = 9; double[] now, speed, goal; Mood mood; Mascot.On ground; double t = .55, left; readonly SpringRun run; readonly DispatcherTimer slow = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    public Pup() { IsHitTestVisible = false; run = new SpringRun(Move); slow.Tick += (s, e) => { double dt = slow.Interval.TotalSeconds; t += dt; left -= dt; double all = Mascot.Round_(mood); if (left <= 0 && (all == 0 || Math.Abs(t % all - .55) < .04) || left < -5 || !IsVisible) { slow.Stop(); left = 0; t = .55; } InvalidateVisual(); }; IsVisibleChanged += (s, e) => { if (!IsVisible) slow.Stop(); }; Unloaded += (s, e) => slow.Stop(); }
    public void Show(Mood m, int look, Mascot.On on)
    {
        goal = Mascot.Of(m, look).Numbers(); ground = on; if (now == null || !Motions.Any) { now = (double[])goal.Clone(); speed = new double[goal.Length]; } if (m != mood || t == 0) { bool blink = t > 0 && (m == Mood.Blink || mood == Mood.Blink && m == Mood.Idle); mood = m; if (!blink) { t = 0; left = Plays; } }   // a blink is no new mood slow.Stop(); if (left > 0 && Motions.Full) { slow.Interval = TimeSpan.FromMilliseconds(LightMode.Saving ? 66 : 33); slow.Start(); } else { t = .55; left = 0; } InvalidateVisual(); run.Go();
    }
    // the lids are quick, colours don't swing, all the rest may go a little too far and come back
    internal static bool Step(double[] now, double[] speed, double[] goal, double dt) { bool more = false; for (int i = 0; i < now.Length; i++) { double hard = i == 4 ? 900 : i >= 12 ? 90 : 210, brake = i == 4 ? 60 : i >= 12 ? 19 : Motions.Brake(210, 14); for (int n = 0; n < 4; n++) { speed[i] += ((goal[i] - now[i]) * hard - speed[i] * brake) * dt / 4; now[i] += speed[i] * dt / 4; } double near = i >= 12 ? .8 : .004; if (Math.Abs(goal[i] - now[i]) > near || Math.Abs(speed[i]) > near * 12) more = true; else { now[i] = goal[i]; speed[i] = 0; } } return more; }
    bool Move(double dt) { bool more = Step(now, speed, goal, Math.Min(.034, dt)); InvalidateVisual(); return more && IsVisible; }
    protected override void OnRender(DrawingContext g) { if (now == null) return; double k = Math.Min(ActualWidth / 80, ActualHeight / 66); g.PushTransform(new MatrixTransform(k, 0, 0, k, (ActualWidth - 80 * k) / 2, (ActualHeight - 66 * k) / 2)); Mascot.Draw(g, Mascot.Pose.From(now), mood, t, ground, slow.IsEnabled ? Math.Min(1, Math.Max(0, left)) * Math.Min(1, t * 3) : 0); g.Pop(); }
}
static partial class Mascot
{
    // for a picture: every mood still and at four moments, on black and on white
    internal class Film : FrameworkElement
    {
        public Film() { Width = 1210; Height = 11 * 92; }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawRectangle(Mat.S(C(0x0A0A0C)), null, new Rect(0, 0, 1210, 1012)); g.DrawRectangle(Mat.S(C(0xF2F2F5)), null, new Rect(1000, 0, 110, 1012)); int r = 0; foreach (Mood m in Enum.GetValues(typeof(Mood)))
            {
                for (int i = 0; i < 11; i++) { double k = i == 10 ? .45 : 1.3; g.PushTransform(new MatrixTransform(k, 0, 0, k, 4 + i * 100 + (i == 10 ? 130 : 0), 3 + r * 92)); bool still = i == 0 || i > 8; Draw(g, Of(m, i == 0 ? -2 : 0), m, still ? .55 : .12 + .21 * i + (i > 5 ? 1.4 : 0), i == 9 ? On.Pale : i == 10 ? On.Black : On.Any, still ? 0 : 1); g.Pop(); } r++;
            }
        }
    }
}
