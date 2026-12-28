using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

// The battery of the closed notch: a cell that fills softly behind the percent, as long as the time beside it.
class BatteryCell : FrameworkElement
{
    int pct; bool plugged; Brush ink = UI.White, text = UI.White;
    static readonly Typeface face = new Typeface(UI.Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Geometry bolt = Geometry.Parse("M3.6,0 L0,5 L2.3,5 L1.7,8.6 L5.4,3.4 L3,3.4 Z");
    public BatteryCell() { Height = 16; Width = 30; VerticalAlignment = VerticalAlignment.Center; }
    public void Now(int percent, bool charging, Brush fill, Brush words)
    {
        if (percent == pct && charging == plugged && fill == ink && words == text) return;
        pct = percent; plugged = charging; ink = fill; text = words; InvalidateVisual();
    }
    static Brush Part(Brush b, double opacity) { var c = b.Clone(); c.Opacity = opacity; c.Freeze(); return c; }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth - 3, h = ActualHeight; if (w < 8) return;
        var body = new Rect(0, 0, w, h); var soft = Part(ink, pct <= 15 && !plugged ? .5 : .2);
        d.DrawRoundedRectangle(soft, null, new Rect(w + 1, h / 2 - 2.5, 2, 5), 1, 1);
        d.PushClip(new RectangleGeometry(body, 5, 5)); d.DrawRectangle(soft, null, body); d.DrawRectangle(Part(ink, .36), null, new Rect(0, 0, Math.Round(w * Math.Max(.08, Math.Min(1, pct / 100.0))), h)); d.Pop();
        var f = new FormattedText(pct.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 12, text); bool sign = plugged && pct < 100; double x = (w - f.Width - (sign ? 7 : 0)) / 2;
        d.DrawText(f, new Point(x, (h - f.Height) / 2)); if (sign) { d.PushTransform(new TranslateTransform(x + f.Width + 1.4, (h - 8.6) / 2)); d.DrawGeometry(text, null, bolt); d.Pop(); }
    }
}
