using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// A rosary to pray along with: one click a bead. The light goes from bead to bead, what is prayed stays gold, and it remembers the place until midnight.
class RosaryPanel : DropPanel
{
    // 0 the cross, 1 Our Father, 2 to 4 Hail Mary, then five times one Our Father and ten Hail Marys, 60 the end
    internal const int Last = 60;
    internal static int Decade(int at) { return at < 5 || at >= Last ? -1 : (at - 5) / 11; }
    internal static string Prayer(int at) { return at == 0 ? "The Apostles' Creed" : at >= Last ? "Hail, Holy Queen" : at == 1 || at > 4 && (at - 5) % 11 == 0 ? "Our Father" : "Hail Mary"; }
    internal static int Of(DateTime d) { switch (d.DayOfWeek) { case DayOfWeek.Monday: case DayOfWeek.Saturday: return 0; case DayOfWeek.Tuesday: case DayOfWeek.Friday: return 1; case DayOfWeek.Thursday: return 3; default: return 2; } }
    static readonly string[] sets = { "Joyful", "Sorrowful", "Glorious", "Luminous" };
    internal static readonly string[][] Mysteries = { new[] { "The Annunciation", "The Visitation", "The Nativity", "The Presentation", "The Finding in the Temple" }, new[] { "The Agony in the Garden", "The Scourging at the Pillar", "The Crowning with Thorns", "The Carrying of the Cross", "The Crucifixion" }, new[] { "The Resurrection", "The Ascension", "The Coming of the Holy Spirit", "The Assumption", "The Crowning of Mary" }, new[] { "The Baptism in the Jordan", "The Wedding at Cana", "The Proclamation of the Kingdom", "The Transfiguration", "The Institution of the Eucharist" } };
    const string Creed = "I believe in God, the Father almighty, Creator of heaven and earth, and in Jesus Christ, his only Son, our Lord, who was conceived by the Holy Spirit, born of the Virgin Mary, suffered under Pontius Pilate, was crucified, died and was buried; he descended into hell; on the third day he rose again from the dead; he ascended into heaven, and is seated at the right hand of God the Father almighty; from there he will come to judge the living and the dead. I believe in the Holy Spirit, the holy catholic Church, the communion of saints, the forgiveness of sins, the resurrection of the body, and life everlasting. Amen.",
        Father = "Our Father, who art in heaven, hallowed be thy name; thy kingdom come, thy will be done on earth as it is in heaven. Give us this day our daily bread, and forgive us our trespasses, as we forgive those who trespass against us; and lead us not into temptation, but deliver us from evil. Amen.",
        Mary = "Hail Mary, full of grace, the Lord is with thee. Blessed art thou among women, and blessed is the fruit of thy womb, Jesus. Holy Mary, Mother of God, pray for us sinners, now and at the hour of our death. Amen.",
        Glory = "Glory be to the Father, and to the Son, and to the Holy Spirit, as it was in the beginning, is now, and ever shall be, world without end. Amen.",
        Queen = "Hail, holy Queen, Mother of mercy, our life, our sweetness and our hope. To thee do we cry, poor banished children of Eve; to thee do we send up our sighs, mourning and weeping in this valley of tears. Turn then, most gracious advocate, thine eyes of mercy toward us, and after this our exile show unto us the blessed fruit of thy womb, Jesus. O clement, O loving, O sweet Virgin Mary.";
    internal static string Words(int at) { string p = Prayer(at); return p == "Our Father" ? (at > 1 ? Glory + "\n\n" : "") + Father : p == "Hail Mary" ? Mary : at == 0 ? Creed : Glory + "\n\n" + Queen; }

    readonly Beads beads = new Beads(); readonly TextBlock head = UI.Text("", 12.5, UI.Accent, FontWeights.SemiBold), name = UI.Text("", 19, UI.White, FontWeights.SemiBold), says = UI.Text("", 13, UI.White, FontWeights.Normal), hint = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); readonly int set = Of(DateTime.Now); readonly string day = DateTime.Now.ToString("yyyyMMdd"); int at, opened;
    public RosaryPanel() : base(700)
    {
        Title = "Rosary"; Body.Children.Add(Kit.Title("Rosary")); var row = new DockPanel(); DockPanel.SetDock(beads, Dock.Left); row.Children.Add(beads); var side = new StackPanel { Margin = new Thickness(22, 14, 6, 0) }; foreach (var b in new[] { head, name, says, hint }) { b.TextWrapping = TextWrapping.Wrap; b.TextTrimming = TextTrimming.None; side.Children.Add(b); } name.Margin = new Thickness(0, 4, 0, 10); says.LineHeight = 20; hint.Margin = new Thickness(0, 14, 0, 0); row.Children.Add(side); Body.Children.Add(row);
        var kept = Settings.Get("rosary.at", "").Split(' '); int k; if (kept.Length == 2 && kept[0] == day && int.TryParse(kept[1], out k) && k > 0 && k < Last) at = k; opened = at; Focusable = true; Loaded += (s, e) => Focus(); Closed += (s, e) => { if (at != opened) Settings.Set("rosary.at", day + " " + at); };
        PreviewKeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Right || e.Key == Key.Down) { e.Handled = true; Go(1); } else if (e.Key == Key.Left || e.Key == Key.Up || e.Key == Key.Back) { e.Handled = true; Go(-1); } }; beads.MouseLeftButtonDown += (s, e) => Go(1); beads.MouseRightButtonUp += (s, e) => { e.Handled = true; Go(-1); }; Tell(); beads.Jump(at);
    }
    internal void Go(int by) { at = at == Last && by > 0 ? 0 : Math.Max(0, Math.Min(Last, at + by)); Tell(); beads.To(at); }
    internal void Still() { beads.Jump(at); opened = at; }   // for a picture
    void Tell()
    {
        int d = Decade(at), n = d < 0 ? at - 1 : (at - 5) % 11; bool mary = Prayer(at) == "Hail Mary"; head.Text = d >= 0 ? sets[set] + " mystery " + (d + 1) + ": " + Mysteries[set][d] : at == 0 ? "Today: the " + sets[set] + " Mysteries" : at == Last ? "The five mysteries are prayed" : "For faith, hope and charity";
        name.Text = Prayer(at) + (mary ? ", " + n + " of " + (d < 0 ? 3 : 10) : ""); says.Text = Words(at); hint.Text = at == Last ? "Click to begin again." : at == 0 ? "Click or space for the next bead. Right-click or the left arrow goes back." : "";
    }

    internal class Beads : FrameworkElement
    {
        int to; double at, v, t; readonly SpringRun run; static readonly Brush gold = Ball(0xFFF6D0, 0xE0A23A, 0x8A5515), pearl = Ball(0x8C9BB8, 0x46536E, 0x232B3D); static readonly Pen cord = new Pen(UI.B(0x55C9B98F), 1.3);
        static Color C(int c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static Brush Ball(int a, int b, int c) { var r = new RadialGradientBrush { GradientOrigin = new Point(.34, .28), Center = new Point(.45, .42), RadiusX = .62, RadiusY = .62 }; r.GradientStops.Add(new GradientStop(C(a), 0)); r.GradientStops.Add(new GradientStop(C(b), .5)); r.GradientStops.Add(new GradientStop(C(c), 1)); r.Freeze(); return r; }
        public Beads() { Width = 330; Height = 402; Cursor = Cursors.Hand; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); }
        public void Jump(int n) { to = n; at = n; v = 0; InvalidateVisual(); } public void To(int n) { if (n == 0 || !Motions.Any) { Jump(n); return; } to = n; run.Go(); }
        bool Step(double dt) { t += dt; Notch.Step(ref at, ref v, to, dt, 130, 17); bool rest = Math.Abs(to - at) < .004 && Math.Abs(v) < .02; if (rest) { at = to; v = 0; } InvalidateVisual(); return !rest; }
        // the cross hangs from the medal at the bottom of the ring; the beads go round from there and come back to it
        internal static Point Place(double n)
        {
            if (n < 5) { double[] y = { 372, 342, 324, 311, 298, 277 }; int i = (int)Math.Max(0, n); return new Point(165, y[i] + (y[i + 1] - y[i]) * (Math.Max(0, n) - i)); } double q = Math.PI / 2 + (n - 5) / 55 * 2 * Math.PI; return new Point(165 + 134 * Math.Cos(q), 143 + 134 * Math.Sin(q));
        }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(34, 0xFF, 0xD0, 0x70), Color.FromArgb(0, 0xFF, 0xD0, 0x70)), null, new Point(165, 143), 130, 130); g.DrawEllipse(null, cord, new Point(165, 143), 134, 134); g.DrawLine(cord, Place(5), new Point(165, 360));
            for (int i = 1; i < Last; i++) { var p = Place(i); bool big = Prayer(i) == "Our Father"; double r = i == 5 ? 9.5 : big ? 7.2 : 5, near = Math.Max(0, 1 - Math.Abs(i - at)); g.DrawEllipse(i <= at + .5 ? gold : pearl, null, p, r + near * 2, r + near * 2); }
            Cross(g, gold); var here = at >= Last - .001 ? new Point(165, 143) : Place(at); double glow = at >= Last - 1 ? 26 + 100 * Math.Max(0, at - (Last - 1)) : 26; g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 0xFF, 0xE2, 0x9A), Color.FromArgb(0, 0xFF, 0xC8, 0x5A)), null, here, glow, glow);
            int d = Decade(to); string s = d >= 0 ? new[] { "I", "II", "III", "IV", "V" }[d] : to >= Last ? "Amen" : ""; if (s.Length > 0) { var f = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Georgia"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 54, gold); f.TextAlignment = TextAlignment.Center; g.DrawText(f, new Point(165, 143 - f.Height / 2)); }
        }
        static void Cross(DrawingContext g, Brush b) { g.DrawRoundedRectangle(b, null, new Rect(162, 356, 6, 42), 2.4, 2.4); g.DrawRoundedRectangle(b, null, new Rect(150, 367, 30, 6), 2.4, 2.4); }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(rosary|pray( the)? rosary|holy rosary)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F4FF, Text = "Pray the rosary", Kind = "Bead by bead, with today's mysteries", Act = () => App.Open(new RosaryPanel()) }; }
}
