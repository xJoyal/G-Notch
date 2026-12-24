using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// A finished download: its picture falls in from above, lands with a little squash, and a green tick writes itself on the corner.
class FileCell : FrameworkElement
{
    const double D = 42; readonly BitmapSource pic; readonly bool photo; double t = 9, y, v; readonly SpringRun run; bool played;
    public FileCell(BitmapSource pic, bool photo) { this.pic = pic; this.photo = photo; Width = Height = D; IsHitTestVisible = false; run = new SpringRun(Step); Loaded += (s, e) => { if (!played && Motions.Full) { played = true; Begin(); run.Go(); } }; Unloaded += (s, e) => run.Stop(); }
    internal void Begin() { t = 0; y = -40; v = 0; } internal bool Step(double dt) { t += dt; Notch.Step(ref y, ref v, 0, dt, 240, 13); if (t > 1.8) { t = 9; y = 0; } InvalidateVisual(); return t < 1.8; }
    protected override void OnRender(DrawingContext g)
    {
        double squash = Math.Max(0, Math.Min(.12, y * .02)); g.PushTransform(new TranslateTransform(0, Math.Min(0, y))); g.PushTransform(new ScaleTransform(1 + squash, 1 - squash, D / 2, D)); var r = new Rect(3, 3, 36, 36);
        if (photo) { g.PushClip(new RectangleGeometry(r, 9, 9)); g.DrawRectangle(UI.B(0xFF1B1D24), null, r); if (pic != null) { double k = Math.Max(36.0 / pic.PixelWidth, 36.0 / pic.PixelHeight), w = pic.PixelWidth * k, h = pic.PixelHeight * k; g.DrawImage(pic, new Rect(D / 2 - w / 2, D / 2 - h / 2, w, h)); } g.Pop(); g.DrawRoundedRectangle(null, new Pen(UI.B(0x55FFFFFF), 1), r, 9, 9); } else if (pic != null) g.DrawImage(pic, new Rect(5, 4, 32, 32)); g.Pop(); g.Pop();
        double u = t > 4 ? 1 : Math.Max(0, Math.Min(1, (t - .55) / .5)), pop = DotCard.Pop(Math.Min(1, u * 1.6)); if (pop <= 0) return; var c = new Point(D - 8, D - 8); g.DrawEllipse(UI.B(0xFF101218), null, c, 9.2 * pop, 9.2 * pop); g.DrawEllipse(UI.B(0xFF34C759), null, c, 7.6 * pop, 7.6 * pop);
        double w1 = Math.Max(0, Math.Min(1, (u - .35) / .25)), w2 = Math.Max(0, Math.Min(1, (u - .6) / .4)); if (w1 <= 0) return; var pen = new Pen(Brushes.White, 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; Point a = new Point(c.X - 3.4, c.Y + .2), b = new Point(c.X - .9, c.Y + 2.7), z = new Point(c.X + 3.6, c.Y - 2.6); g.DrawLine(pen, a, a + (b - a) * w1); if (w2 > 0) g.DrawLine(pen, b, b + (z - b) * w2);
    }

    // looks at the file beside the notch, then shows the card. The card opens the folder with the file chosen
    static readonly string[] photos = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".mp4", ".mkv", ".mov", ".webm", ".avi", ".pdf", ".heic" };
    internal static bool Photo(string path) { return Array.IndexOf(photos, (Path.GetExtension(path) ?? "").ToLowerInvariant()) >= 0; }
    public static void Arrived(string path)
    {
        Task.Run(() => { bool look = Photo(path); BitmapSource p = look ? ShellIcon.Thumb(path, 96) : null; if (p == null) { look = false; p = ShellIcon.Fresh(path, 64); } long n = 0; try { n = new FileInfo(path).Length; } catch (IOException) { } return Tuple.Create(p, look, n); }).ContinueWith(t => App.UI.BeginInvoke(new Action(() =>
        {
            string name = Path.GetFileName(path); if (t.Exception != null) { App.Log("download card: " + t.Exception.GetBaseException().Message); Notify.Show(null, "germu.download", "Downloaded", name); return; } var got = t.Result; Notify.Show(() => new FileCell(got.Item1, got.Item2), "germu.download", name, (got.Item3 > 0 ? Words(got.Item3) + " \u00B7 " : "") + "Downloads");
        })));
    }
    internal static string Words(long b) { var c = System.Globalization.CultureInfo.InvariantCulture; return b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0", c) + " GB" : b >= 1 << 20 ? (b / 1048576.0).ToString("0.0", c) + " MB" : Math.Max(1, b >> 10) + " KB"; }
    public static void Open(string name) { string f = Path.Combine(Native.Downloads, Path.GetFileName(name ?? "")); if (File.Exists(f)) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + f + "\""); else System.Diagnostics.Process.Start("explorer.exe", "shell:Downloads"); }
}
