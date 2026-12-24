using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// One line of your own that stays in the closed notch: what you must not forget, or a word to yourself. A song takes its place while it plays.
static class NotchLine
{
    public const int Most = 60; public static string Text { get { return Clean(Settings.Get("notch.line", "")); } }
    internal static string Clean(string s) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); if (s.Length <= Most) return s; int cut = char.IsHighSurrogate(s[Most - 1]) ? Most - 1 : Most; return s.Substring(0, cut).Trim(); }
    public static void Put(string s) { s = Clean(s); Settings.Set("notch.line", s); if (s.Length == 0) Osd.Show("\uE70B", "Your note is off the notch", -1); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, @"^(?:notch note|pin note|note (?:on|in) (?:the )?notch|remind notch|sticky)(?:\s*[:,]?\s+(.+))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string t = Clean(m.Groups[1].Value);
        if (t.Length > 0 && !Regex.IsMatch(t, "^(off|clear|remove|none)$", RegexOptions.IgnoreCase)) { yield return new Orders.Order { Glyph = "\uE70B", Text = "Keep in the notch: " + t, Kind = "Your line", Act = () => Put(t) }; yield break; }
        if (Text.Length > 0) yield return new Orders.Order { Glyph = "\uE70B", Text = "Take \u201C" + Text + "\u201D off the notch", Kind = "Your line", Act = () => Put("") }; else yield return new Orders.Order { Glyph = "\uE70B", Text = "A line in the notch", Kind = "Type notch note and your words", Act = null };
    }
}

// a small yellow note: stuck on with a slap, its corner flutters and settles
class Sticky : FrameworkElement
{
    double t = 9, z = 1, v, curl = 1, cv; readonly SpringRun run; public Sticky() { Width = 17; Height = 17; VerticalAlignment = VerticalAlignment.Center; run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); }
    public void Stick() { if (!Motions.Full) return; t = 0; z = 2.1; v = 0; curl = 0; cv = 0; run.Go(); }
    internal bool Step(double dt) { dt = Math.Min(.04, dt); t += dt; Notch.Step(ref z, ref v, 1, dt, 420, 20); if (t > .16) Notch.Step(ref curl, ref cv, 1, dt, 150, 7); InvalidateVisual(); if (t < 1.6) return true; z = curl = 1; return false; }
    protected override void OnRender(DrawingContext g)
    {
        double k = Math.Max(.2, z), c = 3 + 2.6 * Math.Max(-.6, Math.Min(1.8, curl)); g.PushOpacity(Math.Min(1, t * 8)); g.PushTransform(new ScaleTransform(k, k, 8.5, 8.5)); g.PushTransform(new RotateTransform(-6, 8.5, 8.5)); var page = new StreamGeometry(); using (var o = page.Open()) { o.BeginFigure(new Point(2, 2), true, true); o.PolyLineTo(new[] { new Point(15, 2), new Point(15, 15 - c), new Point(15 - c, 15), new Point(2, 15) }, true, true); }
        g.DrawRectangle(UI.B(0x38000000), null, new Rect(2.6, 3.4, 12.6, 12.4)); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xF0, 0x9C), Color.FromRgb(0xFF, 0xD2, 0x4E), 70), null, page); var fold = new StreamGeometry(); using (var o = fold.Open()) { o.BeginFigure(new Point(15 - c, 15), true, true); o.PolyLineTo(new[] { new Point(15 - c * .92, 15 - c * .92), new Point(15, 15 - c) }, true, true); } g.DrawGeometry(UI.B(0xFFD79A1E), null, fold);
        var ink = new Pen(UI.B(0x9A6B4A00), 1.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; g.DrawLine(ink, new Point(4.6, 5.8), new Point(12.2, 5.8)); g.DrawLine(ink, new Point(4.6, 8.6), new Point(11, 8.6)); g.Pop(); g.Pop(); g.Pop();
    }
}

partial class Notch
{
    readonly StackPanel lineBox = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed }; readonly TextBlock lineText = UI.Text("", 13, UI.White, FontWeights.SemiBold); readonly Sticky lineNote = new Sticky(); string lineWas;
    void BuildLine() { lineText.MaxWidth = 210; lineText.TextTrimming = TextTrimming.CharacterEllipsis; lineNote.Margin = new Thickness(8, 0, 6, 0); lineBox.Children.Add(lineNote); lineBox.Children.Add(lineText); leftBox.Children.Add(lineBox); }
    void ShowLine(bool music) { string s = NotchLine.Text; if (s != lineWas) { bool fresh = lineWas != null; lineWas = s; lineText.Text = s; lineBox.ToolTip = s.Length > 0 ? s : null; if (fresh && s.Length > 0) lineNote.Stick(); } Show(lineBox, s.Length > 0 && !music); }
}
