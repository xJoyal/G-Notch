using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// One of your notes on a sheet in an old typewriter, over the whole screen. The letters always land in the same place and the paper moves under them, in the light you choose. It is a normal note, saved as you type.
class Typewriter : Big
{
    class Light { public string Name; public Color Room, Paper, Ink, Lamp; public double Glow, Dark, Reach; }
    static Color C(uint c) { return Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static readonly Light[] lights = {
        new Light { Name = "Lamp", Room = C(0xFF17130F), Paper = C(0xFFEFE8DA), Ink = C(0xFF2A2420), Lamp = C(0xFFFFB050), Glow = .62, Dark = .30, Reach = 520 }, new Light { Name = "Moonlight", Room = C(0xFF0A1B3C), Paper = C(0xFFC6DBFF), Ink = C(0xFF1B2A4A), Lamp = C(0xFFD6E6FF), Glow = .30, Dark = .30, Reach = 640 },
        new Light { Name = "Candle", Room = C(0xFF120905), Paper = C(0xFFF0D9B4), Ink = C(0xFF3A2416), Lamp = C(0xFFFF8C2E), Glow = .72, Dark = .80, Reach = 400 }, new Light { Name = "Night", Room = C(0xFF05060A), Paper = C(0xFFA8C4F4), Ink = C(0xFF10203C), Lamp = C(0xFF9FC2FF), Glow = .35, Dark = .975, Reach = 170 } };
    public static string[] Lights { get { return lights.Select(l => l.Name).ToArray(); } }
    const double W = 1536, H = 864, SX = 768, SY = 520, Text_ = 790, Pad = 74, Tall = 27; readonly Notes.Note note; readonly TextBox box; readonly Border sheet; readonly TranslateTransform move = new TranslateTransform(); readonly Carriage carriage = new Carriage(); readonly Machine keys = new Machine(); readonly Image veil = new Image { Width = W, Height = H, Stretch = Stretch.Fill, IsHitTestVisible = false }; readonly WriteableBitmap dark = new WriteableBitmap(128, 72, 96, 96, PixelFormats.Bgra32, null); readonly int[] px = new int[128 * 72];
    readonly System.Windows.Shapes.Rectangle glow = new System.Windows.Shapes.Rectangle { Width = W, Height = H, IsHitTestVisible = false }; readonly Grid back = new Grid(); readonly System.Windows.Shapes.Rectangle old = new System.Windows.Shapes.Rectangle { VerticalAlignment = VerticalAlignment.Top, Height = 0, Margin = new Thickness(-4, 0, -4, 0), IsHitTestVisible = false };   // paper over what is written, so that only the line at the hammer is black
     readonly StackPanel moods = new StackPanel { Orientation = Orientation.Horizontal }; readonly TextBlock count = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold }; readonly Grid bar = new Grid { Margin = new Thickness(40, 30, 40, 0), VerticalAlignment = VerticalAlignment.Top }; readonly DispatcherTimer flicker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
    int light; double x, y, vx, vy, toX, toY, t, lineAt = -1, flame = 1, torch, torchTo; Point hand; bool placed; DateTime touched = DateTime.Now; readonly SpringRun run;

    public static void Start(Notes.Note n) { Notes.Shown = n; App.Open(new Typewriter(n)); }
    public static void Fresh() { Notes.Look(); Start(Notes.New()); }
    public Typewriter(Notes.Note n) : base("Typewriter")
    {
        note = n; var set = new Canvas { Width = W, Height = H, ClipToBounds = true }; back.Width = W; back.Height = H; set.Children.Add(back);
        box = new TextBox { Text = Notes.Show(n.Text), Width = Text_, FontFamily = new FontFamily("Courier New"), FontSize = 21, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0), FocusVisualStyle = null, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, UndoLimit = 400, ContextMenu = null, IsReadOnly = n.Busy };
        TextBlock.SetLineHeight(box, Tall); TextBlock.SetLineStackingStrategy(box, LineStackingStrategy.BlockLineHeight); System.Windows.Automation.AutomationProperties.SetName(box, "Your note on the typewriter"); SpellCheck.SetIsEnabled(box, false);
        var page = new Grid(); page.Children.Add(box); page.Children.Add(old); sheet = new Border { Child = page, Padding = new Thickness(Pad, 76, Pad, 560), CornerRadius = new CornerRadius(5, 5, 0, 0), RenderTransform = move }; set.Children.Add(new Canvas { Width = W, Height = H, Clip = new RectangleGeometry(new Rect(0, 0, W, SY + 26)), Children = { sheet } }); set.Children.Add(carriage); set.Children.Add(glow); set.Children.Add(veil); set.Children.Add(keys); veil.Source = dark; RenderOptions.SetBitmapScalingMode(veil, BitmapScalingMode.Linear); Room.Children.Add(new Viewbox { Child = set, Stretch = Stretch.UniformToFill }); Room.Children.Add(bar);
        foreach (string s in Lights) { int i = moods.Children.Count; moods.Children.Add(Kit.Pill(s, () => { Settings.Set("typewriter.light", i); light = i; Dress(); box.Focus(); })); } moods.HorizontalAlignment = HorizontalAlignment.Left; bar.Children.Add(moods); count.HorizontalAlignment = HorizontalAlignment.Right; count.Margin = new Thickness(0, 7, 0, 0); bar.Children.Add(count);
        run = new SpringRun(Step); light = (int)Settings.Num("typewriter.light", 0, 0, lights.Length - 1); Dress(); Count_();
        box.SelectionChanged += (s, e) => Aim(); box.TextChanged += (s, e) => { Notes.Set(note, Notes.Plain(box.Text)); Count_(); Aim(); }; box.SizeChanged += (s, e) => Aim(); box.PreviewKeyDown += (s, e) => { Hit(e.Key == Key.System ? e.SystemKey : e.Key, true, e.IsRepeat); }; box.PreviewKeyUp += (s, e) => Hit(e.Key, false, false); box.PreviewMouseRightButtonDown += (s, e) => e.Handled = true;
        MouseMove += (s, e) => { var p = e.GetPosition(set); if ((p - hand).Length < 3) return; hand = p; touched = DateTime.Now; torchTo = 1; if (bar.Opacity < .1 || bar.Tag == null) { bar.Tag = 1; UI.Animate(bar, OpacityProperty, 1, 180); } flicker.Start(); run.Go(); };
        flicker.Tick += (s, e) => { bool idle = (DateTime.Now - touched).TotalSeconds > 2.4; if (idle && bar.Tag != null) { bar.Tag = null; UI.Animate(bar, OpacityProperty, 0, 500); torchTo = 0; run.Go(); } t += .05; if (light == 2) { flame = .90 + .06 * Math.Sin(t * 7.3) + .05 * Math.Sin(t * 12.9 + 1) * Math.Sin(t * 1.7); Shade(); } else if (idle) flicker.Stop(); };
        Loaded += (s, e) => { box.Focus(); box.CaretIndex = box.Text.Length; UpdateLayout(); Aim(); placed = true; x = toX; y = Motions.Full ? toY + 620 : toY; Place(); run.Go(); flicker.Start(); }; Closed += (s, e) => { flicker.Stop(); run.Stop(); Notes.Flush(); };
    }
    protected override void Leaving() { Notes.Flush(); if (Motions.Full) { toY = y - 900; vy = -2600; run.Go(); } }
    void Count_() { int n = Regex.Matches(box.Text, @"\S+").Count; count.Text = n + (n == 1 ? " word" : " words"); }
    void Dress()
    {
        var l = lights[light]; back.Background = Mat.F(new LinearGradientBrush(Mix(l.Room, Colors.Black, .45), l.Room, 90)); sheet.Background = Mat.S(l.Paper); box.Foreground = Mat.S(l.Ink); old.Fill = Mat.F(new LinearGradientBrush(Color.FromArgb(205, l.Paper.R, l.Paper.G, l.Paper.B), Color.FromArgb(120, l.Paper.R, l.Paper.G, l.Paper.B), 90)); box.CaretBrush = Mat.S(Color.FromArgb(120, l.Ink.R, l.Ink.G, l.Ink.B)); box.SelectionBrush = Mat.S(l.Lamp); count.Foreground = Mat.S(Color.FromArgb(150, 255, 255, 255)); lineAt = -1; flame = 1; carriage.Tint = keys.Tint = l.Lamp; keys.Dim = light == 3 ? .30 : light == 2 ? .62 : light == 1 ? .74 : .85; carriage.InvalidateVisual(); keys.InvalidateVisual();
        glow.Fill = Mat.F(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb((byte)(255 * l.Glow), l.Lamp.R, l.Lamp.G, l.Lamp.B), 0), new GradientStop(Color.FromArgb((byte)(90 * l.Glow), l.Lamp.R, l.Lamp.G, l.Lamp.B), .45), new GradientStop(Color.FromArgb(0, l.Lamp.R, l.Lamp.G, l.Lamp.B), 1) }) { MappingMode = BrushMappingMode.Absolute, Center = new Point(SX, SY + 26), GradientOrigin = new Point(SX, SY + 26), RadiusX = l.Reach * .62, RadiusY = l.Reach * .46 });
        for (int i = 0; i < moods.Children.Count; i++) { var b = (Border)moods.Children[i]; b.Background = i == light ? (Brush)UI.Accent : Mat.S(Color.FromArgb(40, 255, 255, 255)); ((TextBlock)b.Child).Foreground = i == light ? UI.OnAccent : UI.White; } Shade(); if (placed) Aim(); flicker.Start();
    }
    // the dark around the light: small and stretched. Your cursor is a torch in it
    void Shade()
    {
        var l = lights[light]; double reach = l.Reach * flame; int rgb = (int)(Mix(l.Room, Colors.Black, .5).R) << 16 | Mix(l.Room, Colors.Black, .5).G << 8 | Mix(l.Room, Colors.Black, .5).B; for (int j = 0; j < 72; j++) for (int i = 0; i < 128; i++) { double qx = (i + .5) * 12, qy = (j + .5) * 12, dx = qx - SX, dy = (qy - SY) * 1.25, d = Math.Sqrt(dx * dx + dy * dy) / reach, a = l.Dark * (1 - Math.Exp(-d * d * 1.4)); if (torch > .01) { double hx = qx - hand.X, hy = qy - hand.Y, h = Math.Sqrt(hx * hx + hy * hy) / 105; a *= 1 - torch * .86 * Math.Exp(-h * h * h); } px[j * 128 + i] = Premul(rgb, a * 255); } dark.WritePixels(new Int32Rect(0, 0, 128, 72), px, 128 * 4, 0);
    }
    static int Premul(int rgb, double a) { return (int)((uint)Math.Max(0, Math.Min(255, a)) << 24) | rgb; }
    static Color Mix(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    // where the sheet has to be, so that the next letter lands under the hammer
    void Aim()
    {
        if (Going) return; Rect c; try { c = box.GetRectFromCharacterIndex(box.CaretIndex); } catch (Exception) { return; } if (c.IsEmpty || double.IsInfinity(c.X)) return; toX = SX - Pad - c.X; toY = SY - sheet.Padding.Top - c.Y - Tall; if (lineAt != c.Y) { lineAt = c.Y; old.Height = Math.Max(0, c.Y); } if (placed) run.Go();
    }
    void Place() { move.X = x; move.Y = y; carriage.X = x + Pad + Text_ / 2; carriage.Turn = y; carriage.InvalidateVisual(); }
    bool Step(double dt)
    {
        dt = Math.Min(dt, .03); double kx = Math.Abs(toX - x) > 90 ? 210 : 1500, ky = 520; for (int i = 0; i < 3; i++) { double h = dt / 3; vx += ((toX - x) * kx - vx * (kx > 1000 ? 58 : 21)) * h; vy += ((toY - y) * ky - vy * 34) * h; x += vx * h; y += vy * h; } if (Motions.Calm) { x = toX; y = toY; vx = vy = 0; } Place(); double was = torch; torch += (torchTo - torch) * Math.Min(1, dt * 8); if (Math.Abs(was - torch) > .002 || torch > .5) Shade(); bool busy = keys.Step(dt);
        bool rest = Math.Abs(toX - x) + Math.Abs(toY - y) < .1 && Math.Abs(vx) + Math.Abs(vy) < 2 && Math.Abs(torch - torchTo) < .01; if (rest) { x = toX; y = toY; vx = vy = 0; Place(); } return !rest || busy;
    }
    void Hit(Key k, bool press, bool again)
    {
        int vk = KeyInterop.VirtualKeyFromKey(k); if (TypeSound.Chosen == 0 && Settings.Bool("typewriter.sound", true) && !App.Shooting && (press || !again)) TypeSound.Play(4, vk, press); if (!press || vk < 8 || k == Key.LeftShift || k == Key.RightShift || k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.Escape) return; touched = DateTime.Now.AddSeconds(-2); keys.Hit(vk); if (vk == 0x0D) vy -= 90; else vy -= 34; run.Go();
    }

    // the roller with its knobs, which goes along with the sheet
    class Carriage : FrameworkElement
    {
        public double X = 768, Turn; public Color Tint; protected override void OnRender(DrawingContext g)
        {
            double l = X - 520, r = X + 520, y = SY + 6; var steel = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xFF3C4048), 0), new GradientStop(C(0xFF8E949E), .18), new GradientStop(C(0xFF2A2D33), .5), new GradientStop(C(0xFF101216), 1) }, 90); g.DrawRoundedRectangle(steel, null, new Rect(l, y, r - l, 44), 6, 6);
            foreach (double q in new[] { l - 34, r + 4 }) { g.DrawRoundedRectangle(new LinearGradientBrush(C(0xFF4A4E57), C(0xFF08090B), 90), null, new Rect(q, y - 8, 30, 60), 8, 8); for (int i = 0; i < 7; i++) { double v = ((i * 9 + Turn * .5) % 60 + 60) % 60; g.DrawRectangle(Mat.S(Color.FromArgb(70, 255, 255, 255)), null, new Rect(q + 3, y - 7 + v, 24, 1.2)); } } g.DrawLine(new Pen(Mat.S(C(0xFFAEB4BE)), 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(l - 30, y + 2), new Point(l - 86, y - 34));
        }
    }
    // the machine in front: ribbon, hammers and round keys that go down as you type
    class Machine : FrameworkElement
    {
        static readonly string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" }; public Color Tint; public double Dim = 1; readonly Dictionary<int, double> down = new Dictionary<int, double>(); double spool, arm = 1, side = 1; public Machine() { IsHitTestVisible = false; }
        public void Hit(int vk) { down[vk] = 1; spool += 7; double p = TypeSound.Place(vk); side = p < .5 ? -1 : 1; arm = 0; }
        public bool Step(double dt) { bool any = arm < 1; arm = Math.Min(1, arm + dt * 7.5); foreach (int k in down.Keys.ToList()) { down[k] -= dt * 7; if (down[k] <= 0) down.Remove(k); any = true; } if (any) InvalidateVisual(); return any; }
        double Down(int vk) { double v; return down.TryGetValue(vk, out v) ? Math.Min(1, v * 1.6) : 0; }
        protected override void OnRender(DrawingContext g)
        {
            Color top = Color.FromRgb((byte)(66 * Dim), (byte)(62 * Dim), (byte)(60 * Dim)), low = Color.FromRgb((byte)(16 * Dim), (byte)(15 * Dim), (byte)(16 * Dim)); double y = SY + 34;
            if (arm < 1) { double turn = arm < .3 ? (1 - arm / .3) * 62 : (arm - .3) / .7 * 62; g.PushTransform(new RotateTransform(turn * side, SX, SY + 190)); g.DrawRectangle(Mat.S(C(0xFF9AA0AA)), null, new Rect(SX - 2, SY, 4, 190)); g.DrawRoundedRectangle(Mat.F(new LinearGradientBrush(C(0xFFE4E7EC), C(0xFF7C828C), 90)), null, new Rect(SX - 6, SY - 22, 12, 24), 2, 2); g.Pop(); }
            foreach (int q in new[] { -1, 1 }) g.DrawGeometry(Mat.F(new LinearGradientBrush(C(0xFFC8CDD6), C(0xFF5E646E), 90)), null, Geometry.Parse(q < 0 ? "M744 556 L744 528 L754 512 L758 512 L758 556 Z" : "M792 556 L792 528 L782 512 L778 512 L778 556 Z"));
            var body = Geometry.Parse("M250 900 L292 606 Q300 566 342 562 L640 556 Q768 612 896 556 L1194 562 Q1236 566 1244 606 L1286 900 Z"); g.DrawGeometry(Mat.F(new LinearGradientBrush(top, low, 90)), new Pen(Mat.F(new LinearGradientBrush(Color.FromArgb((byte)(200 * Dim), Tint.R, Tint.G, Tint.B), Color.FromArgb(20, 255, 255, 255), 90)), 1.6), body); g.DrawRectangle(Mat.F(new RadialGradientBrush(Color.FromArgb((byte)(80 * Dim), Tint.R, Tint.G, Tint.B), Color.FromArgb(0, Tint.R, Tint.G, Tint.B))), null, new Rect(468, 556, 600, 70));
            foreach (int q in new[] { -1, 1 }) { double cx = SX + q * 300, cy = 594; g.DrawEllipse(Mat.S(Color.FromRgb((byte)(26 * Dim), (byte)(25 * Dim), (byte)(27 * Dim))), new Pen(Mat.S(Color.FromArgb((byte)(120 * Dim), 220, 220, 226)), 1.4), new Point(cx, cy), 62, 22); g.PushTransform(new ScaleTransform(1, .355, cx, cy)); g.PushTransform(new RotateTransform(spool, cx, cy)); for (int i = 0; i < 5; i++) { g.PushTransform(new RotateTransform(i * 72, cx, cy)); g.DrawRectangle(Mat.S(Color.FromArgb((byte)(120 * Dim), 200, 204, 212)), null, new Rect(cx - 2, cy - 48, 4, 34)); g.Pop(); } g.Pop(); g.Pop(); g.DrawEllipse(Mat.S(Color.FromRgb((byte)(150 * Dim), (byte)(152 * Dim), (byte)(158 * Dim))), null, new Point(cx, cy), 9, 3.4); }
            for (int i = 0; i < 4; i++) for (int j = 0; j < rows[i].Length; j++) { char c = rows[i][j]; double d = Down(c), kx = SX + (j - (rows[i].Length - 1) / 2.0) * 62 + (i == 3 ? -8 : 0), ky = 654 + i * 48; Key_(g, kx, ky, 20, 17, d); var t = new FormattedText(c.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Courier New"), 17, Mat.S(Color.FromArgb((byte)(235 * Math.Min(1, Dim + .15 + d * .3)), 240, 236, 226)), 1); t.SetFontWeight(FontWeights.Bold); g.DrawText(t, new Point(kx - t.Width / 2, ky + 4 * d - t.Height / 2 - 1)); } double s = Down(0x20); g.DrawRoundedRectangle(Mat.S(Color.FromRgb((byte)(40 * Dim), (byte)(38 * Dim), (byte)(40 * Dim))), new Pen(Mat.S(Color.FromArgb((byte)(130 * Dim), 220, 220, 226)), 1.4), new Rect(SX - 200, 836 + 3 * s, 400, 24), 12, 12);
        }
        void Key_(DrawingContext g, double x, double y, double rx, double ry, double d) { g.DrawEllipse(Mat.S(Color.FromArgb(120, 0, 0, 0)), null, new Point(x, y + 6), rx + 1, ry + 1); y += 4 * d; var rim = new Pen(Mat.S(Color.FromArgb((byte)(200 * Dim), (byte)(206 + 40 * d), (byte)(206 + 20 * d), (byte)(212 - 60 * d))), 2.2); g.DrawEllipse(Mat.S(Color.FromRgb((byte)((24 + 40 * d) * Dim), (byte)((23 + 30 * d) * Dim), (byte)((26 + 10 * d) * Dim))), rim, new Point(x, y), rx, ry); }
    }

    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(typewriter|type writer|write|writing mode)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE70F", Text = "Typewriter", Kind = "A new note on paper, over the whole screen", Act = Fresh }; }
    internal static Tuple<double, double> Last;   // how far the last letter of the picture is from the hammer
    // for looking at: a sheet in one of the lights, without a window
    internal static Window Pictured(int light, string text) { Settings.Hold("typewriter.light", light.ToString()); var n = new Notes.Note { File = "x", Text = text, Busy = true }; var w = new Typewriter(n); var o = (FrameworkElement)w.Content; w.Content = null; o.Width = W; o.Height = H; o.Measure(new Size(W, H)); o.Arrange(new Rect(0, 0, W, H)); o.UpdateLayout(); w.box.CaretIndex = text.Length; w.Aim(); w.x = w.toX; w.y = w.toY; w.Place(); { var c = w.box.GetRectFromCharacterIndex(text.Length); var p = w.box.TranslatePoint(new Point(c.X, c.Bottom), w.back); Last = Tuple.Create(p.X - SX, p.Y - SY); } w.keys.Hit('Y'); w.keys.Step(.03); w.torch = light == 3 ? 1 : 0; w.hand = new Point(960, 420); w.Shade(); return new Window { Content = o }; }
}
