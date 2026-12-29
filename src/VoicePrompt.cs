using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Where you are in a text while you read it aloud. Hears a few words at a time, some of them wrong, and finds the place they were said.
class Follow
{
    public readonly string[] Said; public int At; double moved;   // At: the word to say next
    public Follow(string text) { Said = Split(text); }
    internal static string[] Split(string s) { return Regex.Matches((s ?? "").Replace("\u2019", "").Replace("'", "").ToLowerInvariant(), @"[\p{L}\p{Nd}]+").Cast<Match>().Select(m => m.Value).ToArray(); }
    // true when the place moved. The last words count; one word is only believed right ahead, more of them also further away. now: seconds; sure: the phrase is over.
    // Until then Windows guesses, often a whole phrase before it was said: so no faster than anyone speaks, and back only when it is sure
    public bool Hear(string[] heard, double now, bool sure)
    {
        int most = At + (sure ? 30 : (int)Math.Min(30, 2 + 4.5 * Math.Max(0, now - moved)));
        double best = 0; int to = -1;
        for (int drop = 0; drop < 3 && drop < heard.Length; drop++) for (int e = sure ? Math.Max(0, At - 40) : At; e < Math.Min(Said.Length, most); e++)
        {
            if (Said[e] != heard[heard.Length - 1 - drop]) continue; int hits = 1, w = e - 1;
            for (int j = heard.Length - 2 - drop; j >= 0 && j > heard.Length - 9 - drop && w >= 0; j--) for (int g = 0; g < 2 && w - g >= 0; g++) if (Said[w - g] == heard[j]) { hits++; w -= g + 1; break; }
            int far = e - At; if (far < 0 ? hits < 5 || far > -4 : far > 2 && hits < 2 || far > 9 && hits < 3 || far > 18 && hits < 4) continue;
            double s = hits - Math.Abs(far) * .06 - drop * .5; if (s > best) { best = s; to = e + 1; }
        }
        if (to < 0 || to == At) return false; At = to; moved = now; return true;
    }
}

// The microphone, through the speech recognition that comes with Windows: on this PC only, nothing is recorded or sent. It listens for the words of the text; anything else you say goes to a second, open ear, so it isn't taken for them.
class Ear : IDisposable
{
    readonly SpeechRecognitionEngine e; public event Action<string[], bool> Heard; public event Action<int> Level; public event Action Lost;   // Lost: the microphone is gone
    public static RecognizerInfo Any { get { return SpeechRecognitionEngine.InstalledRecognizers().OrderByDescending(r => r.Culture.Equals(CultureInfo.CurrentUICulture)).ThenByDescending(r => r.Culture.TwoLetterISOLanguageName == "en").FirstOrDefault(); } }
    public Ear(string text, Action<SpeechRecognitionEngine> from)
    {
        var info = Any; e = Ears.Engine(info);
        var say = new Choices(); foreach (var p in Phrases(Spoken(text))) say.Add(new GrammarBuilder(p, SubsetMatchingMode.Subsequence)); e.LoadGrammar(new Grammar(new GrammarBuilder(say) { Culture = info.Culture }) { Name = "text", Weight = 1 });
        e.LoadGrammar(new DictationGrammar { Name = "open", Weight = .3f });
        e.EndSilenceTimeout = TimeSpan.FromMilliseconds(250); e.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(350); e.BabbleTimeout = TimeSpan.Zero; e.InitialSilenceTimeout = TimeSpan.Zero;
        string[] guess = null;   // not sure of a whole sentence at its end: what it understood on the way still counts, or the text would stand still
        e.SpeechHypothesized += (s, a) => { if (a.Result.Confidence >= .15) guess = Follow.Split(a.Result.Text); Tell(a.Result, .15, false); }; e.SpeechRecognized += (s, a) => { var g = guess; guess = null; if (a.Result.Confidence >= .25) Tell(a.Result, .25, true); else if (g != null && Heard != null) Heard(g, false); };
        e.AudioLevelUpdated += (s, a) => { if (Level != null) Level(a.AudioLevel); }; e.RecognizeCompleted += (s, a) => { if (!a.Cancelled && Lost != null) Lost(); }; try { from(e); } catch (Exception) { e.Dispose(); throw; }
    }
    // with their apostrophes: "I'll" is said differently from "ill"
    static string[] Spoken(string s) { return Regex.Matches(s.Replace('\u2019', '\''), @"[\p{L}\p{Nd}]+(?:'\p{L}+)*").Cast<Match>().Select(m => m.Value).ToArray(); }
    // why this text can't be followed, or null
    internal static string Deaf(string text, RecognizerInfo by)
    {
        if (by == null) return "This Windows has no speech recognition. Scroll to move on"; var l = text.Where(char.IsLetter).ToArray(); if (Spoken(text).Length == 0) return "No words to listen for. Scroll to move on";
        string two = by.Culture.TwoLetterISOLanguageName; return two != "ja" && two != "zh" && l.Count(c => c > '\u024F') * 2 > l.Length ? "Voice understands only " + by.Culture.EnglishName.Split(' ')[0] + " here. Scroll to move on" : null;
    }
    static IEnumerable<string> Phrases(string[] w) { for (int i = 0; i == 0 || i < w.Length - 7; i += 7) yield return string.Join(" ", w.Skip(i).Take(14)); }   // each word stands in two of them
    void Tell(RecognitionResult r, double least, bool sure) { if (Heard != null && r != null && r.Confidence >= least) Heard(Follow.Split(r.Text), sure); }
    internal SpeechRecognitionEngine Engine { get { return e; } }
    public void Start() { e.RecognizeAsync(RecognizeMode.Multiple); }
    public void Dispose() { e.RecognizeAsyncCancel(); e.Dispose(); }
}

// The teleprompter that walks along with your voice: the line to say now, the next one below it, and light around it that moves while you speak.
class VoicePrompter : Window
{
    internal class Line { public string[] Words; public int From, To; }   // From, To: which words of the text
    const double W = 640, Side = 44; static VoicePrompter open;   // Side: room for the light
    readonly string words; readonly Follow follow; List<Line> lines; Ear ear; bool closed, over, ready; int shown = -1; string trouble; double loud, size = Settings.Num("prompter.size", 24); readonly Stopwatch clock = Stopwatch.StartNew(); double heardAt;
    readonly TextBlock now = Say(true), next = Say(false), count = UI.Text("", 12, UI.Accent, FontWeights.SemiBold); readonly TextBlock mic = UI.Glyph("\uE720", 14, UI.Grey); readonly StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5), Opacity = 0, IsHitTestVisible = false }; readonly TranslateTransform rise = new TranslateTransform(); readonly Light light = new Light(); readonly Border card; readonly DispatcherTimer beat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
    static TextBlock Say(bool main) { return new TextBlock { TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontFamily = UI.Font, FontWeight = main ? FontWeights.SemiBold : FontWeights.Normal, Foreground = main ? UI.White : UI.Grey, HorizontalAlignment = HorizontalAlignment.Center }; }
    public static void Begin(string words) { Prompter.Shut(); open = new VoicePrompter(words); open.Show(); open.Listen(); }

    internal VoicePrompter(string text)
    {
        words = text; follow = new Follow(text); UI.Overlay(this, true); Title = "Teleprompter"; Width = W + 2 * Side; Left = Scr.Mid - Width / 2; Top = Scr.T;
        Action<string, string, Action> add = (g, tip, act) => { var b = UI.IconButton(g, 12, act, tip); b.Margin = new Thickness(2, 0, 2, 0); tools.Children.Add(b); };
        add("\uE892", "Back to the start", () => Go(0)); add("\uE76B", "Line before", () => Turn(-1)); add("\uE76C", "Next line", () => Turn(1)); add("\uE8E7", "Smaller words", () => Size(-2)); add("\uE8E8", "Bigger words", () => Size(2)); add("\uE70F", "Change the words", () => { Close(); App.Open(new PrompterPanel()); }); add("\uE711", "Close", Close);
        mic.Margin = new Thickness(18, 12, 0, 0); mic.HorizontalAlignment = HorizontalAlignment.Left; mic.VerticalAlignment = VerticalAlignment.Top; count.Margin = new Thickness(0, 12, 18, 0); count.HorizontalAlignment = HorizontalAlignment.Right; count.VerticalAlignment = VerticalAlignment.Top;
        var both = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 0), RenderTransform = rise }; both.Children.Add(now); both.Children.Add(next);
        card = new Border { Background = UI.Black, CornerRadius = new CornerRadius(0, 0, 26, 26), Width = W, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true, Child = new Grid { Children = { both, mic, count, tools } } };
        Content = new Grid { Children = { light, card } }; Size(0);
        MouseEnter += (s, e) => Hover(true); MouseLeave += (s, e) => Hover(false); MouseWheel += (s, e) => Turn(e.Delta > 0 ? -1 : 1);
        beat.Tick += (s, e) => { loud *= .93; light.Step(.033, loud); double t = clock.Elapsed.TotalSeconds; if (t - heardAt > (loud > .2 ? 15 : 6) && !over && Ended) { Close(); return; } if (loud < .02 && !Ended) beat.Stop(); };   // still while nobody speaks
        SourceInitialized += (s, e) => Prompter.Unseen(this); Closed += (s, e) => { closed = true; beat.Stop(); if (open == this) open = null; var old = ear; ear = null; if (old != null) Task.Run(() => old.Dispose()); };
        Loaded += (s, e) => { if (!Motions.Any) return; var t = new TranslateTransform(0, -Height); ((Grid)Content).RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); };
    }
    bool Ended { get { return follow.At > 0 && follow.At >= follow.Said.Length - 5; } }   // the last words are often not heard any more
    void Listen()
    {
        Show_(); Task.Run(() =>
        {
            Ear e = null; string why = null; bool muted = false; try { why = Ear.Deaf(words, Ear.Any) ?? (VoiceNote.Denied ? "Windows keeps the microphone closed: Settings, Privacy, Microphone" : null); if (why == null) { e = new Ear(words, x => x.SetInputToDefaultAudioDevice()); muted = Audio.CaptureMuted; } } catch (Exception x) { App.Log("prompter: " + x.Message); if (e == null) why = "No microphone found. Scroll to move on"; }
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (closed) { if (e != null) e.Dispose(); return; } if (e == null) { trouble = why; Show_(); return; }
                if (muted) trouble = "Your microphone is muted"; ear = e; e.Lost += () => Dispatcher.BeginInvoke(new Action(() => { if (closed) return; trouble = "The microphone is gone. Scroll to move on"; Show_(); }));
                e.Heard += (h, sure) => Dispatcher.BeginInvoke(new Action(() => { if (closed) return; if (muted && trouble != null) { muted = false; trouble = null; Show_(); } if ( follow.Hear(h, clock.Elapsed.TotalSeconds, sure)) { heardAt = clock.Elapsed.TotalSeconds; Show_(); } })); e.Level += v => Dispatcher.BeginInvoke(new Action(() => Loud(v / 100.0)));
                try { e.Start(); ready = true; } catch (Exception x) { App.Log("prompter: " + x.Message); trouble = "The microphone doesn't answer. Scroll to move on"; } Show_();
            }));
        });
    }
    void Loud(double v) { if (closed || !Motions.Any) return; loud = Math.Max(loud, Math.Min(1, v * 2)); if (loud > .06 && !beat.IsEnabled) beat.Start(); }
    void Hover(bool on) { over = on; tools.IsHitTestVisible = on; UI.Animate(tools, OpacityProperty, on ? 1 : 0, 140); UI.Animate(next, OpacityProperty, on ? 0 : 1, 140); }
    void Go(int word) { follow.At = Math.Max(0, Math.Min(follow.Said.Length, word)); heardAt = clock.Elapsed.TotalSeconds; Show_(); }
    void Turn(int by) { int n = Math.Max(0, Math.Min(lines.Count - 1, On(lines, follow.At) + by)); Go(lines[n].From); }
    void Size(double by)
    {
        size = Math.Max(16, Math.Min(44, size + by)); if (by != 0) Settings.Set("prompter.size", size); now.FontSize = size; next.FontSize = Math.Max(13, size * .62); now.MaxWidth = next.MaxWidth = W - 104; now.Height = size * 1.45; next.Height = next.FontSize * 1.6; card.Height = 12 + now.Height + Math.Max(next.Height, 30) + 12; Height = card.Height + Side;
        var face = new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); lines = Lines(words, W - 108, s => new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1).WidthIncludingTrailingWhitespace); light.Shape(new Rect(Side, 0, W, card.Height)); shown = -1; Show_();
    }
    internal static int On(List<Line> lines, int at) { int n = lines.FindIndex(l => at < l.To); return n < 0 ? lines.Count - 1 : n; }
    // the text in lines that fit; a sentence that ends in the second half of a line ends the line, so you breathe where the text does
    internal static List<Line> Lines(string text, double most, Func<string, double> wide)
    {
        var all = new List<Line>(); int at = 0; foreach (var part in text.Split('\n'))
        {
            var row = new List<string>(); int from = at; Action end = () => { if (row.Count == 0) return; if (at > from || all.Count == 0) all.Add(new Line { Words = row.ToArray(), From = from, To = at }); else all[all.Count - 1].Words = all[all.Count - 1].Words.Concat(row).ToArray(); row.Clear(); from = at; };
            foreach (var w in part.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)) { if (row.Count > 0 && wide(string.Join(" ", row) + " " + w) > most) end(); row.Add(w); at += Follow.Split(w).Length; if (Regex.IsMatch(w, "[.!?\u2026][\"\u201D)]*$") && wide(string.Join(" ", row)) > most * .5) end(); } end();
        }
        return all;
    }
    void Show_()
    {
        int n = On(lines, follow.At); var l = lines[n]; now.Inlines.Clear(); int at = l.From; string said = "", left = ""; foreach (var w in l.Words) { at += Follow.Split(w).Length; if (at <= follow.At) said += w + " "; else left += w + " "; }
        if (said != "") now.Inlines.Add(new Run(left == "" ? said.TrimEnd() : said) { Foreground = UI.Grey }); if (left != "") now.Inlines.Add(new Run(left.TrimEnd()));
        next.Text = trouble ?? (n + 1 < lines.Count ? string.Join(" ", lines[n + 1].Words) : ""); count.Text = n + 1 + "/" + lines.Count; mic.Foreground = trouble != null ? UI.B(0xFFFF6961) : ready ? UI.Accent : UI.Grey;
        if (shown >= 0 && n != shown && Motions.Any) rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(n > shown ? size * .9 : -size * .9, 0, TimeSpan.FromMilliseconds(380)) { EasingFunction = Motions.Ease(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = .25 }) }); shown = n; if (Ended) beat.Start();
    }

    // Neon colours that walk round the edge.
    class Light : FrameworkElement
    {
        static readonly Color[] colours = new[] { 0x00F0FF, 0x4D7CFF, 0xB14CFF, 0xFF2BD6, 0xFF9F5A }.Select(App.Color_).ToArray(); Rect box; double t = .6, k;
            public Light() { Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 26, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance }; ClipToBounds = true; Opacity = .8; }
        public void Shape(Rect r) { box = r; InvalidateVisual(); } public void Step(double dt, double loud) { t += dt * (.12 + .5 * loud); k = loud; InvalidateVisual(); }
        protected override void OnRender(DrawingContext g)
        {
            if (box.Width < 10) return; var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(box.Left - box.Width * t, 0), EndPoint = new Point(box.Left - box.Width * t + box.Width * 1.6, 0), SpreadMethod = GradientSpreadMethod.Repeat }; for (int i = 0; i <= colours.Length; i++) b.GradientStops.Add(new GradientStop(colours[i % colours.Length], i / (double)colours.Length)); b.Freeze();
            var e = new StreamGeometry(); using (var c = e.Open()) { c.BeginFigure(new Point(box.Left, -40), false, false); c.LineTo(new Point(box.Left, box.Bottom - 26), true, true); c.ArcTo(new Point(box.Left + 26, box.Bottom), new Size(26, 26), 0, false, SweepDirection.Counterclockwise, true, true); c.LineTo(new Point(box.Right - 26, box.Bottom), true, true); c.ArcTo(new Point(box.Right, box.Bottom - 26), new Size(26, 26), 0, false, SweepDirection.Counterclockwise, true, true); c.LineTo(new Point(box.Right, -40), true, true); } g.DrawGeometry(null, new Pen(b, 16 + 12 * k), e);
        }
    }

    internal static VoicePrompter Picture() { var p = new VoicePrompter("Last year we had a small idea on a rainy afternoon. We wanted a computer that feels like a friend, not like a machine. So we sat down and drew the first window.") { ready = true }; p.follow.At = 14; p.Show_(); p.light.Step(.3, .9); return p; }

    internal static void Test(Action<string, bool> check, string dir)
    {
        const string text = "Good morning everyone, and thank you for coming. Last year we had a small idea on a rainy afternoon.\n\nWe wanted a computer that feels like a friend, not like a machine. So we sat down and drew the first window on paper.";
        { var f = new Follow(text); f.Hear(new[] { "good", "morning", "everyone" }, 1, false); bool walks = f.At == 3; f.Hear(Follow.Split("coming last year we had a small idea on a rainy afternoon"), 1.2, false); bool guess = f.At < 9; f.Hear(Follow.Split("pass me the salt please"), 9, true); bool other = f.At < 9; f.Hear(Follow.Split("computer that feels like a friend"), 12, true); bool skips = f.At == 28; f.Hear(Follow.Split("last year we had a small idea"), 15, true); check("prompter: it walks with the words, waits for guesses and other talk, and follows you ahead and back", walks && guess && other && skips && f.At == 15); }
        { var l = Lines(text + " -", 40, s => s.Length); var all = Follow.Split(text); check("prompter: lines fit, lose no word and end with the sentence", l.All(x => string.Join(" ", x.Words).Length <= 42) && l[0].From == 0 && l[l.Count - 1].To == all.Length && Enumerable.Range(1, l.Count - 1).All(i => l[i].From == l[i - 1].To && l[i].To > l[i].From) && l.Any(x => x.Words[x.Words.Length - 1] == "machine.") && On(l, 0) == 0 && On(l, all.Length) == l.Count - 1); check("prompter: a text without words doesn't stop it", Lines("- !", 40, s => s.Length).Count == 1); }
        {
            const string at = @"Software\G-Notch self-test"; bool ours, others; using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(at)) { Action<string> uses = n => { using (var s = k.CreateSubKey(@"NonPackaged\" + n)) { s.SetValue("LastUsedTimeStart", 5L, Microsoft.Win32.RegistryValueKind.QWord); s.SetValue("LastUsedTimeStop", 0L, Microsoft.Win32.RegistryValueKind.QWord); } }; uses("C:#G.exe"); ours = Privacy.Any(k, 0, "c:#g.exe"); uses("C:#Call.exe"); others = Privacy.Any(k, 0, "c:#g.exe"); }
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(at, false); check("prompter: listening to you is no phone call, another app's call still is", !ours && others);
        }
        if (Ear.Any != null) { var by = Ear.Any; bool en = by.Culture.TwoLetterISOLanguageName == "en"; check("prompter: it says why it can't follow a text", Ear.Deaf("- !", by) != null && Ear.Deaf("one", null) != null && Ear.Deaf("Caf\u00E9, isn't it?", by) == null && (!en || Ear.Deaf("\u0D28\u0D2E\u0D38\u0D4D\u0D15\u0D3E\u0D30\u0D02 all", by) != null)); }
        { var px = System.Windows.Media.Imaging.BitmapSource.Create(4, 4, 96, 96, PixelFormats.Bgr32, null, Enumerable.Repeat((byte)200, 64).ToArray(), 16); var png = new System.Windows.Media.Imaging.PngBitmapEncoder(); png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(px)); var m = new MemoryStream(); png.Save(m); var b = (System.Windows.Media.Imaging.BitmapImage)Walls.Decode(m.ToArray(), 4); var back = new byte[64]; b.CopyPixels(back, 16, 0); check("walls: a picture is whole and lets go of its file; far ones are let go", back[0] == 200 && back[60] == 200 && b.StreamSource.Length == 0 && WallShow.Near(100, 90) == 1 && WallShow.Near(60, 90) == 0 && WallShow.Near(0, 90) == -1 && WallShow.Near(200, 90) == -1); }
        string file = Path.Combine(dir, "prompter.wav"); bool can; using (var v = new SpeechSynthesizer()) { can = Ear.Any != null && Ear.Any.Culture.TwoLetterISOLanguageName == "en" && v.GetInstalledVoices().Any(x => x.Enabled && x.VoiceInfo.Culture.TwoLetterISOLanguageName == "en"); if (can) { v.SelectVoiceByHints(VoiceGender.NotSet, VoiceAge.NotSet, 0, new CultureInfo("en-US")); v.SetOutputToWaveFile(file); v.Speak(text); } }
        if (!can) return; { var f = new Follow(text); int moves = 0; var done = new ManualResetEvent(false); var w = Stopwatch.StartNew(); using (var e = new Ear(text, x => x.SetInputToWaveFile(file))) { double at = 0; e.Heard += (h, sure) => { try { at = Math.Max(at, e.Engine.RecognizerAudioPosition.TotalSeconds); } catch (Exception) { } if (f.Hear(h, at, sure)) moves++; }; e.Engine.RecognizeCompleted += (s, a) => done.Set(); e.Start(); done.WaitOne(30000); } File.Delete(file); check("prompter: a voice reads it aloud and it comes along to the end (" + f.At + " of " + f.Said.Length + " words, " + moves + " steps, " + w.Elapsed.TotalSeconds.ToString("0") + " s)", f.At >= f.Said.Length - 5 && moves > 10); }
    }
}
