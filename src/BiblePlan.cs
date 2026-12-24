using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Reads the Bible with you: which chapters are next, as an open book whose page turns when you have read them. A missed day doesn't matter, it goes on where you stopped.
class BiblePanel : DropPanel
{
    // the 66 books that all have in common; Catholic and Orthodox Bibles have more
    static readonly string[] books = "Genesis 50,Exodus 40,Leviticus 27,Numbers 36,Deuteronomy 34,Joshua 24,Judges 21,Ruth 4,1 Samuel 31,2 Samuel 24,1 Kings 22,2 Kings 25,1 Chronicles 29,2 Chronicles 36,Ezra 10,Nehemiah 13,Esther 10,Job 42,Psalms 150,Proverbs 31,Ecclesiastes 12,Song of Songs 8,Isaiah 66,Jeremiah 52,Lamentations 5,Ezekiel 48,Daniel 12,Hosea 14,Joel 3,Amos 9,Obadiah 1,Jonah 4,Micah 7,Nahum 3,Habakkuk 3,Zephaniah 3,Haggai 2,Zechariah 14,Malachi 4,Matthew 28,Mark 16,Luke 24,John 21,Acts 28,Romans 16,1 Corinthians 16,2 Corinthians 13,Galatians 6,Ephesians 6,Philippians 4,Colossians 4,1 Thessalonians 5,2 Thessalonians 3,1 Timothy 6,2 Timothy 4,Titus 3,Philemon 1,Hebrews 13,James 5,1 Peter 5,2 Peter 3,1 John 5,2 John 1,3 John 1,Jude 1,Revelation 22".Split(',');
    internal static readonly string[] Plans = { "The four Gospels", "New Testament", "Whole Bible" }; internal static readonly int[] Days = { 30, 90, 365 }; static readonly int[] first = { 39, 39, 0 }, many = { 4, 27, 66 };
    internal static int Chapters(int plan) { return books.Skip(first[plan]).Take(many[plan]).Sum(b => Count(b)); } static int Count(string b) { return int.Parse(b.Substring(b.LastIndexOf(' ') + 1)); }
    // what is read on this day of the plan, counted from 0: "Genesis 48 to 50" and "Exodus 1"
    internal static List<string> Portion(int plan, int day)
    {
        int all = Chapters(plan), from = (int)((long)day * all / Days[plan]), to = (int)((long)(day + 1) * all / Days[plan]), at = 0; var l = new List<string>();
        foreach (string b in books.Skip(first[plan]).Take(many[plan])) { int n = Count(b), a = Math.Max(from, at) - at + 1, z = Math.Min(to, at + n) - at; if (a <= z) { string name = b.Substring(0, b.LastIndexOf(' ')); l.Add(n == 1 ? name : (name == "Psalms" && a == z ? "Psalm" : name) + " " + a + (z > a ? "\u2013" + z : "")); } at += n; } return l;
    }
    // plan | days read | the last day something was read
    internal static bool Read(string s, out int plan, out int done, out string last) { plan = 2; done = 0; last = ""; var p = (s ?? "").Split('|'); if (p.Length != 3 || !int.TryParse(p[0], out plan) || plan < 0 || plan > 2 || !int.TryParse(p[1], out done) || done < 0) { plan = 2; done = 0; return false; } done = Math.Min(done, Days[plan]); last = p[2]; return true; }

    readonly Book book = new Book(); readonly TextBlock says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); readonly WrapPanel acts = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) }; readonly Border pick; int plan, done; string last; readonly string today = DateTime.Now.ToString("yyyyMMdd"); readonly bool keep;
    public BiblePanel(string made = null) : base(500)
    {
        keep = made == null; Read(made ?? Settings.Get("bible.plan", ""), out plan, out done, out last); Title = "Bible plan"; Body.Children.Add(Kit.Title("Read the Bible")); pick = Set.Choice(Plans, plan, n => { if (n == plan) return; plan = n; done = 0; last = ""; Save(); Show_(0); }); pick.HorizontalAlignment = HorizontalAlignment.Center; pick.Margin = new Thickness(0, 0, 0, 12); Body.Children.Add(pick); Body.Children.Add(book);
        says.HorizontalAlignment = HorizontalAlignment.Center; says.TextAlignment = TextAlignment.Center; says.TextWrapping = TextWrapping.Wrap; says.TextTrimming = TextTrimming.None; says.Margin = new Thickness(8, 12, 8, 0); Body.Children.Add(says); Body.Children.Add(acts); Show_(0);
    }
    void Save() { if (keep) Settings.Set("bible.plan", plan + "|" + done + "|" + last); }
    internal void Go(int by) { int was = done; done = Math.Max(0, Math.Min(Days[plan], done + by)); if (done == was) return; last = by > 0 ? today : ""; Save(); Show_(by); }
    void Show_(int turn)
    {
        bool over = done >= Days[plan]; var p = over ? new List<string> { "Amen" } : Portion(plan, done); book.Show(over ? "All of it is read" : "Day " + (done + 1) + " of " + Days[plan], p, (double)done / Days[plan], turn); says.Text = over ? "You read " + Plans[plan].Replace("The ", "the ").Replace("Whole", "the whole").Replace("New", "the New") + ". Well done." : last == today ? "Today is done. Read on if you like." : done == 0 ? "About " + Math.Max(1, Math.Round((double)Chapters(plan) / Days[plan])) + " chapters a day. Miss a day and it simply waits for you." : "Next, from where you stopped.";
        acts.Children.Clear(); if (!over) { acts.Children.Add(Kit.Pill("I have read it", () => Go(1))); acts.Children.Add(Kit.Pill("Open it online", () => { string q = string.Join(";", p.Select(x => x.Replace('\u2013', '-'))); System.Diagnostics.Process.Start("https://www.biblegateway.com/passage/?version=KJV&search=" + Uri.EscapeDataString(q)); })); } if (done > 0) acts.Children.Add(Kit.Pill(over ? "Begin again" : "One day back", () => { if (over) { done = 0; last = ""; Save(); Show_(-1); } else Go(-1); }));
    }
    internal void Try(double turned) { Go(1); book.At(turned); }   // for a picture

    // an old book, open; the page that turns carries the chapters just read
    class Book : FrameworkElement
    {
        const double W = 452, H = 236, Page = 206, Tall = 206; string day = "", oldDay = ""; List<string> now = new List<string>(), old = new List<string>(); double part, shown, t = 1; int way; readonly SpringRun run; public Book() { Width = W; Height = H; run = new SpringRun(dt => { t = Math.Min(1, t + dt / .95); shown += (part - shown) * Math.Min(1, dt * 4); InvalidateVisual(); return t < 1 || Math.Abs(part - shown) > .0004; }); Unloaded += (s, e) => run.Stop(); }
        public void Show(string d, List<string> p, double share, int turn) { old = now; oldDay = day; now = p; day = d; part = share; way = turn; if (turn == 0 || !Motions.Any) { t = 1; shown = part; InvalidateVisual(); } else { t = 0; run.Go(); } } public void At(double u) { run.Stop(); t = u; shown = part; InvalidateVisual(); }
        static Color C(int a, int rgb) { return Color.FromArgb((byte)a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); } static readonly Brush ink = Mat.S(C(255, 0x3A2A1C)), faint = Mat.S(C(150, 0x5B4632)), red = Mat.S(C(255, 0x9C2B23)); static readonly Typeface serif = new Typeface(new FontFamily("Georgia"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static FormattedText T(string s, double z, Brush b, double wide) { return new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, serif, z, b) { MaxTextWidth = wide, TextAlignment = TextAlignment.Center }; }
        static Brush Paper(bool left) { var g = new LinearGradientBrush { StartPoint = new Point(left ? 1 : 0, 0), EndPoint = new Point(left ? 0 : 1, 0) }; g.GradientStops.Add(new GradientStop(C(255, 0xC9B48C), 0)); g.GradientStops.Add(new GradientStop(C(255, 0xF3E6C8), .16)); g.GradientStops.Add(new GradientStop(C(255, 0xFBF2DC), .6)); g.GradientStops.Add(new GradientStop(C(255, 0xE8D8B4), 1)); g.Freeze(); return g; } static readonly Brush leftP = Paper(true), rightP = Paper(false);
        // both kinds of page are drawn from the fold outwards: x from 0 to Page
        static Geometry Leaf(double lift) { var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(0, 0), true, true); o.BezierTo(new Point(Page * .3, -9 - lift), new Point(Page * .7, -5 - lift), new Point(Page, -lift), true, true); o.LineTo(new Point(Page, Tall - lift), true, true); o.BezierTo(new Point(Page * .7, Tall - 5 - lift), new Point(Page * .3, Tall - 9 - lift), new Point(0, Tall), true, true); } s.Freeze(); return s; }
        static void Right(DrawingContext g, List<string> p) { double z = Math.Min(p.Count > 3 ? 17 : p.Count == 3 ? 20 : 23, 350.0 / p.Max(s => s.Length)), gap = z * 1.5, y = Tall / 2 - gap * p.Count / 2 - 4; var c = T("\u2720", 15, red, Page - 20); g.DrawText(c, new Point(10, 14)); foreach (string s in p) { var f = T(s, z, ink, Page - 24); g.DrawText(f, new Point(12, y)); y += Math.Max(gap, f.Height + 4); } }
        void Left(DrawingContext g, string d) { var f = T(d, 16, ink, Page - 24); g.DrawText(f, new Point(-Page + 12, 58)); g.DrawRoundedRectangle(Mat.S(C(60, 0x5B4632)), null, new Rect(-Page + 34, 96, Page - 68, 6), 3, 3); if (shown > 0) g.DrawRoundedRectangle(red, null, new Rect(-Page + 34, 96, Math.Max(6, (Page - 68) * Math.Min(1, shown)), 6), 3, 3); g.DrawText(T(Math.Floor(shown * 100 + .0001) + "% read", 12.5, faint, Page - 24), new Point(-Page + 12, 112)); }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawEllipse(new RadialGradientBrush(C(120, 0), C(0, 0)), null, new Point(W / 2, H - 6), W / 2, 16); g.DrawRoundedRectangle(new LinearGradientBrush(C(255, 0x7A3A26), C(255, 0x431B12), 90), new Pen(Mat.S(C(90, 0xFFD9A0)), 1), new Rect(6, 10, W - 12, H - 20), 9, 9); g.PushTransform(new TranslateTransform(W / 2, 15)); var edge = new Pen(Mat.S(C(70, 0x6B5230)), .8);
            for (int i = 3; i >= 0; i--) foreach (int side in new[] { -1, 1 }) { g.PushTransform(new MatrixTransform(side, 0, 0, 1, side * i * 1.6, i * 1.3)); g.DrawGeometry(side < 0 ? leftP : rightP, edge, Leaf(0)); g.Pop(); }   // the pages underneath
            bool turning = t < 1; double u = t * t * (3 - 2 * t), k = way >= 0 ? Math.Cos(Math.PI * u) : -Math.Cos(Math.PI * u); g.PushTransform(new TranslateTransform(0, 0)); Left(g, turning && way > 0 ? oldDay : day); Right(g, turning && way < 0 ? old : now); g.Pop();
            if (turning) { double lift = 16 * Math.Sin(Math.PI * u), s = Math.Abs(k) < .01 ? .01 : k; g.DrawEllipse(new RadialGradientBrush(C((int)(90 * Math.Sin(Math.PI * u)), 0), C(0, 0)), null, new Point(Page * .5 * s, Tall - 4), Page * .6, 14); g.PushTransform(new ScaleTransform(s, 1)); g.DrawGeometry(rightP, edge, Leaf(lift)); g.Pop(); if (s > 0) { g.PushTransform(new ScaleTransform(s, 1)); g.PushTransform(new TranslateTransform(0, -lift)); Right(g, way > 0 ? old : now); g.Pop(); g.Pop(); } else { g.PushTransform(new ScaleTransform(-s, 1)); g.PushTransform(new TranslateTransform(0, -lift)); Left(g, way > 0 ? day : oldDay); g.Pop(); g.Pop(); } g.PushTransform(new ScaleTransform(s, 1)); g.DrawGeometry(Mat.S(C((int)(80 * Math.Sin(Math.PI * u)), 0x2A1C10)), null, Leaf(lift)); g.Pop(); }
            g.DrawRectangle(new LinearGradientBrush(C(0, 0x3A2818), C(120, 0x3A2818), 0), null, new Rect(-16, 0, 16, Tall)); g.DrawRectangle(new LinearGradientBrush(C(120, 0x3A2818), C(0, 0x3A2818), 0), null, new Rect(0, 0, 16, Tall)); var rib = Geometry.Parse("M-4,-4 L4,-4 L4,214 L0,208 L-4,214 Z"); g.PushTransform(new TranslateTransform(-26, 0)); g.DrawGeometry(new LinearGradientBrush(C(255, 0xC93A30), C(255, 0x8A1F1A), 90), null, rib); g.Pop(); g.Pop();
        }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(bible plan|read(ing)? (the )?bible|bible (reading|in a year|reading plan))$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F4D6, Text = "Read the Bible", Kind = "A few chapters a day, and it remembers your place", Act = () => App.Open(new BiblePanel()) }; }
    internal static void Test(Action<string, bool> check)
    {
        bool whole = true; for (int p = 0; p < 3; p++) { int n = 0; for (int d = 0; d < Days[p]; d++) { var l = Portion(p, d); whole &= l.Count > 0; foreach (string s in l) { var m = Regex.Match(s, "(\\d+)(?:\u2013(\\d+))?$"); n += !m.Success ? 1 : m.Groups[2].Success ? int.Parse(m.Groups[2].Value) - int.Parse(m.Groups[1].Value) + 1 : 1; } } whole &= n == Chapters(p); }
        int a, b; string c; check("bible plan: every chapter once (" + Chapters(2) + "), something every day", whole && Chapters(2) == 1189 && Chapters(1) == 260 && Chapters(0) == 89 && Portion(2, 0)[0] == "Genesis 1\u20133" && Portion(2, 364).Last().StartsWith("Revelation") && Portion(1, 89).Last().EndsWith("22")); check("bible plan: the place is kept, nonsense starts anew", Read("1|12|20261225", out a, out b, out c) && a == 1 && b == 12 && Read("0|99|", out a, out b, out c) && b == 30 && !Read("7|1|", out a, out b, out c) && a == 2 && !Read("", out a, out b, out c) && b == 0);
    }
}
