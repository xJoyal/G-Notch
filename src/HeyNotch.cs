using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using UIA = System.Windows.Automation;

// "Hey G-Notch, open Chrome": the PC by voice. With Whisper (Ears.cs) if it is there, or else the speech recognition that comes with Windows. On this PC only; nothing is recorded or sent.
static class HeyNotch
{
    static readonly string[] Wakes = { "hey g notch", "hi g notch", "hello g notch", "okay g notch", "hey notch", "hi notch", "hey germu", "hi germu", "hello germu", "okay germu", "hey ger moo", "hi ger moo", "hey jermoo", "g notch" };
    static readonly Regex Woke = new Regex("^(?:(?:hey|hi|hello|okay|ok) )?(?:g[ -]?notch|notch|germu|ger moo|jermoo)\\b[ ,.!]*", RegexOptions.IgnoreCase);
    static SpeechRecognitionEngine ear; static Ears ears; static DateTime woke; static bool fetching; static Grammar order; static int turn; static bool on, awake, free, missed, talking, locked, busy; static int thinks; static DateTime told; static Step asks; static HeyFace face; static readonly DispatcherTimer rest = new DispatcherTimer(), again = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; static SpeechSynthesizer voice;
    public static string State = "Off"; public static event Action Changed;
    static bool Wanted { get { return Settings.Enabled && Settings.Bool("voice.on", false) && !locked && !Soak.On; } }

    public static void Start()
    {
        rest.Tick += (s, e) => { if (!busy) Rest(); }; again.Tick += (s, e) => { again.Stop(); if (on && ear == null && ears == null) Open(); };
        free = Settings.Bool("voice.free", false) && Settings.Bool("voice.on", false); Settings.Changed += Sync; AppCatalog.Came += () => { if (on && ear != null) Open(); };   // new apps have names to be called by
        Microsoft.Win32.SystemEvents.SessionSwitch += (s, e) => App.UI.BeginInvoke(new Action(() => { if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true; else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false; Sync(); }));   // deaf while the PC is locked
        Sync();
    }
    static void Sync() { if (on == Wanted) return; on = Wanted; if (on) Open(); else { again.Stop(); if (!locked) free = false; Pilot.Stop(); Rest(); Shut(); Tell("Off"); } }
    static void Tell(string s) { if (State == s) return; State = s; if (Changed != null) Changed(); }
    static void Shut() { turn++; var old = ear; ear = null; order = null; if (ears != null) { ears.Dispose(); ears = null; Task.Run(() => { Whisper.Stop(); Tongue.Stop(); }); } if (old != null) Task.Run(() => { try { old.RecognizeAsyncCancel(); old.Dispose(); } catch (Exception e) { App.Log("voice: " + e.Message); } }); }
    // Whisper's words. Only what is said to it: after its name, or while it listens
    static void OpenEars(int my)
    {
        Action<Action> ui = a => App.UI.BeginInvoke(new Action(() => { if (my == turn) a(); })); var e = new Ears();
        e.Named = () => ui(() => { if (talking && !Named(saying)) Hush(false); if (!Deaf) { missed = false; awake = true; woke = DateTime.UtcNow; App.Log("voice: its name" + (Native.IdleSeconds() > 120 ? ", with nobody at the PC" : "")); Show("Listening\u2026", "Say what to do", Mood.Tilt, 8); } else e.Listen(false); });
        e.Live = t => ui(() => { t = Mine(t); if (awake && !Deaf && !Stays && (DateTime.UtcNow - woke).TotalSeconds > 20) Rest(); else if (awake && !Deaf && t.Length > 0) Show(t, Wants, Mood.Tilt, 8, true); });
        e.Over = t => (bool)App.UI.Invoke(new Func<bool>(() => talking)) ? (int)App.UI.Invoke(new Func<int>(() => Over(saying, t))) : 0; e.Over_ = stop => ui(() => Hush(stop));
        e.Done = t => ui(() => { if (!awake || Deaf) return; t = Mine(t); hushed = DateTime.MinValue; if (App.Tracing) App.Log("voice: " + t); if (Clean(t).Length > 0) Run(t); });
        e.Known = t => (bool)App.UI.Invoke(new Func<bool>(() => Known(Clean(Tongue.Meaning(t)))));
        e.Hushed = () => ui(Rest); e.Playing = () => !Settings.Bool("voice.songs", false) && Audio.Sounding(); var open = DockBar.OpenWindows().Values.Distinct().ToList();
        JumpList.Sta("voice", () => { var use = new[] { "AI", "Internet", "Media", "Work" }; var all = open.Select(DockBar.NameOf).Concat(AppCatalog.All().Where(a => use.Contains(a.Group)).OrderBy(a => Array.IndexOf(use, a.Group)).Select(a => a.Name)).Where(n => n.Length < 25).Distinct().Take(24).ToList(); Whisper.Apps = "Open " + string.Join(", ", all.DefaultIfEmpty("Chrome")) + "."; Whisper.Names = "Apps: " + string.Join(", ", all) + ". Hey G-Notch, open " + string.Join(". Open ", all.Take(5).DefaultIfEmpty("Chrome")) + ". "; });   // in whole orders: "open Claude" is then not heard as "open clock"
        if (App.Tracing) e.Trace = App.Log; e.Level = k => { if (awake) ui(() => { if (face != null) face.Loud(k); }); };
        e.Lost = () => ui(() => { Shut(); Rest(); Tell("The microphone is gone"); again.Start(); });
        Task.Run(() => { string why = VoiceNote.Denied ? "Windows keeps the microphone closed: Settings, Privacy, Microphone" : null; try { if (why == null) e.Open(null); } catch (Exception x) { App.Log("voice: " + x.Message); why = x.Message; } App.UI.BeginInvoke(new Action(() => { if (my != turn || !on || why != null) { e.Dispose(); if (my == turn && on) { Tell(why); again.Start(); } return; } ears = e; Ready(); })); });
    }
    // an order without words of your own in it. Those are heard by the better model
    // word for word one of its own orders, after the name, and nothing is lost by it: the odd name makes Whisper unsure of the whole sentence, but in the tests these were always right. Apps are not: Clock was heard as Claude
    internal static bool Sure(string rest) { string low = Clean(rest); return Said.Contains(low) && !Regex.IsMatch(low, "^(close|shut|restart|sleep|sign|lock|cut|yes|no)"); }
    static string Wants { get { return asks == null ? "Listening" : Hint(asks); } }
    static string Hint(Step s) { return s.Like ?? "Say yes or no"; }
    // the answer to "How long?" or "What time?", as the order it completes; null when it is none. In any of the languages
    static string Whole_(string order, string starts, string said) { string full = Clean(Tongue.Meaning(order + Regex.Replace(said.Trim(), "^(?:for|at|about|make it|let's say) ", "", RegexOptions.IgnoreCase))); var l = Steps(full); return l != null && l.Count == 1 && l[0].Says.StartsWith(starts) ? full : null; }
    static string Lasting(string said) { return Whole_("timer ", "Start a timer", said); }
    static string Ringing(string said) { return Whole_("set an alarm for ", "Alarm at ", said); }
    static string Minding(string said) { string x = Regex.Replace(Clean(said), "^(?:remind me )?(?:to|about|that) ", ""); return x.Length < 3 || Answer.IsMatch(x) || x == "nothing" ? null : "remind me to " + x; }
    static bool Known(string low) { return low.Length > 0 && (Numbers.On && Numbers.Said(low, true) > 0 || !Regex.IsMatch(low, "^(type|write|dictate|note|remind|search|look|google|find|play .|youtube|translate|click|tap|select|press)") && (asks != null && (Regex.IsMatch(low, "^(yes|no|yeah|okay|cancel)$") || asks.Then != null && asks.Then(low) != null) || Regex.IsMatch(low, "^(stop listening|never ?mind|cancel|thank you|thanks)$") || Ends.IsMatch(low) || Begins.IsMatch(low) || Stays && low == "stop" || (Steps(low) ?? Nearly(low)) != null)); }
    static bool Deaf { get { return !on || talking || busy || Scribe.On || Application.Current.Windows.OfType<VoicePrompter>().Any(); } }
    // the name as Whisper writes it: "Hey, G-Notch", "AG notch", "Hey Gnoch"
    static readonly Regex Name = new Regex(@"\b(?:(?:hey|hi|hello|okay|ok|hay|a) )?(?:(?:a?g|ge|gee|ji|jee|j|d) ?)?(?:notch|noch|natch|nach|knotch)\b|\bg ?nosh\b|\b(?:(?:hey|hi|hello|okay|ok|hay|a) )?(?:g[eiau]?n[oa]t?ch|germ[uo]|germoo|jermoo|jermu|ger moo)\b|\b(?:hey|hi|hello|okay|ok|hay) (?:g ?(?:not|nut|knot|note|nudge)|german|gemu)\b", RegexOptions.IgnoreCase);
    static string Loose(string t) { return Regex.Replace(t.Replace("-", " "), @"([A-Za-z])[,.!?](?=\s)", "$1 ").Replace("  ", " "); }
    internal static bool Named(string t) { return Name.IsMatch(Loose(t)) || Yours(t).Length > 0; }
    // names of your own, "computer" or "hey jarvis": as they are written, or as they sound. The piece of the sentence that is one, or ""
    internal static string Calls = null; static string[] Own { get { return Read(Calls ?? Settings.Get("voice.names", "")); } }
    internal static string[] Read(string s) { return s.Split(',', ';', '\n').Select(x => Regex.Replace(x, @"\s+", " ").Trim()).Where(x => Fits(x) == null).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray(); }
    // null: it can be a name, else why not
    internal static string Fits(string x) { return x.Count(char.IsLetter) < 4 ? "At least four letters, or it wakes by accident" : x.Length > 30 || x.Split(' ').Length > 4 ? "Four words at most" : Said.Contains(Plain(x)) || Verbs.Contains(Plain(x)) || Free.Contains(Plain(x)) ? "That is an order already" : null; }
    static string Yours(string t)
    {
        var own = Own; if (own.Length == 0) return ""; t = Loose(t); var w = Regex.Matches(t, @"[\p{L}\p{M}\p{N}']+").Cast<Match>().ToList();
        foreach (string x in own)
        {
            int n = x.Split(' ').Length; string low = x.ToLowerInvariant(), sound = Sound(x); for (int i = 0; i + n <= w.Count; i++) { int a = w[i].Index, b = w[i + n - 1].Index + w[i + n - 1].Length; string part = string.Join(" ", w.Skip(i).Take(n).Select(m => m.Value.ToLowerInvariant())); if (part != low && !(sound.Length >= 4 && Sound(part) == sound)) continue; if (i > 0 && Regex.IsMatch(w[i - 1].Value, "^(hey|hi|hello|okay|ok)$", RegexOptions.IgnoreCase)) a = w[i - 1].Index; return t.Substring(a, b - a); }
        }
        return "";
    }
    // what comes after the name
    internal static string Rest(string t) { string own = Yours(t); if (own.Length > 0 && !Name.IsMatch(Loose(t))) { string l = Loose(t); return l.Substring(l.IndexOf(own, StringComparison.Ordinal) + own.Length).Trim(' ', ',', '.', '!', '?', '-'); } var m = Name.Match(Loose(t)); return (m.Success ? Loose(t).Substring(m.Index + m.Length) : t).Trim(' ', ',', '.', '!', '?', '-'); }
    static void Open()
    {
        Shut(); int my = turn; if (Whisper.Here) { OpenEars(my); return; } JumpList.Sta("voice", () =>
        {
            var names = AppCatalog.All().SelectMany(a => Names(a.Name)).ToList(); Task.Run(() =>
            {
                SpeechRecognitionEngine e = null; string why = null; Grammar o = null;
                try
                {
                    why = VoiceNote.Denied ? "Windows keeps the microphone closed: Settings, Privacy, Microphone" : English == null ? "Windows has no English speech recognition here" : null;
                    if (why == null) { e = Ears.Engine(English); Teach(e, names, out o); e.SetInputToDefaultAudioDevice(); }
                }
                catch (Exception x) { App.Log("voice: " + x.Message); why = "No microphone found"; }
                App.UI.BeginInvoke(new Action(() =>
                {
                    if (my != turn || !on || why != null) { if (e != null) e.Dispose(); if (my == turn && on) { Tell(why); again.Start(); } return; }
                    e.SpeechRecognized += (s, a) => { string g = a.Result.Grammar.Name, t = a.Result.Text; double c = a.Result.Confidence; App.UI.BeginInvoke(new Action(() => { if (my == turn) Heard(g, t, c); })); };
                    e.SpeechHypothesized += (s, a) => { string g = a.Result.Grammar == null ? "" : a.Result.Grammar.Name, t = a.Result.Text; if (awake) App.UI.BeginInvoke(new Action(() => { if (my == turn) Hears(g, t); })); };
                    e.SpeechRecognitionRejected += (s, a) => { string t = a.Result == null ? "" : a.Result.Text; double c = a.Result == null ? 0 : a.Result.Confidence; if (awake) App.UI.BeginInvoke(new Action(() => { if (my == turn) Lost(t, c); })); };
                    e.AudioLevelUpdated += (s, a) => { if (awake) App.UI.BeginInvoke(new Action(() => { if (face != null) face.Loud(a.AudioLevel / 100.0); })); };
                    e.RecognizeCompleted += (s, a) => App.UI.BeginInvoke(new Action(() => { if (my != turn) return; Shut(); Tell("The microphone is gone"); again.Start(); }));
                    try { e.RecognizeAsync(RecognizeMode.Multiple); ear = e; order = o; if (awake) order.Enabled = true; Ready(); } catch (Exception x) { App.Log("voice: " + x.Message); e.Dispose(); Tell("The microphone doesn't answer"); again.Start(); }
                }));
            });
        });
    }
    internal static RecognizerInfo English { get { return SpeechRecognitionEngine.InstalledRecognizers().Where(r => r.Culture.TwoLetterISOLanguageName == "en").OrderByDescending(r => r.Culture.Equals(CultureInfo.CurrentUICulture)).FirstOrDefault(); } }

    // ---- what it listens for: the name, alone or with an order behind it. Orders without the name only once it is awake. No free speech beside them: it takes the orders away ("open Chrome" became "up in crown") ----
    static readonly string[] Said = { "new tab", "close tab", "close this tab", "next tab", "previous tab", "reopen tab", "new window", "refresh", "go back", "go forward", "scroll down", "scroll up", "scroll to the top", "scroll to the bottom", "zoom in", "zoom out", "copy", "copy that", "paste", "cut", "undo", "redo", "select all", "save", "save this", "print", "new line", "minimize", "maximize", "restore", "close this window", "close window", "close this", "switch window", "show desktop", "full screen", "left half", "right half", "lock the pc", "lock", "take a screenshot", "screenshot", "play", "pause", "play music", "pause music", "next song", "previous song", "skip", "volume up", "volume down", "louder", "quieter", "mute", "unmute", "brightness up", "brightness down", "brighter", "darker", "dark mode", "light mode", "shut down", "restart", "sleep", "sign out", "what time is it", "what is the date", "what can you do", "stop listening", "never mind", "cancel", "thank you", "yes", "no", "task manager", "start a focus timer", "stop timer", "my day", "news", "calendar", "keep awake", "will it rain" };
    static readonly string[] Free = { "search for", "search", "google", "look up", "search youtube for", "youtube", "type", "write", "click", "click on", "press", "remind me to", "note", "timer for", "set a timer for", "set volume to", "volume", "set brightness to", "brightness", "alarm", "play", "define", "wiki", "translate" };
    static readonly string[] Verbs = { "open", "launch", "start", "close", "switch to", "go to", "show", "minimize", "maximize" };
    static readonly Dictionary<string, string> Webs = new Dictionary<string, string> { { "youtube", "https://www.youtube.com" }, { "gmail", "https://mail.google.com" }, { "google", "https://www.google.com" }, { "google maps", "https://www.google.com/maps" }, { "google drive", "https://drive.google.com" }, { "whatsapp", "https://web.whatsapp.com" }, { "instagram", "https://www.instagram.com" }, { "facebook", "https://www.facebook.com" }, { "chat g p t", "https://chatgpt.com" }, { "chatgpt", "https://chatgpt.com" }, { "gemini", "https://gemini.google.com" }, { "claude", "https://claude.ai" }, { "github", "https://github.com" }, { "netflix", "https://www.netflix.com" }, { "amazon", "https://www.amazon.com" }, { "reddit", "https://www.reddit.com" }, { "linkedin", "https://www.linkedin.com" }, { "wikipedia", "https://www.wikipedia.org" }, { "spotify", "https://open.spotify.com" }, { "twitter", "https://x.com" } };
    static readonly Dictionary<string, Func<string>> Places = new Dictionary<string, Func<string>> { { "downloads", () => Native.Downloads }, { "documents", () => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }, { "pictures", () => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }, { "music folder", () => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) }, { "videos", () => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) }, { "desktop folder", () => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }, { "this pc", () => "shell:MyComputerFolder" }, { "recycle bin", () => "shell:RecycleBinFolder" } };
    internal static void Teach(SpeechRecognitionEngine e, IEnumerable<string> names, out Grammar order)
    {
        var c = e.RecognizerInfo.Culture; var things = names.Concat(Webs.Keys).Concat(Places.Keys).Concat(new[] { "file explorer", "settings", "chrome", "control center" }).Distinct().Take(1500).ToArray();
        Func<GrammarBuilder> orders = () => { var all = new Choices(Said); var a = new GrammarBuilder(new Choices(Verbs)); a.Append(new GrammarBuilder(new Choices("my", "the")), 0, 1); a.Append(new Choices(things)); all.Add(a); var b = new GrammarBuilder(new Choices(Free)); b.AppendDictation(); all.Add(b); return new GrammarBuilder(all); };
        var wake = new GrammarBuilder(new Choices(Wakes.Concat(Own).ToArray())) { Culture = c }; wake.Append(orders(), 0, 1); e.LoadGrammar(new Grammar(wake) { Name = "wake", Priority = 1 });
        try { e.UpdateRecognizerSetting("CFGConfidenceRejectionThreshold", 20); } catch (Exception x) { App.Log("voice: " + x.Message); }   // Windows drops what it is less than 60% sure of, and few real voices get there; Heard has limits of its own
        var alone = new GrammarBuilder { Culture = c }; alone.Append(orders()); order = new Grammar(alone) { Name = "order", Enabled = false }; e.LoadGrammar(order);
        e.EndSilenceTimeout = TimeSpan.FromMilliseconds(400); e.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(700); e.BabbleTimeout = TimeSpan.Zero; e.InitialSilenceTimeout = TimeSpan.Zero;
    }
    // how an app is called: its whole name, and without its maker in front
    internal static IEnumerable<string> Names(string app)
    {
        string s = Plain(app); if (s.Length < 2 || s.Length > 40) yield break; yield return s; string t = Regex.Replace(s, "^(google|microsoft|adobe|mozilla) (?=.{3})", ""); if (t != s) yield return t;
    }
    internal static string Plain(string s) { return Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("++", " plus plus").Replace("&", " and "), @"\([^)]*\)|[^a-z0-9 ]+", " "), @"\s+", " ").Trim(); }

    // ---- heard ----
    static void Heard(string by, string text, double sure)
    {
        if (!on || talking || busy || Application.Current.Windows.OfType<VoicePrompter>().Any()) return; if (App.Tracing) App.Log("voice: " + by + " " + sure.ToString("0.00", CultureInfo.InvariantCulture) + " " + text);
        if (by == "wake") { string rest_ = Woke.IsMatch(text) ? Woke.Replace(text, "", 1) : Rest(text); if (sure < (rest_.Length == 0 ? .5 : .55)) return; if (rest_.Length == 0) Wake(); else Run(rest_); }
        else if (awake) { if (sure >= Least) Run(text); else Lost(text, sure); }
    }
    const double Least = .3;
    // your words in the notch while you say them; it doesn't fall asleep in the middle of a sentence
    static void Hears(string by, string text)
    {
        if (!awake || talking || busy) return; if (by == "wake") text = Woke.Replace(text, "", 1); if (text.Length == 0) return; Show(char.ToUpperInvariant(text[0]) + text.Substring(1) + "\u2026", Wants, Mood.Tilt, 5, true);
    }
    static void Lost(string text, double sure) { if (!awake || talking || busy || asks != null || text.Length == 0) return; App.Log("voice: not understood, " + (int)(sure * 100) + "% sure"); Show("I didn't catch that", "Say it once more", Mood.Surprised, 6); }
    // ---- hands-free: it goes on listening, without its name, until it is told to stop ----
    const string Hf = "(?:hands?[ -]?(?:free|three)|hand[ -]?s ?free|free[ -]?fall|free[ -]?form|sky ?dive)(?: mode)?";
    static readonly Regex Begins = new Regex("^(?:(?:turn on|turn|switch on|start|enable|unable|able|an able|in able|activate|open|go|go to|enter|put on|use) (?:the |to )?)?" + Hf + "(?: on)?$|^(?:keep|stay) listening$|^stay with me$"), Ends = new Regex("^(?:turn off|switch off|stop|end|close|exit|leave|disable|quit) (?:the )?" + Hf + "$|^" + Hf + " (?:off|stop)$|^(?:you can )?stop listening$|^go to sleep$|^that's all$");
    public static bool HandsFree { get { return free; } }
    static bool Stays { get { return free || Pilot.Busy || thinks > 0; } }
    static bool Speaking { get { return ears != null && ears.Hearing; } }   // you, right now: nothing takes the notch or your words away
    static void Ready() { if (Stays) { ears_(true); awake = true; if (order != null) order.Enabled = true; } Tell(free ? "Hands-free: listening until you say \u201Cstop listening\u201D" : "Listening for \u201CHey G-Notch\u201D"); }
    static void ears_(bool stay) { if (ears == null) return; ears.Stay = stay; if (stay) ears.Listen(true); }
    public static void Hold(bool yes)
    {
        free = yes; Settings.Set("voice.free", yes ? "1" : "0"); missed = false; if (yes && !Settings.Bool("voice.on", false)) Settings.Set("voice.on", "1"); if (!yes) { Pilot.Stop(); ears_(false); Awake_(false); }
        if (on) Ready(); if (Changed != null) Changed(); Show(yes ? "Hands-free is on" : "Hands-free is off", yes ? "Say \u201Cstop listening\u201D to end it" : "Say \u201CHey G-Notch\u201D to call me", Mood.Happy, yes ? 4 : 2.5); if (yes) woke = DateTime.UtcNow;
        if (yes && Router.On && (Settings.Get("ai.screen", "").Length == 0 || Pilot.On && Settings.Get("ai.eyes", "").Length == 0)) Offer();
    }
    // once: what is on the screen goes to somebody else's computer, so that is a yes of its own
    static async void Offer() { await Task.Delay(2500); if (!free || asks != null) return; string host = new Uri(Router.Address).Host; bool yes = Pilot.On || await Ask("May your AI read the window in front, to click and type for you? What stands in it goes to " + host); if (free && !Pilot.On) Settings.Set("ai.screen", yes ? "1" : "0"); if (!free || !yes || Settings.Get("ai.eyes", "").Length > 0) return; bool eyes = await Ask("May it also see a picture of that window, for what has no text? It goes to " + host); if (free) Settings.Set("ai.eyes", eyes ? "1" : "0"); }
    // the pilot's words, questions and orders
    internal static void Tells(string big, string small, Mood m) { if (asks == null && !Speaking) Show(big, small, m, 60); }
    internal static async void Finished(string says, string goal, Mood m)
    {
        for (int i = 0; i < 120 && on && (asks != null && i < 100 || Speaking && i < 40); i++) await Task.Delay(250); if (!on) return;   // you are speaking, or another task has asked you something: it waits with its answer
        ears_(Stays); woke = DateTime.UtcNow; Awake_(true); if (says.Length == 0) { Show("Okay", "", Mood.Idle, .8); return; } Show(says, goal, m, Math.Min(18, 4 + says.Length / 14.0)); Aloud(says);
    }
    internal static Task<bool> Ask(string what)
    {
        var said = new TaskCompletionSource<bool>(); Drop(); asks = new Step { Says = what, Ask = true, Act = () => said.TrySetResult(true), No = () => said.TrySetResult(false) }; ears_(Stays); Awake_(true); Show(what + "?", "Say yes or no", Mood.Surprised, 25); Aloud(what + "?"); return said.Task;
    }
    static void Drop() { var a = asks; asks = null; if (a != null && a.No != null) a.No(); }
    internal static async Task<string> Order(string low)
    {
        var steps = Steps(low); if (steps == null) return "G-Notch doesn't know this order"; foreach (var s in steps) { if (s.Ask && !await Ask(s.Says)) return "the user said no"; string bad = await Perform(s); if (bad != null) return bad; if (s != steps.Last()) await Task.Delay(s.Opens ? 1500 : 350); } return null;
    }
    public static void Wake() { Drop(); missed = false; Awake_(true); Show("Listening\u2026", "Say what to do", Mood.Tilt, 8); }
    static void Awake_(bool yes) { yes |= Stays; awake = yes; if (order != null) order.Enabled = yes; if (ears != null) { if (!Stays || !ears.Hearing) ears.Skip(); ears.Listen(yes); } }
    static void Rest() { Drop(); rest.Stop(); if (free && on && !locked && !Pilot.Busy && thinks == 0) { Rests(); return; } face = null; if (!Stays) Awake_(false); }
    // hands-free: it stays in the notch, lying still, until it is told to stop
    internal static void Rests() { if (!on || locked) return; if (face == null) face = new HeyFace(); face.Say("Listening", "Say \u201Cstop listening\u201D to end it", Mood.Idle); face.Calm = true; Osd.Play(face, 86400000); }
    internal static bool Calm { get { return free && face != null && face.Calm; } }
    static void Show(string big, string small, Mood mood, double seconds, bool live = false) { if (face == null) face = new HeyFace(); face.Calm = false; face.Say(big, small, mood, live); rest.Stop(); rest.Interval = TimeSpan.FromSeconds(seconds); rest.Start(); Osd.Play(face, (int)(seconds * 1000) + 400); told = DateTime.UtcNow; }
    // an answer that takes long: says who is slow, and for how many seconds, so that it does not look stuck
    internal static async void Waits(Task answer, string small, Func<bool> still)
    {
        for (int s = 1; ; s++) { await Task.Delay(1000); if (answer.IsCompleted || !still()) return; string say = Router.Slow(Router.Name_, s); int n = Pilot.Count + thinks; if (say == null || asks != null || busy || talking || Speaking || (DateTime.UtcNow - told).TotalSeconds < 2.5) continue; Show(say, n > 1 ? n + " tasks at once" : small, Mood.Tilt, 5, true); told = DateTime.MinValue; }
    }
    // dictation shows itself in the same place
    internal static void Writes(string big, string small, Mood m, double seconds, bool live = false) { Show(big, small, m, seconds, live); }
    internal static void Loud(double k) { if (face != null) face.Loud(k); }
    internal static void Free_() { if (on) { if (ears != null) ears.Skip(); } else Task.Run(() => { Whisper.Stop(); Tongue.Stop(); }); }
    // ---- you speak while it speaks: it stops and listens. It knows what it is saying, so words that are not in there are yours ----
    static string saying = ""; static DateTime hushed;
    static readonly Regex Quiet_ = new Regex("^(stop|wait|enough|quiet|silence|cancel|shut|pause|okay|ok)$"), Yes_ = new Regex("^(yes|yeah|yep|sure|no|nope|okay|ok)$");
    static List<string> Bits(string s) { return Regex.Matches(s.ToLowerInvariant().Replace("\u2019", "'"), @"[\p{L}\p{M}']+").Cast<Match>().Select(m => m.Value).ToList(); }
    // the same word, also when it was misheard a little
    static bool Near(string a, string b)
    {
        if (a == b) return true; int most = (Math.Min(a.Length, b.Length) - 1) / 4; if (Math.Abs(a.Length - b.Length) > most) return false; var d = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++) { int left = d[0]; d[0] = i; for (int j = 1; j <= b.Length; j++) { int up = d[j]; d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), left + (a[i - 1] == b[j - 1] ? 0 : 1)); left = up; } } return d[b.Length] <= most;
    }
    // what you said, without what it was saying before that
    internal static string Unsaid(string said, string heard)
    {
        var s = Bits(said).Distinct().ToList(); var h = Bits(heard); var own = h.Select(w => s.Any(x => Near(x, w))).ToList(); for (int i = 0; i < h.Count; i++) if (!own[i] && (i == h.Count - 1 || own.Skip(i + 1).Take(3).Any(o => !o) || Quiet_.IsMatch(h[i]))) return string.Join(" ", h.Skip(i)); return "";
    }
    internal static int Over(string said, string heard)
    {
        string mine = Unsaid(said, heard); if (mine.Length == 0) return 0; var s = Bits(said); var w = Bits(mine).Where(x => !s.Any(y => Near(y, x))).ToList(); if (w.Any(x => Quiet_.IsMatch(x)) && !(asks != null && w.Any(x => Yes_.IsMatch(x)))) return 1; if (asks != null && w.Any(x => Yes_.IsMatch(x))) return 2;
        if (!mine.Contains(" ") && mine.Length > 2 && Bits(heard).Count > 1 && s.Any(y => y.StartsWith(mine.Substring(0, 3)))) return 0;   /* its own word, cut off in the middle: "recogni" is heard as "record", and that is an order */
        if (Named(heard) && !Named(said) || Steps(Clean(mine)) != null) return 2; if (w.Count > 1 && w.Count == Bits(heard).Count && w.All(x => x.Length > 3)) return 1;   /* not one word of its own: you, but too mixed up with its voice to act on. It is quiet, and you say it again */ int row = 0, best = 0; foreach (string x in Bits(mine)) { row = s.Any(y => Near(y, x)) ? 0 : row + 1; best = Math.Max(best, row); } return best >= (said.Any(char.IsDigit) ? 5 : 3) ? 3 : 0;   // numbers are written one way and spoken another
    }
    static string Mine(string t) { return (DateTime.UtcNow - hushed).TotalSeconds < 15 ? Unsaid(saying, t) : t; }
    static void Hush(bool stop)
    {
        if (!talking) return; talking = false; hushed = stop ? DateTime.MinValue : DateTime.UtcNow; try { voice.SpeakAsyncCancelAll(); } catch (Exception e) { App.Log("voice: " + e.Message); } if (ears != null) ears.Own = false;
        awake = true; woke = DateTime.UtcNow; Show(stop ? "Okay" : "Listening\u2026", "Say what to do", stop ? Mood.Happy : Mood.Tilt, 8);
    }
    // deaf until its last words are understood too, or it would answer itself. With Whisper it hears you over them; not over a song, whose words would be yours to it
    static void Aloud(string s)
    {
        if (!Settings.Bool("voice.say", false)) return; try { if (voice == null) { var v = new SpeechSynthesizer(); v.SetOutputToDefaultAudioDevice(); v.SpeakCompleted += async (o, e) => { await Task.Delay(900); if (v.State == SynthesizerState.Ready) App.UI.BeginInvoke(new Action(() => { if (!talking) return; talking = false; if (ears != null && ears.Own) { ears.Own = false; ears.Skip(); } })); }; voice = v; } voice.SpeakAsyncCancelAll(); bool song = !talking && Audio.Sounding(); saying = s; talking = true; if (ears != null) ears.Own = !song; voice.SpeakAsync(s); }
        catch (Exception e) { talking = false; App.Log("voice: " + e.Message); }
    }
    // while it writes: these end that at once, and then count themselves
    static readonly Regex Breaks = new Regex("^(stop|wait|cancel|never ?mind|clear|delete|erase|undo|remove|replace|no)\\b");
    // while a task is under way: words that change it. Everything else is a task of its own, beside it
    static readonly Regex Adds = new Regex("^(no|nope|not|wait|actually|instead|rather|and then|then|and (save|send|close|make|add|put|change)|i mean|i meant|make (it|that)|change (it|that)|the (other|first|second|third|last) one|shorter|longer)\\b"), Aside = new Regex("^((and|also|meanwhile|now|in the meantime|in the mean time|at the same time|while (you|it) (do|does|is doing|are doing) (that|this|it)) )+"), Answer = new Regex("^(yes|yeah|yep|sure|do it|confirm|okay|ok|no|nope|don't|do not|cancel|stop|never ?mind)\\b");
    internal static async void Run(string text)
    {
        if (Scribe.On) return; heard = text; string low = Clean(Tongue.Meaning(text)); if (low.Length == 0) return; if (Ends.IsMatch(low) && Stays) { Drop(); Hold(false); return; }
        if (Person.Busy && Breaks.IsMatch(low)) { Person.Halt(); if (!Pilot.Busy && low.StartsWith("stop")) return; }
        if (Pilot.Busy && Regex.IsMatch(low, "^(stop|stop it|stop that|cancel|cancel that|never ?mind)$")) { Drop(); Pilot.Stop(); ears_(free); Awake_(true); Show("Stopped", text, Mood.Idle, 3); return; }
        var before = asks; if (before == null && Pilot.Busy) { if (Adds.IsMatch(low)) { Pilot.Add(text); Show("I\u2019ll add that", text, Mood.Tilt, 20); return; } low = Aside.Replace(low, ""); if (low.Length == 0) return; }
        if (before != null && before.Then != null) { string full = before.Then(text); if (full != null) { asks = null; Run(full); return; } }
        if (before != null && !Answer.IsMatch(low) && Steps(low) != null) { asks = null; if (before.No != null) before.No(); before = null; }   /* another order instead of an answer: that is a no, and the order counts */ asks = null;
        if (before != null) { if (before.Then == null && Regex.IsMatch(low, "^(yes|yeah|yep|sure|do it|confirm|okay|ok)$")) { before.Act(); Show(before.No == null ? before.Says : "Okay", text, Mood.Happy, 2.5); } else { if (before.No != null) before.No(); else Show("Left alone", text, Mood.Idle, 2.5); } Awake_(false); return; }
        if (Regex.IsMatch(low, "^(stop listening|never ?mind|cancel|thank you|thanks|that's all|go to sleep|nothing|no)$")) { Show(low.StartsWith("thank") ? "You're welcome" : "Okay", text, Mood.Happy, 1.6); Awake_(false); return; }
        if (Begins.IsMatch(low)) { Hold(true); return; }
        var steps = Pilot.On && Pilot.Mine(low) ? null : Steps(low) ?? Nearly(low); if (steps == null && Pilot.On) { ears_(true); Pilot.Go(text); return; } if (steps == null && Router.On)
        {
            int my = turn; thinks++; ears_(true); Show("Thinking\u2026", text, Mood.Tilt, 27); Router.Reply r = null; string why = null; try { var ask = Router.Ask(text); Waits(ask, text, () => my == turn && on); r = await ask; } catch (Exception e) { why = Router.Why(e); } finally { thinks--; }
            for (int i = 0; i < 40 && Speaking; i++) await Task.Delay(250); if (my != turn || !on) return; ears_(Stays); missed = false; if (r != null && r.Do.Length > 0) { low = Clean(r.Do); steps = Steps(low) ?? Nearly(low); if (steps != null && r.Say.Length > 0) Aloud(r.Say); }
            if (steps == null) { string say = why ?? (r.Say.Length > 0 ? r.Say : "I don't know how to do that yet"); Awake_(why == null); Show(say, text, why == null ? Mood.Happy : Mood.Surprised, Math.Min(18, 4 + say.Length / 14.0)); Aloud(say); return; }
        }
        if (steps == null && free) { Show("I don't know how to do that yet", "\u201C" + text + "\u201D", Mood.Idle, 2.5); return; }   /* talk in the room: no fuss about it */ if (steps == null) { bool twice = missed; missed = !twice; Awake_(!twice); Show("I don't know how to do that yet", "\u201C" + text + "\u201D", Mood.Surprised, twice ? 2.5 : 6); if (twice) return; Aloud("I don't know how to do that yet"); return; }
        bool shares = Pilot.Busy || free; if (shares) { Pilot.Apart(); await Pilot.Hands.WaitAsync(); } /* never in the middle of what another task types */ missed = false; busy = true; try
        {
            foreach (var s in steps)
            {
                if (s.Ask) { asks = s; Awake_(true); Show(s.Says + "?", Hint(s), Mood.Surprised, 8); Aloud(s.Says + "?"); return; }
                IntPtr was = Native.InFront(); Show(s.Says, text, Mood.Happy, 6); bool hand = s.Hand != null; busy = !hand; string bad = await Perform(s); busy = true; if (Person.Halted && hand) { if (bad != null) Show("Stopped", text, Mood.Idle, 3); return; } if (bad != null) { Show(bad, text, Mood.Surprised, 5); Aloud(bad); return; } if (s == steps.Last()) break;
                if (s.Opens) for (int i = 0; i < 60 && Native.InFront() == was; i++) await Task.Delay(100); await Task.Delay(s.Opens ? 700 : 350);   // the next step belongs to what came up
            }
            woke = DateTime.UtcNow; Awake_(true); Aloud(steps.Last().Says);
        }
        catch (Exception e) { App.Log("voice: " + e.Message); Show("That did not work", text, Mood.Surprised, 4); }
        finally { busy = false; if (shares) Pilot.Hands.Release(); }
    }

    // ---- what the words mean ----
    internal class Step { public string Says; public Action Act, No; public Func<string> Hand; /* the same as a person would do it, for hands-free; not on the UI thread, and it tells what went wrong */ public bool Ask, Opens; public string Like; public Func<string, string> Then; /* a question that wants more than yes: makes the order out of the answer */ }
    static async Task<string> Perform(Step s) { if (s.Hand == null || s.Act != null && !Person.On) { s.Act(); return null; } string bad = await Task.Run(() => Person.Do(s.Hand)); if (bad == null || Person.Halted || s.Act == null || bad == Person.Wall && !s.Opens /* the direct way ends there too, and nobody would know */) return bad; App.Log("person: " + bad + ", so the direct way"); s.Act(); return null; }
    static Step By(Step s, Func<string> hand) { s.Hand = hand; return s; }
    static Step Do(string says, Action act) { return new Step { Says = says, Act = act }; }
    static readonly string[] ones = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' '), tens = "twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
    internal static string Clean(string s)
    {
        s = Woke.Replace(Regex.Replace(s.ToLowerInvariant().Replace('\u2019', '\''), @"[,!?]+|\.(?=\s|$)", " ").Trim(), "", 1); s = Regex.Replace(s, @"\s+", " ").Trim();
        s = Regex.Replace(s, "^(?:(?:so|well|um|uh|please|can you|could you|would you|will you|i want you to|i want to|just|now|and) )+", ""); return Regex.Replace(s, "(?: (?:please|for me|right now|now))+$", "");
    }
    // "thirty five" is 35
    internal static string Digits(string s)
    {
        s = Regex.Replace(s, @"\b(" + string.Join("|", tens) + @")(?:[ -](" + string.Join("|", ones.Skip(1).Take(9)) + @"))?\b", m => ((Array.IndexOf(tens, m.Groups[1].Value) + 2) * 10 + (m.Groups[2].Success ? Array.IndexOf(ones, m.Groups[2].Value) : 0)).ToString());
        s = Regex.Replace(s, @"\b(" + string.Join("|", ones) + @")\b", m => Array.IndexOf(ones, m.Value).ToString()); return Regex.Replace(Regex.Replace(s, @"\b(?:(\d) |a |one )?hundred\b", m => (m.Groups[1].Success ? m.Groups[1].Value : "1") + "00"), @"(\d) ?percent\b", "$1%");
    }
    // one order or several: "open chrome and search for lofi". null: some of it is not understood, and then nothing is done
    const string Which = "(?:first|second|third|fourth|fifth|last|top|next|latest|newest) (?:link|result|video|picture|image|photo|one|item|file|button|song|post|article|word|sentence|paragraph|email|message)s?\\b";
    // "one hour and thirty minutes" is one length, not two timers: all of it in minutes or seconds
    static string Length(string s)
    {
        s = Regex.Replace(Regex.Replace(Digits(s), "\\bhalf (?:an |a )?hour\\b", "30 minutes"), "\\ban? (?=hour|minute)", "1 "); Func<string, int> n = int.Parse;
        s = Regex.Replace(s, @"\b(\d{1,2}) hours? and (?:a )?half\b|\b(\d{1,2}) and (?:a )?half hours?\b", m => n(m.Groups[1].Value + m.Groups[2].Value) * 60 + 30 + " minutes"); s = Regex.Replace(s, @"\b(\d{1,2}) hours? (?:and )?(\d{1,3}) minutes?\b", m => n(m.Groups[1].Value) * 60 + n(m.Groups[2].Value) + " minutes");
        return Regex.Replace(Regex.Replace(s, @"\b(\d{1,3}) and (?:a )?half minutes?\b|\b(\d{1,3}) minutes? and (?:a )?half\b", m => n(m.Groups[1].Value + m.Groups[2].Value) * 60 + 30 + " seconds"), @"\b(\d{1,3}) minutes? (?:and )?(\d{1,2}) seconds?\b", m => n(m.Groups[1].Value) * 60 + n(m.Groups[2].Value) + " seconds");
    }
    // spoken clock times as they are written: "6 30 in the morning" 6:30 am, "quarter to five" 4:45, "noon" 12:00 pm
    const string Days_ = "sunday|monday|tuesday|wednesday|thursday|friday|saturday";
    internal static string Times(string low, DateTime now)
    {
        bool alarm = Regex.IsMatch(low, "^(?:(?:set|make|add|create|put) )?(?:an |the |my )?alarm |^wake me "); if (!alarm && !low.StartsWith("remind me ")) return low; string s = Digits(low); Func<string, int> n = int.Parse;
        s = Regex.Replace(s, @"\b(?:a )?(quarter|half|\d{1,2})(?: minutes?)? (past|to) (\d{1,2})\b(?! (?:min|hour))", m => { int x = m.Groups[1].Value == "quarter" ? 15 : m.Groups[1].Value == "half" ? 30 : n(m.Groups[1].Value), h = n(m.Groups[3].Value); return x < 1 || x > 59 || h < 1 || h > 12 ? m.Value : m.Groups[2].Value == "past" ? h + ":" + x.ToString("00") : (h == 1 ? 12 : h - 1) + ":" + (60 - x).ToString("00"); });
        s = Regex.Replace(s, @"\b(at|for) (\d{1,2}) ?([0-5]\d)\b(?! (?:min|hour))", "$1 $2:$3"); s = Regex.Replace(s, @"\b(at|for) noon\b", "$1 12:00 pm"); s = Regex.Replace(s, @"\b(at|for) midnight\b", "$1 12:00 am"); s = Regex.Replace(s, @"(\d) o ?'?clock\b", "$1");
        s = Regex.Replace(s, @"\b(\d{1,2}(?::\d\d)?) (?:in the (morning|afternoon|evening)|at (night))\b", m => m.Groups[1].Value + (m.Groups[2].Value == "morning" ? " am" : " pm"));
        s = Regex.Replace(s, @"\b(tomorrow|today|" + Days_ + @") (morning|afternoon|evening|night) at (\d{1,2}(?::\d\d)?)(?! [ap]m)\b", m => m.Groups[1].Value + " at " + m.Groups[3].Value + (m.Groups[2].Value == "morning" ? " am" : " pm"));
        if (alarm) return Regex.Replace(s, @"^((?:.*?alarm|wake me(?: up)?) )(?:for |on )?((?:tomorrow|every day|everyday|weekdays|weekends|(?:every )?(?:" + Days_ + @")s?)) (?:at|for) (\d{1,2}(?::\d\d)?(?: [ap]m)?)$", "$1for $3 $2");
        var e = Regex.Match(s, "^remind me (every .+?|(?:on )?weekdays|(?:on )?weekends|on (?:" + Days_ + @")s) at (\d{1,2}(?::\d\d)?(?: [ap]m)?) to (.+)$"); if (e.Success) return "set an alarm for " + e.Groups[2].Value + " " + e.Groups[1].Value + " " + e.Groups[3].Value;   // what comes back is an alarm, a task comes once
        e = Regex.Match(s, "^remind me to (.+) (every day|everyday|every (?:" + Days_ + @")) at (\d{1,2}(?::\d\d)?(?: [ap]m)?)$"); if (e.Success) return "set an alarm for " + e.Groups[3].Value + " " + e.Groups[2].Value + " " + e.Groups[1].Value;
        s = Regex.Replace(s, "^remind me ((?:at|in|on|next) .+?|(?:tomorrow|tonight|today)(?: .+?)?) to (.+)$", "remind me to $2 $1");   // the time goes last, where it is looked for
        s = Regex.Replace(s, "\\b(tomorrow|tonight|(?:on|next) (?:" + Days_ + "))$", m => m.Value + (m.Value == "tonight" ? " at 8:00 pm" : " at 9:00 am"));   // a day without a time still has to ring
        return Regex.Replace(s, @"(?<! (?:tomorrow|" + Days_ + @")) at (\d{1,2}):(\d\d)$", m => { int h = n(m.Groups[1].Value); var t = now.Date.AddHours(Math.Min(h, 23)).AddMinutes(n(m.Groups[2].Value)); return m.Value + (h > 0 && h < 12 && t < now && t.AddHours(12) > now ? " pm" : ""); });
    }
    internal static List<Step> Steps(string low)
    {
        low = Times(low, DateTime.Now);
        if (Regex.IsMatch(low, "^(?:(?:set|start|put|make) (?:a |an |the |my )?(?:.{0,20} )?timer|timer|wake me(?: up)? in) ")) low = Regex.Replace(Length(low), "^wake me(?: up)? in ", "set a timer for "); low = Regex.Replace(low, "^((?:open|go to|search|look up|google) .+) in (?:a )?new tab$", "$1");   // a page comes in a tab of its own anyway
        if (Regex.IsMatch(low, "^play the (?:next|previous|last|first|latest|newest) (?:episode|video|one|part|movie)$")) return null;
        if (Regex.IsMatch(low, " (?:and then|and|then) (?:open|click|click on|play|select|watch|read) (?:the )?" + Which) && !Regex.IsMatch(low, "^(type|write|note|remind me) ")) return null;   // only eyes know which is the first, and the whole sentence is no search
        var h = Regex.Match(low, "^((?:type|write|dictate) .+?) (?:and then|and|then) ((?:press|hit) (?:the )?(?:enter|return|tab|escape)(?: key)?|save(?: it)?)$"); if (h.Success) { var a = One(h.Groups[1].Value); var b = One(h.Groups[2].Value); if (a != null && b != null) return new List<Step> { a, b }; }
        low = Regex.Replace(low, "^open (youtube|wikipedia|amazon|reddit|github|spotify|google maps|maps) (?:and then|and|then) (?:search for|search|look for|look up|find|play) (?!.* on [a-z ]+$)(.+)$", "search $1 for $2");
        if (Regex.IsMatch(low, "^(?:open|launch|go to) (?!.*\\b(?:chrome|edge|firefox|brave|opera|browser|google|tab|window)\\b.* (?:search|look|find) ).+? (?:and then|and|then) (?:search|look for|find) (?!.* on [a-z ]+$)")) return null;   // in that app, not on Google: there the AI looks
        if (Regex.IsMatch(low, "^(type|write|note|remind me) ")) { var one = One(low); return one == null ? null : new List<Step> { one }; }
        var all = new List<Step>(); foreach (string part in Regex.Split(low, " (?:and then|then) "))
        {
            // "click search and press a" is two orders, "click save and close" is one button
            var c = Regex.Match(part, "^(?:((?!(?:search|find|look|google|play|youtube|type|write|dictate|note|add|insert|translate|remind|replace) ).+?) and ((?:click|tap|select|press|hit|type|write|scroll|open|close|go|switch|search|copy|paste) .+)|(select (?:all|everything)) and (.+))$"); if (c.Success) { var a = One(c.Groups[1].Value + c.Groups[3].Value); var rest = a == null ? null : Steps(c.Groups[2].Value + c.Groups[4].Value); if (rest != null) { all.Add(a); all.AddRange(rest); continue; } }
            var s = One(part); if (s != null) { all.Add(s); continue; } var bits = Regex.Split(part, " and "); if (bits.Length < 2) return null; string verb = "";
            foreach (string b in bits) { var v = Regex.Match(b, "^(open|launch|start|close|minimize|maximize) "); if (v.Success) verb = v.Value; var x = One(b) ?? (verb.Length > 0 && !v.Success ? One(verb + b) : null); if (x == null) return null; all.Add(x); }
        }
        return all;
    }
    // a short order that sounds like one, or said twice: "valume up", "cloud, open cloud"
    static List<Step> Nearly(string low)
    {
        if (low.Split(' ').Length > 6) return null; string s = Sound(low), hit = s.Length < 4 ? null : Said.FirstOrDefault(x => Sound(x) == s); if (hit != null) return Steps(hit);
        var m = Regex.Match(low, ".+ ((?:open|close|search|play|switch to|go to) .+)$"); return m.Success ? Steps(m.Groups[1].Value) : null;
    }
    static readonly string[] Browsers = { "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe" };
    static void Keys(params int[] k) { if (Soak.On) return; foreach (int x in k) Expander.Press(x, false); foreach (int x in k.Reverse()) Expander.Press(x, true); }
    static bool In(IntPtr w, Dictionary<IntPtr, string> all, params string[] exes) { string p; return all.TryGetValue(w, out p) && exes.Contains(Path.GetFileName(p).ToLowerInvariant()); }
    // keys for a browser: to the one in front, or the last one used comes up first. Explorer and Notepad have tabs too
    static async void Tab(bool others, params int[] k)
    {
        var all = DockBar.OpenWindows(); var w = Native.InFront(); if (In(w, all, Browsers) || others && In(w, all, "explorer.exe", "notepad.exe")) { Keys(k); return; }
        w = all.Keys.FirstOrDefault(x => In(x, all, Browsers)); if (w == IntPtr.Zero) { if (k.SequenceEqual(new[] { 0x11, 0x54 })) AppId.Launch("https://www.google.com"); else Osd.Show("\uE783", "No browser is open", -1); return; }
        App.Bring(w); for (int i = 0; i < 20 && Native.InFront() != w; i++) await Task.Delay(50); if (Native.InFront() == w) Keys(k);
    }
    // the browser in front, or the last one used comes to the front. Zero: none is open
    static IntPtr Browser(bool others) { return (IntPtr)App.UI.Invoke(new Func<IntPtr>(() => { var all = DockBar.OpenWindows(); var w = Native.InFront(); if (In(w, all, Browsers) || others && In(w, all, "explorer.exe", "notepad.exe")) return w; w = all.Keys.FirstOrDefault(x => In(x, all, Browsers)); if (w != IntPtr.Zero) App.Bring(w); return w; })); }
    // a browser is in front that shows something else than this app
    internal static bool Browses(string app) { return (bool)App.UI.Invoke(new Func<bool>(() => { var w = Native.InFront(); return In(w, DockBar.OpenWindows(), Browsers) && !Plain(Pilot.TitleOf(w)).Contains(Plain(app)); })); }
    static bool Came(IntPtr w) { for (int i = 0; i < 30 && Native.InFront() != w; i++) System.Threading.Thread.Sleep(50); System.Threading.Thread.Sleep(150); return Native.InFront() == w; }
    static string HandTab(bool others, bool fresh, params int[] k) { var w = Browser(others); if (w == IntPtr.Zero) return "no browser is open"; return !Came(w) ? "the window did not come" : fresh ? Person.NewTab(w) : Person.Keys(k); }
    static string HandWeb(string what) { var w = Browser(false); return w == IntPtr.Zero ? "no browser is open" : !Came(w) ? "the window did not come" : Person.Web(w, what); }
    static Step Key(string says, params int[] k) { return Do(says, () => Keys(k)); }
    // orders are read in small letters without commas; what is to be typed comes as it was said. The full stop that the ear puts after everything stays only between sentences
    static string heard = "";
    internal static string AsSaid(string t, string all)
    {
        var m = Regex.Match(all.Replace('\u2019', '\''), @"(?<!\w)" + string.Join(@"[,!?.]*\s+", t.Split(' ').Select(Regex.Escape)) + @"(?!\w)[.!?]*", RegexOptions.IgnoreCase | RegexOptions.RightToLeft); if (!m.Success) return t; string s = m.Value; return s.EndsWith(".") && !Regex.IsMatch(s, @"[.!?]\s") ? s.TrimEnd('.') : s;
    }
    // the same thing said another way
    static readonly string[][] same =
    {
        new[] { "^make it (louder|quieter|brighter|darker|dimmer)$|^(?:a (?:bit|little) |much )(louder|quieter|brighter|darker|dimmer)$", "$1$2" }, new[] { "^go (?:back )?to the (?:previous|last) (?:page|site)$", "go back" }, new[] { "^(?:go (?:back )?to|scroll to|jump to) the (top|bottom|start|beginning|end) of (?:the|this) (?:page|document|file|text)$", "go to the $1 " },
        new[] { "^save (?:this|the|my) (?:file|document|page|note|work)$", "save" }, new[] { "^print (?:this|the) (?:page|file|document)$", "print" }, new[] { "^(cut|paste|undo|redo) (?:this|that|it)(?: here| again)?$|^(paste) here$", "$1$2" }, new[] { "^make (?:the text|the page|the letters|everything) (?:bigger|larger)$", "zoom in" }, new[] { "^make (?:the text|the page|the letters|everything) smaller$", "zoom out" },
        new[] { "^(?:go|switch) back to (.+)$", "switch to $1" }, new[] { "^open (.+) again$", "open $1" }, new[] { "^what(?:'s| is) (?:the date today|today's date|the day today)$|^what day is today$", "what is the date" }, new[] { "^(?:new|start a new|next) paragraph$", "new line 2 times" }
    };
    static Step One(string s)
    {
        s = Regex.Replace(s.Trim(), "^(?:please|just) ", ""); foreach (var w in same) if (Regex.IsMatch(s, w[0])) { s = Regex.Replace(Regex.Replace(s, w[0], w[1]), "the (start|beginning) $", "the top").Replace("the end ", "the bottom").Trim(); break; } Match m; string d = Digits(s);
        // the same thing several times; only what does no harm when a number was misheard, so no closing and no deleting. All at once: the next order of the sentence comes after the last key
        m = Regex.Match(d, @"^((?:scroll|page|zoom|undo|redo|go back|back|go forward|forward|next|previous|skip|volume|louder|quieter|brightness|brighter|darker|dimmer|new line|press|hit)\b.*?) (?:(twice)|(\d{1,2}) (?:times|pages|tabs|songs|lines))$"); if (m.Success) { var once = One(m.Groups[1].Value); int n = m.Groups[2].Success ? 2 : Math.Min(20, int.Parse(m.Groups[3].Value)); if (once == null || once.Ask || n < 1) return null; return Do(once.Says + (n > 1 ? ", " + n + " times" : ""), () => { for (int i = 0; i < n; i++) once.Act(); }); }
        if (Regex.IsMatch(s, "^(?:(?:set|start|put|make) )?(?:a |an |the |my )?timer$")) return new Step { Says = "How long", Ask = true, Act = () => { }, Then = Lasting, Like = "Like \u201Cten minutes\u201D" };
        if (Regex.IsMatch(s, "^(?:(?:set|make|put) (?:a |an |the |my |another )?alarm|wake me(?: up)?)$")) return new Step { Says = "What time", Ask = true, Act = () => { }, Then = Ringing, Like = "Like \u201Chalf past six\u201D" };
        if (Regex.IsMatch(s, "^(?:remind me|(?:set|make|add|create) (?:a |another )?reminder)$")) return new Step { Says = "Remind you of what", Ask = true, Act = () => { }, Then = Minding, Like = "Like \u201Ccall Mom at five\u201D" };
        m = Regex.Match(s, "^(pause|hold|resume|continue|restart|stop|cancel|end) (?:the |my )?(timer|stopwatch|focus(?: timer| round)?)$"); if (m.Success) { string v = m.Groups[1].Value; bool still = v == "pause" || v == "hold" || v == "stop" && m.Groups[2].Value == "stopwatch"; return !FocusTimer.Active ? Do("No " + (m.Groups[2].Value == "stopwatch" ? "stopwatch" : "timer") + " is running", () => { }) : still ? Do(FocusTimer.Phase + " paused, " + Spoken_(), FocusTimer.Pause) : v == "resume" || v == "continue" ? Do(FocusTimer.Phase + " goes on", FocusTimer.Resume) : v == "restart" ? null : Do(FocusTimer.Phase + " stopped", FocusTimer.Reset); }
        if (Regex.IsMatch(s, "^how (?:long|much)(?: time)? (?:is |do i have |have i got )?(?:left|remaining|to go)(?: (?:on|of|in) (?:the |my )?(?:timer|focus.*|round))?$|^(?:what's|what is|how much is) (?:left |remaining )?(?:on|of) (?:the |my )?(?:timer|stopwatch)$|^how long (?:is|has) (?:the |my )?(?:timer|stopwatch)(?: been running)?$")) return Do(FocusTimer.Active ? Spoken_() : "No timer is running", () => { });
        if (Regex.IsMatch(s, "^start (?:a |the |my )?stop ?watch$")) return Do("Stopwatch", FocusTimer.StartStopwatch); if (Regex.IsMatch(s, "^(?:change|next|new)(?: the| my)? wallpaper$|^(?:another|a new) wallpaper$")) return Do("Another wallpaper", () => { App.NextWallpaper(); });
        if (Regex.IsMatch(s, "^(?:open|show)(?: me)?(?: my| the)? (?:clipboard(?: history)?|copied things)$|^what did i copy$")) return Do("Your clipboard", () => App.Open(new ClipboardPanel()));
        if (Regex.IsMatch(s, "^(?:start )?(?:record|recording)(?: the| my)? screen$|^start (?:a )?(?:screen )?recording$")) return Recorder.On ? Do("It records already", () => { }) : Do("Choose what to record", () => Recorder.Begin(false)); if (Regex.IsMatch(s, "^(?:stop|end|finish)(?: the)?(?: screen)? recording$|^stop recording(?: the| my)? screen$")) return Recorder.On ? Do("Recording saved", () => Recorder.Begin(false)) : Do("Nothing is being recorded", () => { });
        if (Regex.IsMatch(s, "^(?:delete|remove|clear) (?:this|the) line$")) return By(new Step { Says = "Line deleted" }, () => !Pilot.InText() ? "no text is being written here" /* among files the same keys would take them all */ : Person.Keys(0x24) ?? Person.Keys(0x10, 0x23) ?? Person.Keys(0x2E)); if (Regex.IsMatch(s, "^(?:open|show)(?: me)?(?: my| the)?(?: browser| browsing)? history$")) return Do("History", () => Tab(false, 0x11, 0x48));
        m = Regex.Match(s, "^(?:make (?:it|this|that) )?(bold|italic|underlined?)(?: (?:it|this|that))?$"); if (m.Success) { char c = m.Groups[1].Value[0]; return Key(c == 'b' ? "Bold" : c == 'i' ? "Italic" : "Underlined", 0x11, char.ToUpper(c)); }
        m = Regex.Match(s, "^(?:turn|switch) (?:(on|off) )?(?:the |my )?(wi-?fi|bluetooth)(?: (on|off))?$"); if (m.Success && m.Groups[1].Success != m.Groups[3].Success) { bool yes = m.Groups[1].Value + m.Groups[3].Value == "on", blue = m.Groups[2].Value == "bluetooth"; return Do((blue ? "Bluetooth " : "Wi-Fi ") + (yes ? "on" : "off"), () => Radio_(blue, yes)); }
        m = Regex.Match(s, "^(?:open |show )(?:the )?(bluetooth|display|sound|wi-?fi|battery|keyboard|mouse|notification|update|privacy) settings$"); if (m.Success) { string w = m.Groups[1].Value.Replace("-", ""), to = w == "wifi" ? "network-wifi" : w == "battery" ? "powersleep" : w == "keyboard" ? "easeofaccess-keyboard" : w == "mouse" ? "mousetouchpad" : w == "notification" ? "notifications" : w == "update" ? "windowsupdate" : w; return Do(char.ToUpper(w[0]) + w.Substring(1) + " settings", () => WinTools.Page(to)); }
        m = Regex.Match(d, @"^turn (?:(up|down) )?(?:the |my )?(volume|sound|brightness)(?: (up|down))?(?: (?:a (?:little|bit)|slightly|to (\d+)%?))?$"); if (m.Success && m.Groups[1].Success != m.Groups[3].Success) { string w = m.Groups[2].Value == "brightness" ? "brightness" : "volume"; return One(w + " " + (m.Groups[4].Success ? m.Groups[4].Value : m.Groups[1].Value + m.Groups[3].Value)); }
        m = Regex.Match(d, @"^(?:(?:(increase|raise)|decrease|reduce|lower) (?:the )?(volume|brightness)|(?:turn )?(?:the )?(volume|brightness) (?:(up)|down)|turn (?:(up)|down) (?:the )?(volume|brightness))(?: by (\d{1,3})(?: ?%| percent)?)?$");
        if (m.Success) { bool up = m.Groups[1].Success || m.Groups[4].Success || m.Groups[5].Success, light = (m.Groups[2].Value + m.Groups[3].Value + m.Groups[6].Value) == "brightness"; int by = m.Groups[7].Success ? int.Parse(m.Groups[7].Value) : 10; return Do(light ? up ? "Brighter" : "Darker" : up ? "Louder" : "Quieter", () => { if (light) Bright(up ? by : -by); else Audio.Volume = Math.Max(0, Math.Min(1, Audio.Volume + (up ? by : -by) / 100.0)); }); }
        m = Regex.Match(s, "^(?:cancel|delete|remove|turn off|switch off) (?:(all)(?: of)? ?)?(?:my |the )?(?:next )?alarm(s)?$"); if (m.Success) { bool all = m.Groups[1].Success || m.Groups[2].Success; return Do(all ? "Alarms off" : "Next alarm off", () => { var on = Alarms.All.Where(a => a.On && a.Next(DateTime.Now) < DateTime.MaxValue).OrderBy(a => a.Next(DateTime.Now)).ToList(); foreach (var a in all ? on : on.Take(1)) a.On = false; if (on.Count > 0) Alarms.Keep(); Osd.Show("\uEA8F", on.Count == 0 ? "No alarm is on" : all ? "All alarms off" : on[0].Clock + " alarm off", -1); }); }   // off, not deleted: one click brings it back
        m = Regex.Match(s, "^(?:set |turn |put )?(?:the )?(volume|brightness) (?:to |at )?(?:the )?(max|maximum|full|half)$|^(full|maximum|max|half) (volume|brightness)$"); if (m.Success) return One(m.Groups[1].Value + m.Groups[4].Value + ((m.Groups[2].Value + m.Groups[3].Value) == "half" ? " 50" : " 100"));
        m = Regex.Match(d, @"^(?:open|go to|switch to) (?:the )?(?:tab (?:number )?([1-8])|(first|second|third|fourth|fifth|sixth|seventh|eighth|last) tab)$"); if (m.Success) { int n = m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : m.Groups[2].Value == "last" ? 9 : Array.IndexOf("first second third fourth fifth sixth seventh eighth".Split(' '), m.Groups[2].Value) + 1; return By(Do(n == 9 ? "The last tab" : "Tab " + n, () => Tab(false, 0x11, 0x30 + n)), () => HandTab(false, false, 0x11, 0x30 + n)); }
        if (Regex.IsMatch(s, "^open (?:a |an )?(?:new )?(?:private|incognito)(?: window| tab)?$")) return Do("Private window", () => Tab(false, 0x11, 0x10, 0x4E)); if (Regex.IsMatch(s, "^bookmark this(?: page| site| tab)?$")) return Do("Bookmark this page", () => Tab(false, 0x11, 0x44));
        if (Regex.IsMatch(s, "^(?:what's|what is|how much|how's|how is)(?: my| the)? (?:battery|charge)(?: level)?(?: do i have| is left| left| like| doing)?$")) { var p = System.Windows.Forms.SystemInformation.PowerStatus; return Do(p.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) || p.BatteryLifePercent > 1 ? "This PC has no battery" : "The battery is at " + Math.Round(p.BatteryLifePercent * 100) + "%" + (p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? ", plugged in" : ""), () => { }); }
        if (Regex.IsMatch(s, "^(?:what's|what is|which is)(?: this| the)? song(?: playing)?(?: called)?$|^(?:what|which) song is (?:this|playing|that)$|^who (?:sings|is singing)(?: this| that)?(?: song)?$")) return Do(Media.HasSession && Media.Title.Length > 0 ? Media.Title + (Media.Artist.Length > 0 ? " by " + Media.Artist : "") : "Nothing is playing", () => { });
        m = Regex.Match(s, "^(?:add|create|make) (?:a |the )?(?:new )?(?:task|todo|to-do)(?: to| called)? (.+)$"); if (m.Success) return One("remind me to " + m.Groups[1].Value); if (Regex.IsMatch(s, "^(?:show|open|what are)(?: me)?(?: my| the) tasks$")) return Do("Your tasks", () => App.Open(new TodayPanel()));
        m = Regex.Match(d, @"^(?:what's|what is|calculate|how much is) (-?[\d.]+(?: (?:times|plus|minus|x|divided by|multiplied by) -?[\d.]+)+)$"); if (m.Success) return One(Regex.Replace(Regex.Replace(m.Groups[1].Value, " (?:times|x|multiplied by) ", "*"), " divided by ", "/").Replace(" plus ", "+").Replace(" minus ", "-")); if (s.StartsWith("convert ")) return One(s.Substring(8));
        m = Regex.Match(s, "^(?:snap|put|move)(?: (?:it|this|that|the window|this window))?(?: to| on)?(?: the)? (left|right)(?: half| side)?(?: of the screen)?$"); if (m.Success) { double x = m.Groups[1].Value == "left" ? 0 : .5; return Do("On the " + m.Groups[1].Value, () => { var w = Native.InFront(); if (!DockBar.OpenWindows().ContainsKey(w)) return; if (Native.IsZoomed(w)) Native.Restore(w); Tiler.Fly(w, Tiler.Place(new System.Windows.Rect(x, 0, .5, 1), App.Free)); }); }
        switch (s)
        {
            case "new tab": case "open a new tab": case "open new tab": case "open a tab": return By(Do("New tab", () => Tab(true, 0x11, 0x54)), () => HandTab(true, true, 0x11, 0x54));
            case "close tab": case "close this tab": case "close the tab": case "close the current tab": case "close current tab": return By(Do("Tab closed", () => Tab(true, 0x11, 0x57)), () => HandTab(true, false, 0x11, 0x57));
            case "next tab": return Do("Next tab", () => Tab(true, 0x11, 0x09)); case "previous tab": case "last tab": return Do("Previous tab", () => Tab(true, 0x11, 0x10, 0x09)); case "reopen tab": case "reopen the last tab": return Do("Tab is back", () => Tab(false, 0x11, 0x10, 0x54));
            case "new window": case "open a new window": return Key("New window", 0x11, 0x4E); case "refresh": case "reload": case "refresh the page": case "reload the page": case "refresh this page": case "reload this page": return Key("Refreshed", 0x74); case "go back": case "back": return Key("Back", 0x12, 0x25); case "go forward": case "forward": return Key("Forward", 0x12, 0x27);
            case "scroll down": case "page down": return Key("Scrolled down", 0x22); case "scroll up": case "page up": return Key("Scrolled up", 0x21); case "scroll to the top": case "go to the top": return Key("At the top", 0x11, 0x24); case "scroll to the bottom": case "go to the bottom": return Key("At the bottom", 0x11, 0x23); case "zoom in": return Key("Zoomed in", 0x11, 0xBB); case "zoom out": return Key("Zoomed out", 0x11, 0xBD);
            case "copy": case "copy that": case "copy this": return Key("Copied", 0x11, 0x43); case "paste": case "paste it": case "paste that": return Key("Pasted", 0x11, 0x56); case "cut": case "cut that": return Key("Cut", 0x11, 0x58); case "undo": case "undo that": return Key("Undone", 0x11, 0x5A); case "copy all": case "copy everything": return By(Do("All copied", () => { Keys(0x11, 0x41); Keys(0x11, 0x43); }), () => Person.Keys(0x11, 0x41) ?? Person.Keys(0x11, 0x43)); case "go to the end": case "go to the end of the line": return Key("At the end of the line", 0x23); case "go to the start of the line": case "go to the beginning of the line": return Key("At the start of the line", 0x24); case "go to the next line": return Key("Next line", 0x28); case "redo": return Key("Done again", 0x11, 0x59); case "select all": case "select everything": return Key("All selected", 0x11, 0x41); case "save": case "save this": case "save it": return Key("Saved", 0x11, 0x53); case "print": case "print this": return Key("Print", 0x11, 0x50); case "next slide": return Key("Next slide", 0x27); case "previous slide": case "last slide": return Key("Previous slide", 0x25); case "emoji": case "emojis": case "show emojis": case "show the emoji panel": case "open the emoji panel": return Key("Emojis", 0x5B, 0xBE); case "new line": return Key("New line", 0x10, 0x0D); case "full screen": case "exit full screen": return Key("Full screen", 0x7A);
            case "show desktop": case "show the desktop": case "minimize everything": case "minimize all windows": return Do("Your desktop", WinTools.Desktop); case "switch window": case "switch windows": case "last window": return Do("Switched", () => { var f = Native.InFront(); var w = DockBar.OpenWindows().Keys.FirstOrDefault(x => x != f && !Native.IsIconic(x)); if (w != IntPtr.Zero) App.Bring(w); });
            case "take a screenshot": case "screenshot": return Do("Choose what to capture", () => AppId.Launch("ms-screenclip:")); case "lock": case "lock the screen": case "lock my screen": case "lock the pc": case "lock my pc": case "lock the computer": return Do("Locked", SessionCmd.Lock);
            case "play": case "play music": case "play the music": case "resume": case "resume music": return Do("Playing", () => { if (!Media.Playing) Media.PlayPause(); }); case "pause": case "pause the video": case "pause this video": case "pause the song": case "pause music": case "pause the music": case "stop music": case "stop the music": return Do("Paused", () => { if (Media.Playing) Media.PlayPause(); });
            case "next song": case "skip": case "skip this song": case "next": return Do("Next song", Media.Next); case "previous song": case "last song": return Do("Previous song", Media.Previous);
            case "volume up": case "louder": case "turn it up": return Do("Louder", () => Audio.Volume = Math.Min(1, Audio.Volume + .1)); case "volume down": case "quieter": case "turn it down": return Do("Quieter", () => Audio.Volume = Math.Max(0, Audio.Volume - .1)); case "brightness up": case "brighter": return Do("Brighter", () => Bright(10)); case "brightness down": case "darker": case "dimmer": return Do("Darker", () => Bright(-10));
            case "mute": case "mute the sound": case "sound off": return Do("Muted", () => Audio.Muted = true); case "unmute": case "sound on": case "unmute the sound": return Do("Sound on", () => Audio.Muted = false);   // the search bar's own ones turn it over; said aloud they mean what they say
            case "keep awake": case "stay awake": case "keep the screen awake": case "keep the screen on": return Do("The screen stays awake for an hour", () => Awake.Set(60)); case "turn off dark mode": return Do("Light mode", () => DarkMode.On = false);
            case "weather": case "the weather": case "what is the weather": case "what's the weather": case "what's the weather like": case "how is the weather": case "how's the weather": { string now = Weather.Summary(); return Do(now.Length > 0 ? now : "No weather yet", () => { }); }
            case "what time is it": case "what's the time": case "time": return Do("It is " + DateTime.Now.ToString("t"), () => { }); case "what is the date": case "what's the date": case "what day is it": return Do("It is " + DateTime.Now.ToString("dddd, d MMMM"), () => { }); case "what can you do": case "what can i say": case "help": return Do("Here is what you can say", () => ConfigWindow.OpenPage("Voice"));
            case "shut down": case "shut down the pc": case "shut down the computer": case "turn off the pc": case "turn off the computer": return new Step { Says = "Shut down the PC", Act = WinTools.ShutDown, Ask = true }; case "restart": case "restart the pc": case "restart the computer": case "reboot": return new Step { Says = "Restart the PC", Act = WinTools.Restart, Ask = true }; case "sign out": case "log out": case "log off": return new Step { Says = "Sign out of Windows", Act = WinTools.SignOut, Ask = true }; case "sleep": case "put the pc to sleep": return new Step { Says = "Let the PC sleep", Act = SessionCmd.Sleep, Ask = true };
        }
        if (Regex.IsMatch(s, "^(?:(?:start|begin|take|open) )?(?:a )?(?:dictation|dictating|dictate|writing|voice typing)$|^write (?:this|it) down$|^write what i say$|^take this down$")) return Do("Dictation", Scribe.Toggle);
        m = Regex.Match(s, "^(?:type|write|dictate) (.+)$"); if (m.Success) { string t = AsSaid(m.Groups[1].Value, heard); return By(Do("Typed", () => Expander.Type(t)), () => Person.Type(t)); }
        if (Regex.IsMatch(s, "^clear(?: it| that| this| all| everything| all of it| the text| all the text| the page| the note)?$|^(?:delete|erase|remove) (?:everything|all|it all|all of it|the text|all the text)$")) return By(new Step { Says = "Cleared" }, Person.Clear);
        m = Regex.Match(s, "^(?:delete|erase|remove|clear) (?:the |that )?last (word|line|sentence|paragraph)$"); if (m.Success) { string t = m.Groups[1].Value; return By(new Step { Says = "The last " + t + " is gone" }, () => Person.Last(t)); }
        m = Regex.Match(s, "^replace (.+?) (?:with|by) (.+)$"); if (m.Success) { string a = m.Groups[1].Value, b = m.Groups[2].Value; return By(new Step { Says = "\u201C" + b + "\u201D instead of \u201C" + a + "\u201D" }, () => Person.Swap(a, b)); }
        m = Regex.Match(s, "^(?:delete|erase|remove|take out) the (?:words?|sentence) (.+)$"); if (m.Success) { string a = m.Groups[1].Value; return By(new Step { Says = "\u201C" + a + "\u201D is gone" }, () => Person.Drop(a)); }
        m = Regex.Match(s, "^(?:insert|(?:add|put) the words?) (.+) (before|after) (?:the word )?(.+)$"); if (m.Success) { string a = m.Groups[1].Value, b = m.Groups[3].Value; bool first = m.Groups[2].Value == "before"; return By(new Step { Says = "\u201C" + a + "\u201D " + m.Groups[2].Value + " \u201C" + b + "\u201D" }, () => Person.Beside(b, a, first)); }
        if (Regex.IsMatch(s, "^show (?:me )?(?:the )?numbers$")) return Do("Say click and a number", Numbers.Show); if (Regex.IsMatch(s, "^hide (?:the )?numbers$")) return Do("Numbers off", Numbers.Hide); { int n = Numbers.Said(s, Numbers.On); if (n > 0) return By(new Step { Says = "Click " + n }, () => Numbers.Click(n)); }
        m = Regex.Match(s, "^(double|right)[ -]?click(?: on)? (?:the )?(.+?)(?: button| link| tab)?$"); if (m.Success) { string t = m.Groups[2].Value; bool two = m.Groups[1].Value == "double"; return By(new Step { Says = (two ? "Double-click \u201C" : "Right-click \u201C") + t + "\u201D" }, () => Click(t, two ? 2u : 8u, two ? 2 : 1)); }
        m = Regex.Match(s, "^scroll (?:(down|up) )?(?:just )?a (?:little|bit)(?: more)?$|^scroll (?:(down|up) )?slightly$"); if (m.Success) { bool up = m.Groups[1].Value + m.Groups[2].Value == "up"; return Do(up ? "Scrolled up" : "Scrolled down", () => Person.Wheel(up ? 2 : -2)); }
        m = Regex.Match(s, "^(?:find|search for|look for) (.+) (?:in|on) (?:this|the) page$"); if (m.Success) { string t = m.Groups[1].Value; return By(new Step { Says = "Find \u201C" + t + "\u201D on the page" }, () => Person.Keys(0x11, 0x46) ?? Person.Type(t)); }
        if (Regex.IsMatch(s, "^(?:reset (?:the )?zoom|(?:zoom )?(?:back )?to (?:normal|actual) size)$")) return Key("Normal size", 0x11, 0x30); m = Regex.Match(s, "^(?:select|highlight|mark) (?:the |this |that )?(last word|(?:current )?line)$"); if (m.Success) return m.Groups[1].Value == "last word" ? Key("The last word is selected", 0x11, 0x10, 0x25) : Do("The line is selected", () => { Keys(0x24); Keys(0x10, 0x23); });
        if (Regex.IsMatch(s, "^(?:click|click on|press on|tap|tap on|select|highlight) (?:(?:the |this |that )?" + Which + "|(?:the |this |that )(?:word|sentence|paragraph|text)$)")) return null;   // which one that is has to be seen
        m = Regex.Match(s, "^(?:click|click on|press on|tap|tap on|select) (?:the )?(.+?)(?: button| link| tab)?$"); if (m.Success) { string t = m.Groups[1].Value; return By(new Step { Says = "Click \u201C" + t + "\u201D" }, () => Click(t)); }
        m = Regex.Match(d, "^(?:press|hit) (.+)$"); if (m.Success) { var k = Chord(m.Groups[1].Value); return k == null ? null : Key("Pressed " + m.Groups[1].Value, k); }
        m = Regex.Match(s, "^(?:search|look) (?:on )?(youtube|google|wikipedia|amazon|reddit|github|spotify|maps|google maps) for (.+)$"); if (m.Success) return Search(m.Groups[1].Value, m.Groups[2].Value);
        m = Regex.Match(s, "^(?:search for|search|google|look up|find) (.+?)(?: (?:on|in) (youtube|google|wikipedia|amazon|reddit|github|spotify|maps|google maps))?$"); if (m.Success) return Search(m.Groups[2].Success ? m.Groups[2].Value : "google", m.Groups[1].Value);
        m = Regex.Match(s, "^(?:play|youtube) (.+?)(?: on (youtube|spotify))?$"); if (m.Success) return Search(m.Groups[2].Success ? m.Groups[2].Value : "youtube", m.Groups[1].Value);
        m = Regex.Match(s, "^(?:close|quit|exit) (.+)$"); if (m.Success) { string x = Bare(m.Groups[1].Value); if (Here(x)) { IntPtr meant = IntPtr.Zero; /* the one that was in front when you said it */ return By(Do("Closed", () => { var w = meant != IntPtr.Zero ? meant : Native.InFront(); if (DockBar.OpenWindows().ContainsKey(w)) DockBar.CloseWindow(w); }), () => Person.Bar(meant = Native.InFront(), "Close")); } var l = Windows(x); if (l.Count == 0) l = Windows(x, true); return l.Count == 0 ? null : Do("Closing " + Title(l[0]), () => { foreach (var w in l) DockBar.CloseWindow(w); }); }
        m = Regex.Match(s, "^(minimi[sz]e|maximi[sz]e|restore)(?: (.+))?$"); if (m.Success) { string x = Bare(m.Groups[2].Value), v = m.Groups[1].Value; var l = Here(x) ? new List<IntPtr> { Native.InFront() }.Where(w => DockBar.OpenWindows().ContainsKey(w)).ToList() : Windows(x); if (l.Count == 0 && !Here(x)) l = Windows(x, true); return l.Count == 0 ? null : Do(v.StartsWith("min") ? "Minimized" : v.StartsWith("max") ? "Maximized" : "Restored", () => { if (v.StartsWith("min")) Native.Minimize(l[0]); else if (v.StartsWith("max")) { Native.Maximize(l[0]); Native.Front(l[0]); } else { Native.Restore(l[0]); Native.Front(l[0]); } }); }
        m = Regex.Match(s, "^(open|launch|start|run|go to|switch to|show|show me|bring up) (.+)$"); if (m.Success) { var o = Open(Bare(m.Groups[2].Value)); if (o != null) return o; }
        d = Regex.Replace(d, "^(?:set |start |put |turn )?(?:the |a |an )?(volume|brightness|timer|alarm|stopwatch)(?: to| for| at)? ", "$1 "); d = Regex.Replace(d, "^(?:make a note|take a note|write down)(?: that| to)? ", "note "); d = Regex.Replace(d, "^(?:open|show|show me|start|turn on|what is|what's) (?:the |my )?", "");
        if (Regex.IsMatch(s, "^(so|g|gh|img|ddg) ")) return null;   // short for the keyboard, not for the ear
        foreach (string q in new[] { s, d }.Distinct()) { var o = Orders.Read(q).FirstOrDefault(x => x.Kind != "Workspace" && (x.Kind != "Switch" || Orders.Whole(x.Text, q))); if (o == null) continue; return new Step { Says = o.Text, Act = o.Act ?? (() => { }), Ask = Regex.IsMatch(o.Text + " " + o.Kind, @"^(End|Shut|Empty|Restart|Delete)\b|is lost", RegexOptions.IgnoreCase) }; }
        return null;
    }
    static void Bright(int by) { Task.Run(() => { int now = Brightness.Get(); if (now >= 0) Brightness.Soon(Math.Max(0, Math.Min(100, now + by))); }); }
    static string Bare(string s) { return Regex.Replace(s, "^(?:my|the|a|an) |(?: app| application| window| website| folder)$", ""); }
    static bool Here(string x) { return Regex.IsMatch(x, "^(|this|it|that|window|this one|current)$"); }
    static Step Search(string where, string what)
    {
        string key = where == "youtube" ? "yt" : where == "wikipedia" ? "wiki" : where == "github" ? "gh" : where.EndsWith("maps") ? "maps" : where == "google" ? "g" : where; var site = Quick.Sites[key]; return new Step { Says = site[0] + ": " + what, Act = () => AppId.Launch(site[1] + Uri.EscapeDataString(what)), Hand = () => HandWeb(key == "g" ? what : site[1] + Uri.EscapeDataString(what)), Opens = true };
    }
    // how a word sounds, roughly: "cloud" and "Claude", "crome" and "Chrome", "what's up" and "WhatsApp" are the same
    internal static string Sound(string x)
    {
        x = Plain(x).Replace(" ", ""); foreach (var p in new[] { "ph|f", "gh(?=t)|", "ch(?=r)|k", "tch|j", "ch|j", "ck|k", "qu|kw", "x|ks", "c(?=[eiy])|s", "[cq]|k", "z|s", "dge?|d", "th|t", "v|f" }) x = Regex.Replace(x, p.Split('|')[0], p.Split('|')[1]);
        return x.Length == 0 ? "" : Regex.Replace((("aeiou".IndexOf(x[0]) >= 0 ? "a" : x.Substring(0, 1)) + Regex.Replace(x.Substring(1), "[aeiouhwy]", "")), @"(.)\1+", "$1");
    }
    // the best of the names: the whole name, then its beginning, then whole words in it; the shortest wins
    internal static T Best<T>(IEnumerable<T> all, Func<T, string> name, string x, bool alike = false) where T : class
    {
        x = Plain(x); if (x.Length < 2) return null; if (alike) { string s = Sound(x); return s.Length < 3 ? null : all.FirstOrDefault(a => Names(name(a)).Any(n => Sound(n) == s)); } return all.Select(a => { var n = Names(name(a)).ToList(); return new { a, len = n.Count > 0 ? n[0].Length : 99, k = n.Contains(x) ? 3 : n.Any(y => y.StartsWith(x + " ")) ? 2 : n.Any(y => (" " + y + " ").Contains(" " + x + " ") || y.Replace(" ", "") == x.Replace(" ", "")) ? 1 : 0 }; }).Where(b => b.k > 0).OrderByDescending(b => b.k).ThenBy(b => b.len).Select(b => b.a).FirstOrDefault();
    }
    static string Title(IntPtr w) { string exe; return DockBar.OpenWindows().TryGetValue(w, out exe) ? DockBar.NameOf(exe) : "it"; }
    static List<IntPtr> Windows(string x, bool alike = false) { var by = DockBar.OpenWindows().GroupBy(p => p.Value, StringComparer.OrdinalIgnoreCase).ToList(); var hit = Best(by, g => DockBar.NameOf(g.Key), x, alike); return hit == null ? new List<IntPtr>() : hit.Select(p => p.Key).ToList(); }
    static Step Open(string x)
    {
        Func<string, string, Step> go = (says, target) => new Step { Says = "Opening " + says, Act = () => AppId.Launch(target), Opens = true };
        Func<string, string, string, Step> start = (says, name, target) => By(go(says, target), () => Person.Start(name)); Func<string, string, Step> page = (says, url) => By(go(says, url), () => HandWeb(Regex.Replace(url, "^https?://(www\\.)?", "")));
        var there = Windows(x); if (there.Count > 0) return new Step { Says = Title(there[0]), Act = () => App.Bring(there[0]) };
        Func<string> place; if (Places.TryGetValue(x, out place)) return go(x, place()); if (x == "file explorer" || x == "explorer" || x == "files") return start("File Explorer", "File Explorer", "explorer.exe"); if (x == "settings" || x == "windows settings") return start("Settings", "Settings", "ms-settings:");
        var app = Best(AppCatalog.All(), a => a.Name, x); if (app != null) return start(app.Name, app.Name, app.Key); string web; if (Webs.TryGetValue(x, out web)) return page(x, web);
        string at = Regex.Replace(x, " dot ", ".").Replace(" ", ""); if (Regex.IsMatch(at, @"^([a-z0-9-]+\.)+[a-z]{2,}$")) return page(at, "https://" + at);
        there = Windows(x, true); if (there.Count > 0) return new Step { Says = Title(there[0]), Act = () => App.Bring(there[0]) }; app = Best(AppCatalog.All(), a => a.Name, x, true); if (app != null) return start(app.Name, app.Name, app.Key); web = Best(Webs.Keys, k => k, x, true); return web != null ? page(web, Webs[web]) : null;
    }
    static readonly Dictionary<string, int> KeyNames = new Dictionary<string, int> { { "control", 0x11 }, { "ctrl", 0x11 }, { "alt", 0x12 }, { "shift", 0x10 }, { "windows", 0x5B }, { "enter", 0x0D }, { "return", 0x0D }, { "escape", 0x1B }, { "tab", 9 }, { "space", 0x20 }, { "backspace", 8 }, { "delete", 0x2E }, { "home", 0x24 }, { "end", 0x23 }, { "up", 0x26 }, { "down", 0x28 }, { "left", 0x25 }, { "right", 0x27 } };
    internal static int[] Chord(string s)
    {
        var k = new List<int>(); s = Regex.Replace(s.Replace("page up", "pageup").Replace("page down", "pagedown"), @"\bf (\d)", "f$1"); foreach (string w in Regex.Split(s, @"[ +]+").Where(w => w != "plus" && w != "and" && w != "the" && w != "key" && w != "arrow")) { int v; var f = Regex.Match(w, @"^f(\d{1,2})$"); if (KeyNames.TryGetValue(w, out v)) k.Add(v); else if (w == "pageup") k.Add(0x21); else if (w == "pagedown") k.Add(0x22); else if (f.Success && (v = int.Parse(f.Groups[1].Value)) >= 1 && v <= 12) k.Add(0x6F + v); else if (Regex.IsMatch(w, "^[a-z0-9]$")) k.Add(char.ToUpperInvariant(w[0])); else return null; }
        return k.Count == 0 || k.Count > 4 ? null : k.ToArray();
    }
    // the button, link or tab with these words on it, in the window in front
    // "4 minutes 10 left", "2 minutes 5 so far"
    static string Spoken_() { bool up = FocusTimer.Mode == FocusTimer.Kind.Stopwatch; var t = up ? FocusTimer.Elapsed : FocusTimer.Left; int h = (int)t.TotalHours; return (h > 0 ? h + " h " : "") + (h > 0 || t.Minutes > 0 ? t.Minutes + " min " : "") + t.Seconds + " s " + (up ? "so far" : "left"); }
    static async void Radio_(bool blue, bool yes)
    {
        bool ok = false; try { var r = await Radios.Find(blue ? global::Windows.Devices.Radios.RadioKind.Bluetooth : global::Windows.Devices.Radios.RadioKind.WiFi); ok = r != null && await Radios.Set(r, yes); } catch (Exception e) { App.Log("radio: " + e.Message); } if (!ok) Osd.Show("\uE783", "Windows did not switch " + (blue ? "Bluetooth" : "Wi-Fi"), -1);
    }
    // not on the UI thread, and over only once it is pressed: "click search and type hello" wrote before the click. What an earlier step just opened gets a moment to appear
    static string Click(string what, uint button = 2, int times = 1)
    {
        string x = Plain(what); for (int i = 0; i < 4 && !(Person.On && Person.Halted); i++)
        {
            if (i > 0) System.Threading.Thread.Sleep(300); var w = Native.InFront(); try
            {
                var hit = Best(Numbers.Things(w), e => e.Cached.Name, x); if (hit != null) return Person.On || button != 2 || times > 1 ? Person.Click(hit, w, button, times) : Numbers.Press(hit) ? null : "\u201C" + what + "\u201D can\u2019t be pressed";
            }
            catch (Exception e) { App.Log("voice click: " + e.Message); }
        }
        return Person.On && Person.Halted ? Person.Told : "Nothing here is called \u201C" + what + "\u201D";
    }

    internal static void Test(Action<string, bool> check, string dir)
    {
        Func<string, string> says = q => { var l = Steps(Clean(q)); return l == null ? "-" : string.Join(" | ", l.Select(x => x.Says + (x.Ask ? "?" : ""))); }; Action<string, string> is_ = (q, a) => { string got = says(q); check("voice: \u201C" + q + "\u201D is \u201C" + a + "\u201D" + (got == a ? "" : ", not \u201C" + got + "\u201D"), got == a); };
        is_("Hey G-Notch, open a new tab please.", "New tab"); is_("hi notch can you close this tab", "Tab closed"); is_("hey germu search for cheap flights to london", "Google: cheap flights to london"); is_("search youtube for piano and rain", "YouTube: piano and rain"); is_("play lofi on youtube then volume thirty", "YouTube: lofi | Set the volume to 30%"); is_("set the volume to forty five percent", "Set the volume to 45%");
        { var at = new DateTime(2027, 1, 1, 16, 0, 0); Func<string, string> w = x => Times(x, at); string got = string.Join("|", new[] { "set an alarm for 6 30 in the morning", "set an alarm for quarter past seven", "wake me up at half past 6", "set an alarm for tomorrow morning at 6", "remind me every day at 9 to take medicine", "remind me at quarter to five to leave", "remind me tonight to lock the door", "remind me on monday to call the bank", "remind me at noon to eat", "remind me to buy 6 30 watt bulbs", "remind me in 10 minutes to go to 5 shops", "type half past six" }.Select(w));
          check("voice: clock times as people say them (" + got + ")", got == "set an alarm for 6:30 am|set an alarm for 7:15|wake me up at 6:30|set an alarm for 6 am tomorrow|set an alarm for 9 every day take medicine|remind me to leave at 4:45 pm|remind me to lock the door tonight at 8:00 pm|remind me to call the bank on monday at 9:00 am|remind me to eat at 12:00 pm|remind me to buy 6 30 watt bulbs|remind me to go to 5 shops in 10 minutes|type half past six");
          var mon = Today.Parse("call the bank on monday at 9:00 am", at); check("tasks: on a weekday", mon.Text == "call the bank" && mon.At == new DateTime(2027, 1, 4, 9, 0, 0)); is_("increase the volume by 20", "Louder"); is_("cancel my alarm", "Next alarm off"); }
        is_("set a timer for ten minutes", "Start a timer for 10 min"); is_("remind me to call mom and dad", "Add the task \u201Ccall mom and dad\u201D"); is_("type open chrome and then close it", "Typed"); is_("shut down the computer", "Shut down the PC?"); is_("press control shift t", "Pressed control shift t"); is_("scroll down three times", "Scrolled down, 3 times"); is_("undo that twice", "Undone, 2 times"); is_("press tab 4 times and press enter", "Pressed tab, 4 times | Pressed enter"); is_("volume up ninety times", "Louder, 20 times"); is_("close tab three times", "-"); is_("type hello twice", "Typed"); is_("delete the word cat", "\u201Ccat\u201D is gone"); is_("insert very before small", "\u201Cvery\u201D before \u201Csmall\u201D"); is_("remove the last word", "The last word is gone"); is_("put this window on the left", "On the left"); is_("snap to the right side", "On the right"); is_("copy and new tab and paste", "Copied | New tab | Pasted"); is_("open example dot com", "Opening example.com"); is_("open downloads and scroll down", "Opening downloads | Scrolled down"); is_("mute", "Muted"); is_("unmute", "Sound on"); is_("keep awake", "The screen stays awake for an hour");
        is_("set a timer", "How long?"); is_("timer", "How long?"); is_(Clean(Tongue.Meaning("ടൈമർ വെക്കൂ")), "How long?");
        { string got = string.Join("|", new[] { "ten minutes", "For half an hour", "make it 90 seconds", "പത്ത് മിനിറ്റ്", "दस मिनट", "yes", "no", "open chrome", "stop", "never mind" }.Select(x => { string f = Lasting(x); return f == null ? "-" : string.Join(",", Steps(f).Select(y => y.Says)); })); check("voice: how long, and the answer makes the timer (" + got + ")", got == "Start a timer for 10 min|Start a timer for 30 min|Start a timer for 1 min 30 s|Start a timer for 10 min|Start a timer for 10 min|-|-|-|-|-"); }
        is_("set an alarm", "What time?"); is_("wake me up", "What time?"); is_("remind me", "Remind you of what?"); is_(Clean(Tongue.Meaning("അലാറം വെക്കൂ")), "What time?"); is_("alarm", "Alarms");
        { string got = string.Join("|", new[] { "half past six", "at 7 am", "രാവിലെ ആറരയ്ക്ക്", "no", "open chrome", "never mind" }.Select(x => { string f = Ringing(x); return f == null ? "-" : Steps(f)[0].Says; })) + "|" + string.Join("|", new[] { "to call Mom", "buy milk", "no", "never mind", "stop" }.Select(x => { string f = Minding(x); return f == null ? "-" : Steps(f)[0].Says; })); check("voice: what time and of what, and the answer makes it (" + got + ")", got == "Alarm at 6:30 AM|Alarm at 7:00 AM|Alarm at 6:30 AM|-|-|-|Add the task \u201Ccall mom\u201D|Add the task \u201Cbuy milk\u201D|-|-|-"); }
        is_("book me a flight to the moon", "-"); is_("open chrome and book me a flight", "-"); is_("so yesterday we went to the market", "-"); is_("tid", "-"); is_("the", "-"); is_("tidy downloads", "Tidy Downloads"); is_("ruler", "Ruler"); if (!FocusTimer.Active) is_("cancel the timer", "No timer is running");
        check("voice: a click is over before the next step begins", Steps("click search")[0].Act == null && Steps("click number 3")[0].Act == null); is_("click search and type cats and dogs", "Click \u201Csearch\u201D | Typed"); is_("click file and click save as", "Click \u201Cfile\u201D | Click \u201Csave as\u201D"); is_("click save and close", "Click \u201Csave and close\u201D"); is_("type hello and press enter", "Typed | Pressed enter"); is_("make this bold", "Bold"); is_("set a timer for one hour and thirty minutes", "Start a timer for 1 h 30 min"); is_("set a timer for an hour and a half", "Start a timer for 1 h 30 min"); is_("set a timer for half an hour", "Start a timer for 30 min"); is_("set a timer for two and a half minutes", "Start a timer for 2 min 30 s"); is_("wake me up in 20 minutes", "Start a timer for 20 min"); is_("set a timer for 5 minutes and open chrome", says("set a timer for 5 minutes") + " | " + says("open chrome")); is_("search for shoes in a new tab", "Google: shoes"); is_("play the next episode", "-"); check("voice: what is typed keeps its capitals and commas", AsSaid("hello how are you", "Type Hello, how are you?") == "Hello, how are you?" && AsSaid("good morning", "Type good morning.") == "good morning" && AsSaid("i am here come soon", "Write I am here. Come soon.") == "I am here. Come soon." && AsSaid("hello", "Open Notepad and type Hello and press enter.") == "Hello" && AsSaid("five", "type 5") == "five"); is_("search for cats on youtube and play the first video", "-"); is_("click the first link", "-"); is_("click the last name", "Click \u201Clast name\u201D"); is_("select this paragraph", "-"); is_("select the last word", "The last word is selected"); is_("a bit louder", "Louder"); is_("go back to the previous page", "Back"); is_("go to the end of the document", "At the bottom"); is_("save this file", "Saved"); is_("paste it here", "Pasted"); is_("new paragraph", says("new line twice")); is_("change the wallpaper", "Another wallpaper"); is_("show my clipboard", "Your clipboard"); is_("stop recording", "Nothing is being recorded"); is_("delete this line", "Line deleted"); is_("how long is left", FocusTimer.Active ? Spoken_() : "No timer is running"); is_("continue the story", "-"); if (!FocusTimer.Active) { var had = FocusTimer.Mode; FocusTimer.Mode = FocusTimer.Kind.Timer; FocusTimer.Left = TimeSpan.FromSeconds(250); is_("how much time is left on the timer", "4 min 10 s left"); is_("pause the timer", "Timer paused, 4 min 10 s left"); FocusTimer.Left = TimeSpan.Zero; FocusTimer.Mode = had; } is_("turn bluetooth off", "Bluetooth off"); is_("turn on wifi", "Wi-Fi on"); is_("turn the volume up a little", "Louder"); is_("go to tab 3", "Tab 3"); is_("bookmark this page", "Bookmark this page"); is_("open whatsapp and search for mom", "-"); is_("open chrome and search for lofi", says("open chrome") + " | Google: lofi"); is_("what is 25 times 4", says("25*4")); is_("add a task buy milk", "Add the task \u201Cbuy milk\u201D"); is_("open a new tab and go to gmail.com", "New tab | Opening gmail.com"); is_("select all and copy", "All selected | Copied"); is_("open youtube and search for lofi music", "YouTube: lofi music"); is_("search for cats and dogs", "Google: cats and dogs"); is_("right click on report", "Right-click \u201Creport\u201D"); is_("scroll down a bit more", "Scrolled down"); is_("find cat in this page", "Find \u201Ccat\u201D on the page"); is_("remind me tomorrow at 9 to pay rent", "Add the task \u201Cpay rent\u201D for tomorrow 9:00");
        check("voice: numbers in words, and keys by name", Digits("one hundred") == "100" && Digits("twenty five") == "25" && Digits("two hundred") == "200" && Chord("alt f4").SequenceEqual(new[] { 0x12, 0x73 }) && Chord("page down").SequenceEqual(new[] { 0x22 }) && Chord("banana") == null);
        var apps = new[] { "Google Chrome", "Visual Studio Code", "Microsoft Word", "WordPad", "Notepad++", "Chrome Remote Desktop" }; Func<string, string> best = x => Best(apps, a => a, x); check("voice: an app by a part of its name", best("chrome") == "Google Chrome" && best("word") == "Microsoft Word" && best("visual studio") == "Visual Studio Code" && best("notepad plus plus") == "Notepad++" && best("photoshop") == null);
        check("voice: beside a running task, what changes it and what is another one", new[] { "no the other one", "make it shorter", "and then save it", "actually write it in hindi" }.All(Adds.IsMatch) && !new[] { "open chrome", "also open chrome", "what is the weather in delhi", "nothing compares", "notepad please" }.Any(Adds.IsMatch) && Aside.Replace("and also open chrome", "") == "open chrome" && Aside.Replace("at the same time next song", "") == "next song" && Aside.Replace("android news", "") == "android news");
        { string said = "Tomorrow it will rain in the morning, and the afternoon stays dry with some clouds."; check("voice: its own words are not yours, yours are heard over them", Over(said, "Tomorrow it will rain in the mourning and the after noon") == 0 && Over(said, "row it will rain in the morning") == 0 && Over(said, "It's a") == 0 && Over(said, "Even crawl") == 1 && Over(said, "it will rain in the stop") == 1 && Over(said, "the afternoon stays wait stop") == 1 && Over(said, "it will rain open chrome") == 2 && Over(said, "in the morning tell me about cricket") == 3 && Unsaid(said, "rain in the morning. Open Chrome") == "open chrome" && Unsaid(said, said) == "" && Over("reading a text, recognising a face", "Such as reading a text, record.") == 0 && Over("reading a text, recognising a face", "reading a text, stop") == 1 && Over("reading a text, recognising a face", "reading a text mute") == 2); }
        Calls = "Computer, hey Jarvis, open"; try { check("voice: your own wake words, and orders are none", Named("Computer, open Chrome") && Rest("Computer, open Chrome") == "open Chrome" && Rest("Hey computer open Chrome") == "open Chrome" && Named("okay hey jarvis") && !Named("open Chrome") && !Named("we compare it") && Rest("Hey G-Notch, next song") == "next song" && Fits("abc") != null && Fits("stop listening") != null && Fits("alexandra") == null); } finally { Calls = null; }
        is_("clear that", "Cleared"); is_("delete the last sentence", "The last sentence is gone"); is_("replace cats with dogs", "\u201Cdogs\u201D instead of \u201Ccats\u201D"); Person.Test(check);
        Tongue.Test(check); Mode.Test(check); Modes.Test(check); Pointer.Test(check); check("who works: a message for no window ends nothing", WhoWorks.Test()); Router.Test(check); Pilot.Test(check); Scribe.Test(check); NotchShape.Test(check); Numbers.Test(check);
        check("voice: hands-free starts and ends by word", new[] { "hands free", "turn on hands-free mode", "freefall mode", "start free form mode", "keep listening", "skydive mode" }.All(x => Begins.IsMatch(Clean(x)) && !Ends.IsMatch(Clean(x))) && new[] { "Stop listening.", "turn off hands free", "close freefall mode", "hands-free off", "that's all" }.All(x => Ends.IsMatch(Clean(x)) && !Begins.IsMatch(Clean(x))) && !new[] { "free", "stop", "stop the music", "open free download manager" }.Any(x => Begins.IsMatch(x) || Ends.IsMatch(x))); is_("show numbers", "Say click and a number"); check("voice: plain orders need no second opinion, apps and closing do", new[] { "Minimize.", "Volume up.", "Next song" }.All(Sure) && !new[] { "Open Claude.", "Close this window.", "Shut down.", "Lock", "" }.Any(Sure)); check("voice: a second opinion for words of your own", Known("volume up") && Known("show numbers") && !Known("search for shoes") && !Known("type hello") && !Known("gibberish of sorts"));
        check("voice: a name that only sounds like it", new[] { "cloud|Claude", "crome|Google Chrome", "what's up|WhatsApp", "spotty fi|Spotify", "disk cord|Discord", "note bad|-" }.All(p => (Best(new[] { "Claude", "Google Chrome", "WhatsApp", "Spotify", "Discord", "Microsoft Word", "Wired", "Notepad" }, a => a, p.Split('|')[0], true) ?? "-") == p.Split('|')[1]) && string.Join("|", (Nearly("valume up") ?? new List<Step>()).Select(x => x.Says)) == "Louder" && Nearly("so it was open all day long and loud") == null);
        check("voice: its name however it is written, and not in other talk", new[] { "Hey G-Notch, open Chrome.", "AG notch, open Chrome", "Hey, Gnoch. Open Chrome!", "A-G-Notch open Chrome", "A.G. Nosh, Open Chrome.", "so anyway. Hey G-Notch open Chrome", "Hey Germu, open Chrome." }.All(x => Named(x) && Clean(Rest(x)) == "open chrome") && Rest("Hey G-Notch.") == "" && !new[] { "Hey guys, welcome back", "I took a note", "He is not here", "Hey, not now", "open Chrome" }.Any(Named) && Rest("Open example.com.") == "Open example.com");
        string file = Path.Combine(dir, "hey.wav"); if (English == null) return; var heard = new List<string>(); using (var v = new SpeechSynthesizer())
        {
            if (!v.GetInstalledVoices().Any(x => x.Enabled && x.VoiceInfo.Culture.TwoLetterISOLanguageName == "en")) return; v.SelectVoiceByHints(VoiceGender.NotSet, VoiceAge.NotSet, 0, new CultureInfo("en-US")); v.SetOutputToWaveFile(file);
            foreach (string x in new[] { "Hey G notch.", "Close Chrome.", "Hey G notch, open Chrome.", "Hey guys, welcome back. Today we close the window and open a new shop.", "Hi Germu, volume down.", "Open Chrome." }) { var b = new PromptBuilder(); b.AppendText(x); b.AppendBreak(TimeSpan.FromSeconds(1.2)); v.Speak(b); }
        }
        var done = new System.Threading.ManualResetEvent(false); using (var e = Ears.Engine(English)) { Grammar o; Teach(e, apps.SelectMany(Names), out o); e.SpeechRecognized += (s, a) => { if (a.Result.Confidence >= .55) heard.Add(a.Result.Text); if (a.Result.Text == "hey g notch") o.Enabled = true; else if (heard.Count == 2) o.Enabled = false; }; e.RecognizeCompleted += (s, a) => done.Set(); e.SetInputToWaveFile(file); e.RecognizeAsync(RecognizeMode.Multiple); done.WaitOne(30000); } File.Delete(file);
        check("voice: it wakes at its name, also with an order behind it, and not at other talk (" + string.Join(", ", heard) + ")", string.Join("|", heard) == "hey g notch|close chrome|hey g notch open chrome|hi germu volume down");
    }

    // the whole way from the sound to the words, at the speed of real speech: whispered, loud, with a hissing fan, and with a knock and talk that is not for it
    internal static void TestEars(Action<string, bool> check, string dir)
    {
        if (!Whisper.Here) return; var w0 = System.Diagnostics.Stopwatch.StartNew(); Steps("open chrome"); long first = w0.ElapsedMilliseconds;   /* the list of apps is there before it listens, as in the app itself */ string file = Path.Combine(dir, "ears.wav"); var f = new System.Speech.AudioFormat.SpeechAudioFormatInfo(Ears.Rate, System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono); var m = new MemoryStream();
        using (var v = new SpeechSynthesizer()) { v.SetOutputToAudioStream(m, f); foreach (string x in new[] { "Hello everybody, today we open a new shop.", "Hey G notch.", "Open Chrome.", "Close this window.", "Search YouTube for relaxing piano.", "Set a timer.", "Ten minutes." }) { var b = new PromptBuilder(); b.AppendText(x); b.AppendBreak(TimeSpan.FromSeconds(x.StartsWith("Hello") ? 2 : 1.5)); v.Speak(b); } }
        var raw = m.ToArray(); var done = new List<string>(); int named = 0; var r = new Random(2); var trace = new List<string>(); var e = new Ears { Named = () => named++, Trace = t => { lock (trace) trace.Add(t); } }; e.Known = t => Known(Clean(t)); e.Done = t => { string c = Clean(t); lock (done) done.Add(Lasting(c) ?? c); if (c == "set a timer") asks = Steps(c)[0]; /* as in the app: now a length counts as an answer */ };
        e.Open(put => { var w = System.Diagnostics.Stopwatch.StartNew(); int n = Ears.Piece * 2; for (int at = -n * 30; at < raw.Length + n * 40; at += n) { var b = new byte[n]; for (int i = 0; i < n; i += 2) { double x = at + i >= 0 && at + i + 1 < raw.Length ? BitConverter.ToInt16(raw, at + i) * (at < raw.Length / 2 ? .05 : .3) : at + i > raw.Length + n * 20 && at + i < raw.Length + n * 21 ? (r.NextDouble() - .5) * 12000 : 0; short s = (short)Math.Max(-32768, Math.Min(32767, x + (r.NextDouble() - .5) * 160)); b[i] = (byte)s; b[i + 1] = (byte)(s >> 8); } put(b); int due = (at / n + 31) * 50 - (int)w.ElapsedMilliseconds; if (due > 0) System.Threading.Thread.Sleep(due); } });
        var clock = System.Diagnostics.Stopwatch.StartNew(); while (clock.ElapsedMilliseconds < raw.Length / 32 + 4500) System.Threading.Thread.Sleep(100); e.Dispose(); asks = null; Whisper.Stop(); string got; lock (done) got = string.Join("|", done); trace.Add("the list of apps took " + first + " ms"); File.WriteAllLines(file + ".txt", trace);
        check("voice: said quietly and aloud, every word as it was said, and nothing else (" + named + ": " + got + ")", named == 1 && got.TrimStart('|') == "open chrome|close this window|search youtube for relaxing piano|set a timer|timer 10 minutes");
    }

    // hands-free: orders without the name, also after a long silence; over a song only with it
    internal static void TestStay(Action<string, bool> check, string dir)
    {
        if (!Whisper.Here) return; Steps("open chrome"); var f = new System.Speech.AudioFormat.SpeechAudioFormatInfo(Ears.Rate, System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono); var m = new MemoryStream(); long song = 0; m.Write(new byte[Ears.Rate * 4], 0, Ears.Rate * 4);
        using (var v = new SpeechSynthesizer()) { v.SetOutputToAudioStream(m, f); foreach (string x in new[] { "Open Chrome.|25", "Close this window.|5", "Maximize.|4", "Hey G notch.|1.5", "Next song.|3" }) { var q = x.Split('|'); var b = new PromptBuilder(); b.AppendText(q[0]); b.AppendBreak(TimeSpan.FromSeconds(double.Parse(q[1], CultureInfo.InvariantCulture))); v.Speak(b); if (q[0].StartsWith("Close")) song = m.Length - Ears.Rate * 5; } }
        var raw = m.ToArray(); var done = new List<string>(); var trace = new List<string>(); int named = 0; long at_ = 0; var r = new Random(2); var e = new Ears { Stay = true, Named = () => named++, Playing = () => at_ > song, Trace = t => { lock (trace) trace.Add(t); }, Known = t => Known(Clean(t)) }; e.Done = t => { lock (done) done.Add(Clean(t)); }; e.Listen(true);
        e.Open(put => { var w = System.Diagnostics.Stopwatch.StartNew(); int n = Ears.Piece * 2; for (int at = 0; at + n <= raw.Length; at += n) { at_ = at; var b = new byte[n]; for (int i = 0; i < n; i += 2) { short s = (short)(BitConverter.ToInt16(raw, at + i) * .3 + (r.NextDouble() - .5) * 160); b[i] = (byte)s; b[i + 1] = (byte)(s >> 8); } put(b); int due = at / n * 50 - (int)w.ElapsedMilliseconds; if (due > 0) System.Threading.Thread.Sleep(due); } System.Threading.Thread.Sleep(3000); });
        System.Threading.Thread.Sleep(raw.Length / 32 + 2500); e.Dispose(); Whisper.Stop(); string got; lock (done) got = string.Join("|", done.Where(x => x.Length > 0)); lock (trace) File.WriteAllLines(Path.Combine(dir, "stay.txt"), trace); check("voice: hands-free hears you after 25 silent seconds, and over a song only by its name (" + named + ": " + got + ")", named == 1 && got == "open chrome|close this window|next song");
    }

    // it speaks and hears itself; somebody else says "stop", or gives an order, over it
    internal static void TestOver(Action<string, bool> check, string dir)
    {
        if (!Whisper.Here) return; Steps("open chrome"); const string said = "Artificial intelligence lets computers do tasks that normally need people, such as reading a text, recognising a face in a picture, or planning the best way home through heavy traffic."; var f = new System.Speech.AudioFormat.SpeechAudioFormatInfo(Ears.Rate, System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono);
        Func<string, bool, byte[]> say = (x, other) => { var m = new MemoryStream(); using (var v = new SpeechSynthesizer()) { if (other) try { v.SelectVoiceByHints(v.Voice.Gender == VoiceGender.Female ? VoiceGender.Male : VoiceGender.Female); } catch (Exception) { } v.SetOutputToAudioStream(m, f); v.Speak(x); } return m.ToArray(); }; var own = say(said, false); var trace = new List<string>(); var got = new List<string>(); int n = Ears.Piece * 2; var r = new Random(3);
        foreach (string x in new[] { "", "Stop.", "Open Chrome.", "What will the weather be like in Delhi tomorrow?" })
        {
            var you = x.Length > 0 ? say(x, true) : new byte[0]; int k = 0, at_ = 0, cut = 0, begin = Ears.Rate * 2 * 4; var done = new List<string>(); var e = new Ears { Stay = true, Own = true, Trace = t => { lock (trace) trace.Add(t); }, Known = t => Known(Clean(t)) }; e.Over = t => Over(said, t); e.Over_ = stop => { k = stop ? 1 : 2; cut = at_; }; e.Done = t => { lock (done) done.Add(Clean(Unsaid(said, t))); }; e.Listen(true);
            int all = x.Length == 0 ? own.Length : begin + you.Length + Ears.Rate * 2 * 5; e.Open(put => { var w = System.Diagnostics.Stopwatch.StartNew(); for (int at = 0; at + n <= all; at += n) { at_ = at; var b = new byte[n]; for (int i = 0; i < n; i += 2) { int p = at + i; double z = (r.NextDouble() - .5) * 160; if (k == 0 && p + 1 < own.Length) z += BitConverter.ToInt16(own, p) * .15; if (p >= begin && p - begin + 1 < you.Length) z += BitConverter.ToInt16(you, p - begin) * .3; short s = (short)Math.Max(-32768, Math.Min(32767, z)); b[i] = (byte)s; b[i + 1] = (byte)(s >> 8); } put(b); int due = at / n * 50 - (int)w.ElapsedMilliseconds; if (due > 0) System.Threading.Thread.Sleep(due); } System.Threading.Thread.Sleep(1500); });
            System.Threading.Thread.Sleep(all / 32 + 1200); e.Dispose(); lock (done) got.Add(k + (k > 0 ? " after " + ((cut - begin) / 32000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s" : "") + " " + string.Join("+", done.Where(t => t.Length > 0))); lock (trace) trace.Add("== " + x + " -> " + got.Last());
        }
        Whisper.Stop(); lock (trace) File.WriteAllLines(Path.Combine(dir, "over.txt"), trace); check("voice: stops when you speak over it, and not because of itself (" + string.Join("|", got) + ")", got[0] == "0 " && got[1].StartsWith("1 ") && got[1].EndsWith(" s ") && (got[2].StartsWith("1 ") || got[2].StartsWith("2 ") && got[2].EndsWith(" open chrome")) && got[3].StartsWith("2 ") && got[3].EndsWith(" what will the weather be like in delhi tomorrow"));
    }

    // recordings of a real voice, <language>5.wav with the name first, the whole way through; what was understood goes into said.txt
    internal static void TestSaid(string dir, string lang)
    {
        Settings.Hold("voice.lang", lang); Steps("open chrome"); var m = new MemoryStream(); foreach (int i in new[] { 5, 1, 2, 3, 4 }) { var b = File.ReadAllBytes(Path.Combine(dir, lang + i + ".wav")); m.Write(b, 58, b.Length - 58 & ~1); m.Write(new byte[Ears.Rate * 3], 0, Ears.Rate * 3); }
        var raw = m.ToArray(); var l = new List<string>(); Action<string> note = t => { lock (l) l.Add(t); }; var e = new Ears { Named = () => note("named"), Trace = t => note("  " + t) }; e.Known = t => Known(Clean(Tongue.Meaning(t))); e.Done = t => { var s = Steps(Clean(Tongue.Meaning(t))); note("DONE " + t + " = " + Tongue.Meaning(t) + " = " + (s == null ? "-" : string.Join(" | ", s.Select(x => x.Says)))); };
        e.Open(put => { var w = System.Diagnostics.Stopwatch.StartNew(); int n = Ears.Piece * 2; for (int at = 0; at + n <= raw.Length; at += n) { var b = new byte[n]; Buffer.BlockCopy(raw, at, b, 0, n); put(b); int due = at / n * 50 - (int)w.ElapsedMilliseconds; if (due > 0) System.Threading.Thread.Sleep(due); } System.Threading.Thread.Sleep(3000); });
        System.Threading.Thread.Sleep(raw.Length / 32 + 2500); e.Dispose(); note("memory " + System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 / 1000000 + " MB"); Tongue.Stop(); Whisper.Stop(); note("after " + System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 / 1000000 + " MB"); lock (l) File.WriteAllLines(Path.Combine(dir, "said-" + lang + ".txt"), l);
    }

    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (!Regex.IsMatch(q, "^(listen|hey|hey (g-?notch|germu)|what can i say|voice|voice (control|commands?))$", RegexOptions.IgnoreCase)) yield break; bool now = (ear != null || ears != null) && !q.StartsWith("what", StringComparison.OrdinalIgnoreCase);
        yield return new Orders.Order { Glyph = "\uE720", Text = now ? "Listen to me now" : "What you can say", Kind = State, Act = () => { if (now) Wake(); else ConfigWindow.OpenPage("Voice"); } };
    }
    static void TongueRow(StackPanel c)
    {
        var get = new Border(); Action<string> says_ = t => ((TextBlock)get.Child).Text = t; var side = new StackPanel { Orientation = Orientation.Horizontal }; Action look = () =>
        {
            string l = Tongue.Lang; side.Children.Remove(get); if (l.Length == 0 || Tongue.Here(l)) return; get = Set.Button("Get it (" + Tongue.Size(l) + " MB)", async () =>
            {
                if (fetching) return; fetching = true; try { await Tongue.Fetch(l, k => App.UI.BeginInvoke(new Action(() => says_((int)(k * 100) + "%")))); says_("Done"); }
                catch (Exception e) { App.Log("tinyasr: " + e); says_("Try again"); Osd.Show("\uE783", (e.InnerException ?? e).Message, -1); } finally { fetching = false; }
            }, true); get.Margin = new Thickness(0, 0, 10, 0); side.Children.Insert(0, get);
        };
        side.Children.Add(Set.Choice(Tongue.Names, Array.IndexOf(Tongue.Codes, Tongue.Lang), n => { Settings.Set("voice.lang", Tongue.Codes[n]); look(); })); look();
        Set.Row(c, "Your orders are in", "Its name stays \u201CHey G-Notch\u201D. With Hindi or Malayalam you can still speak English, or both in one sentence. They use tinyasr, a small free speech model that runs only on this PC.", side);
    }
    // ---- its page in the settings ----
    public static void Page(StackPanel p)
    {
        var c = Set.Card(p); Set.SwitchRow(c, "Hey G-Notch", "Say \u201CHey G-Notch\u201D, \u201CHi G-Notch\u201D or \u201CHey Germu\u201D, and then what to do, quietly or loudly. The microphone stays on for it, and Windows may not show its microphone sign. The words are understood on this PC; nothing is recorded, and nothing is sent unless you connect your own AI below. Deaf while the PC is locked.", "voice.on", Settings.Bool("voice.on", false));
        if (!Whisper.Here)
        {
            string size = " (" + Whisper.Size / 1000000 + " MB)"; var word = "Get it"; Border get = null; Action<string> says_ = t => ((TextBlock)get.Child).Text = t; get = Set.Button(word + size, async () =>
            {
                if (fetching) return; fetching = true; try { await Whisper.Fetch(k => App.UI.BeginInvoke(new Action(() => says_((int)(k * 100) + "%")))); says_("Done"); if (on) Open(); }
                catch (Exception e) { App.Log("whisper: " + e); says_("Try again"); Osd.Show("\uE783", (e.InnerException ?? e).Message, -1); } finally { fetching = false; }
            }, true);
            Set.Row(c, "Better hearing", "Whisper, a free speech model. It understands you much better, also when you speak quietly, and only on this PC. It comes from its makers on github.com and huggingface.co, and is checked before use.", get);
        }
        else Set.SwitchRow(c, "Listen while sound plays", "Off: songs and videos on this PC can't wake it, and it rests while they play.", "voice.songs", Settings.Bool("voice.songs", false)); if (Whisper.Here) TongueRow(c);
        Set.Row(c, "Hands-free", "It goes on listening, without its name, until you say \u201Cstop listening\u201D. Or say \u201CHey G-Notch, hands-free\u201D. While a song or a video plays, it wants its name first. It then works like a person: you see the cursor go to what it clicks, apps open from the Start menu, and text is typed. Touch the mouse and it waits. A small light under the notch shows that it is on.", Set.Button(free ? "Stop" : "Start", () => { Hold(!free); }, !free));
        Set.SwitchRow(c, "Answer aloud", "With a voice of Windows, besides the words in the notch.", "voice.say", Settings.Bool("voice.say", false));
        var says = Set.T(State, 12.5, false, Skin.Soft); says.VerticalAlignment = VerticalAlignment.Center; Action now = () => { says.Text = State; says.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }; now(); Changed += now; says.Unloaded += (s, e) => Changed -= now; string kept = Settings.Get("voice.names", ""); var names = Set.Input("computer, hey jarvis", kept, 270); var nb = Set.Box(names); nb.MaxLength = 160;
        Set.Row(c, "Your own wake words", "Words or names that call it as well, up to five with commas between them. Longer and rarer ones work best.", names);
        Action save = () => { var parts = nb.Text.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); string bad = parts.Count > 5 ? "Five at most" : parts.Select(Fits).FirstOrDefault(x => x != null), now_ = string.Join(", ", parts); if (bad != null) { Osd.Show("\uE783", bad, -1); return; } if (now_ == kept) return; kept = now_; Settings.Set("voice.names", now_); if (on && ear != null) Open(); Osd.Show("\uE720", now_.Length == 0 ? "Only its own names now" : "It listens to that now", -1); };
        nb.LostKeyboardFocus += (s, e) => save(); nb.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { save(); e.Handled = true; } }; says.Margin = new Thickness(4, 8, 0, 0); p.Children.Add(says);
        Router.Page(p); p.Children.Add(Set.Head("What you can say")); var l = Set.Card(p);
        foreach (var x in Ideas) Set.Row(l, x[0], x[1], new Border());
        p.Children.Add(Set.Note("Several at once work too: \u201CHey G-Notch, open Chrome and search for lofi music\u201D. After an answer it listens a few seconds longer, without its name. Shutting down, restarting and the like ask first."));
    }
    internal static readonly string[][] Ideas = { new[] { "Apps and folders", "Open Chrome. Close Spotify. Switch to Word. Open downloads. Open YouTube." }, new[] { "Tabs and pages", "New tab. Close tab. Next tab. Go back. Refresh. Scroll down three times. Zoom in." }, new[] { "Windows", "Minimize. Maximize. Close this window. Left half. Show desktop. Switch window." }, new[] { "Search", "Search for cheap flights. Search YouTube for piano. Play lofi on YouTube." }, new[] { "Write and click", "Type good morning. New line. Copy. Paste. Undo. Press control S. Click Send. Show numbers, then click 3." }, new[] { "Edit a text", "Clear the text. Delete the last sentence. Delete the last word. Replace cats with dogs. Undo." }, new[] { "Sound and light", "Volume 30. Louder. Mute. Next song. Pause. Brightness 60. Dark mode." }, new[] { "Your day", "Set a timer for 10 minutes. Remind me to call mom. Note buy milk. Will it rain? What's the weather? What time is it?" }, new[] { "The PC", "Take a screenshot. Lock the PC. Sleep. Shut down." } };
}

// Germu listens in the notch: she tilts her head, and three strands of light follow your voice.
class HeyFace : OsdAct
{
    const double Dog = 52, Rib = 92, H = 58; readonly Pup pup = new Pup { Width = Dog, Height = 44, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock big = UI.Text("", 14, UI.White, FontWeights.SemiBold), small = UI.Text("", 11.5, UI.Grey, FontWeights.Normal); readonly Ribbon light = new Ribbon { Width = Rib, Height = H - 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }; readonly SpringRun run; readonly TranslateTransform rise = new TranslateTransform(); double loud, shown, t, y = 1, v, open = 1, vo; bool leaving;
    public HeyFace()
    {
        run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); Loaded += (s, e) => run.Go(); big.MaxWidth = small.MaxWidth = 300; big.TextTrimming = small.TextTrimming = TextTrimming.CharacterEllipsis; small.Margin = new Thickness(0, 1, 0, 0);
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { pup, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), MinWidth = 118, RenderTransform = rise, Children = { big, small } }, light, stop } }); foreach (UIElement x in new UIElement[] { pup, big, small, light }) x.IsHitTestVisible = false;
        stop.Child = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(2.5), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; stop.MouseEnter += (s, e) => stop.Background = UI.B(0xFFE5484D); stop.MouseLeave += (s, e) => stop.Background = UI.B(0x40FFFFFF); stop.MouseLeftButtonUp += (s, e) => { e.Handled = true; HeyNotch.Hold(false); }; Hands.Call(stop, "Stop listening");
    }
    // calm: hands-free with nobody speaking. It lies still, so it costs nothing
    public bool Calm; readonly Border stop = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = UI.B(0x40FFFFFF), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Stop listening", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
    public override double Wide { get { var all = new Size(double.PositiveInfinity, double.PositiveInfinity); big.Measure(all); small.Measure(all); return Dog + 10 + Math.Max(118, Math.Max(big.DesiredSize.Width, small.DesiredSize.Width)) + 12 + Rib + 30 + (stop.Visibility == Visibility.Visible ? 38 : 0); } }
    public override double Tall { get { big.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Math.Max(H, big.DesiredSize.Height + 38); } }   // an answer of the AI can take five lines
    public void Say(string a, string b, Mood m, bool live = false) { stop.Visibility = HeyNotch.HandsFree || Pilot.Busy ? Visibility.Visible : Visibility.Collapsed; bool other = big.Text != a && !live; big.Text = a; small.Text = b; bool much = a.Length > 44; big.TextWrapping = much ? TextWrapping.Wrap : TextWrapping.NoWrap; big.MaxWidth = small.MaxWidth = much ? 380 : 300; big.MaxHeight = 104; big.FontSize = much ? 13 : 14; pup.Show(m, 0, Mascot.On.Any); if (other && Motions.Full) { y = 10; v = 0; } leaving = false; run.Go(); }
    public void Loud(double k) { if (Calm && k < .12) return; loud = Math.Max(loud, Math.Min(1, k * 1.8)); run.Go(); }
    public override void Go() { run.Go(); }
    public override void Gather() { leaving = true; run.Go(); }
    internal bool Step(double dt)
    {
        loud *= Math.Exp(-dt * 3.2); shown += (loud - shown) * Math.Min(1, dt * 14); if (Motions.Any) t += dt * (.7 + 2.4 * shown); for (double left = dt; left > 0; left -= .004) { double d = Math.Min(.004, left); Notch.Step(ref y, ref v, 0, d, 260, 21); Notch.Step(ref open, ref vo, leaving ? 0 : 1, d, 360, 38); }
        rise.Y = y; Opacity = Math.Max(0, Math.Min(1, open)); light.Set(t, .16 + .84 * shown); run.Least = !leaving && shown < .06 && loud < .06 && Math.Abs(y) < .05 && Math.Abs(open - 1) < .01 ? .03 : 0; return leaving ? open > .01 : Motions.Any && IsVisible && (!Calm || shown > .03) || Math.Abs(y) > .05;
    }
    internal class Ribbon : FrameworkElement
    {
        static readonly Pen[] pens = new[] { 0x00F0FF, 0xB14CFF, 0xFF2BD6 }.Select(c => { var k = App.Color_(c); var b = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, k.R, k.G, k.B), 0), new GradientStop(k, .3), new GradientStop(k, .7), new GradientStop(Color.FromArgb(0, k.R, k.G, k.B), 1) }, 0); b.Freeze(); return b; }).SelectMany(b => new[] { new Pen(b, 7), new Pen(b, 1.8) }).ToArray(); double t, k;
        public void Set(double t, double k) { this.t = t; this.k = k; InvalidateVisual(); }
        protected override void OnRender(DrawingContext g)
        {
            double w = ActualWidth, h = ActualHeight; for (int i = 0; i < 3; i++)
            {
                var s = new StreamGeometry(); using (var c = s.Open()) for (int n = 0; n <= 30; n++) { double x = n / 30.0, e = Math.Sin(Math.PI * x); var p = new Point(x * w, h / 2 + h * .46 * k * e * Math.Sin(x * (7 + i * 1.7) + t * (3.1 + i * .9) + i * 2.1)); if (n == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); } s.Freeze();
                g.PushOpacity(.22); g.DrawGeometry(null, pens[i * 2], s); g.Pop(); g.DrawGeometry(null, pens[i * 2 + 1], s);
            }
        }
    }
    internal static Window Film()
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 1 }; foreach (var x in new[] { Tuple.Create("Listening\u2026", "Say what to do", Mood.Tilt, .15), Tuple.Create("Opening Google Chrome", "open chrome", Mood.Happy, .9), Tuple.Create("Shut down the PC?", "Say yes or no", Mood.Surprised, .3), Tuple.Create("The moon is about 384,000 kilometres away. Light needs a little more than a second for that, and a rocket about three days.", "how far away is the moon", Mood.Happy, .4), Tuple.Create("I don't know how to do that yet", "\u201Cbook me a flight to the moon\u201D", Mood.Surprised, .6) }) { var f = new HeyFace(); f.Say(x.Item1, x.Item2, x.Item3); f.run.Stop(); f.y = 0; f.rise.Y = 0; f.light.Set(1.3 + x.Item4, .16 + .84 * x.Item4); g.Children.Add(Polished.Pill(f, f.Wide, f.Tall)); } return new Window { Content = g };
    }
}
