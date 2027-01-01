using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

// Timer / Pomodoro / Stopwatch. One runs at a time; the notch shows it while it runs.
static class FocusTimer
{
    public enum Kind { Timer, Pomodoro, Stopwatch }
    public static Kind Mode = Kind.Pomodoro;
    public static bool Running, OnBreak;
    public static TimeSpan Left, Elapsed, Total;   // Total: length of the current countdown, for the notch ring
    public static int Rounds;
    public static event Action Changed;
    static DateTime last;
    static readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

    static FocusTimer() { tick.Tick += (s, e) => Tick(); }

    public static bool Active { get { return Running || Left > TimeSpan.Zero || Elapsed > TimeSpan.Zero; } }

    public static void StartTimer(double minutes) { Mode = Kind.Timer; Left = Total = TimeSpan.FromMinutes(minutes); Go(); }
    public static void StartPomodoro() { Mode = Kind.Pomodoro; OnBreak = false; Subjects.Round(); Left = Total = TimeSpan.FromMinutes(Settings.PomodoroWork); Go(); }
    // Pomodoro: jump to the break (or back to focus) now; a plain timer just ends
    public static void Skip() { if (Mode == Kind.Stopwatch) return; Left = TimeSpan.FromMilliseconds(1); Go(); }
    // 0..1 of the countdown still to go (the stopwatch fills once a minute)
    public static double Fraction { get { return Mode == Kind.Stopwatch ? Elapsed.Seconds / 60.0 : Total > TimeSpan.Zero ? Math.Max(0, Math.Min(1, Left.TotalSeconds / Total.TotalSeconds)) : 0; } }
    public static string Phase { get { return Mode == Kind.Stopwatch ? "Stopwatch" : Mode == Kind.Timer ? "Timer" : OnBreak ? "Break" : "Focus"; } }
    public static readonly List<TimeSpan> Laps = new List<TimeSpan>();   // when each was taken, oldest first
    public static void Lap() { if (Mode != Kind.Stopwatch || !Running || Laps.Count >= 200) return; Laps.Add(Elapsed); Keep(); Fire(); }
    public static void StartStopwatch() { Mode = Kind.Stopwatch; Elapsed = TimeSpan.Zero; Laps.Clear(); Go(); }
    public static void Pause() { Running = false; tick.Stop(); Keep(); Fire(); }
    public static void Resume() { if (Active) Go(); }
    public static void Reset() { Running = false; Laps.Clear(); tick.Stop(); Left = Elapsed = TimeSpan.Zero; OnBreak = false; Rounds = 0; Subjects.Clear(); Keep(); Fire(); }

    public static bool InRound { get { return Running && Mode == Kind.Pomodoro && !OnBreak; } }
    static void Go() { Running = true; last = DateTime.UtcNow; tick.Start(); Keep(); Fire(); }

    // What runs is written down whenever it starts, stops or changes, with the moment: after a restart it goes on as if nothing had been
    internal class Kept { public Kind Mode; public bool Running, OnBreak; public TimeSpan Left, Elapsed, Total; public int Rounds; public DateTime At; }
    static bool keeping;
    static void Keep() { if (keeping) Settings.Set("focus.run", Active ? Write(new Kept { Mode = Mode, Running = Running, OnBreak = OnBreak, Left = Left, Elapsed = Elapsed, Total = Total, Rounds = Rounds, At = DateTime.UtcNow }) : "", "focus.laps", WriteLaps(Laps)); }
    internal static string WriteLaps(List<TimeSpan> l) { return string.Join(",", l.Select(t => t.Ticks / 10000)); }
    internal static List<TimeSpan> ReadLaps(string s, TimeSpan most) { long ms; return (s ?? "").Split(',').Where(x => long.TryParse(x, out ms) && ms >= 0 && ms <= most.TotalMilliseconds).Select(x => TimeSpan.FromMilliseconds(long.Parse(x))).OrderBy(t => t).Take(200).ToList(); }
    internal static string Write(Kept k) { return string.Join("|", new long[] { (int)k.Mode, k.Running ? 1 : 0, k.OnBreak ? 1 : 0, k.Left.Ticks, k.Elapsed.Ticks, k.Total.Ticks, k.Rounds, k.At.Ticks }); }
    internal static Kept Read(string s)
    {
        var p = (s ?? "").Split('|'); var n = new long[8]; if (p.Length != 8) return null; const long day = TimeSpan.TicksPerDay; for (int i = 0; i < 8; i++) if (!long.TryParse(p[i], out n[i]) || n[i] < 0) return null;
        return n[0] > 2 || n[3] > 30 * day || n[4] > 300 * day || n[5] > 30 * day || n[6] > 999 || n[7] > DateTime.MaxValue.Ticks ? null : new Kept { Mode = (Kind)n[0], Running = n[1] == 1, OnBreak = n[2] == 1, Left = new TimeSpan(n[3]), Elapsed = new TimeSpan(n[4]), Total = new TimeSpan(n[5]), Rounds = (int)n[6], At = new DateTime(n[7], DateTimeKind.Utc) };
    }
    // the same at a later moment. Below zero in Left: it ran out that long ago
    internal static Kept Then(Kept k, DateTime now) { if (k.Running && now > k.At) { if (k.Mode == Kind.Stopwatch) k.Elapsed += now - k.At; else k.Left -= now - k.At; k.At = now; } return k; }
    public static void Back()
    {
        var k = Read(Settings.Get("focus.run", "")); keeping = true; if (k == null || Active) return; bool timer = k.Mode == Kind.Timer; k = Then(k, DateTime.UtcNow);
        if (k.Mode != Kind.Stopwatch && k.Left <= TimeSpan.Zero) { Keep(); if (timer) { if (k.Left > TimeSpan.FromMinutes(-10)) { System.Media.SystemSounds.Asterisk.Play(); Osd.Show("\uE916", "Timer done", -1); } else Notify.Own("germu.alarm", "Your timer was done at " + (DateTime.Now + k.Left).ToString("t"), "G-Notch was not running."); } return; }
        Mode = k.Mode; OnBreak = k.OnBreak; Left = k.Left; Elapsed = k.Elapsed; Total = k.Total; Rounds = k.Rounds; if (Mode == Kind.Stopwatch) Laps.AddRange(ReadLaps(Settings.Get("focus.laps", ""), Elapsed)); if (k.Running) Go(); else Fire();
    }

    static void Tick()
    {
        var now = DateTime.UtcNow; var dt = now - last; last = now; bool skipped = Left <= TimeSpan.FromMilliseconds(1);   // Skip() leaves just that much
        if (Mode == Kind.Stopwatch) { Elapsed += dt; Fire(); return; }
        Left -= dt;
        if (Left > TimeSpan.Zero) { Fire(); return; }
        System.Media.SystemSounds.Asterisk.Play();
        if (Mode == Kind.Pomodoro)
        {
            if (!OnBreak) { Rounds++; if (!skipped) { Treats.Give("focus " + now.Ticks); Diary.Add((int)Math.Round(Total.TotalMinutes), 1, 0, 0, Subjects.Now); } Cards.Offer(); }
            OnBreak = !OnBreak; if (!OnBreak) Subjects.Round();
            Left = Total = TimeSpan.FromMinutes(OnBreak ? Settings.PomodoroBreak : Settings.PomodoroWork);
            Osd.Show("\uE916", OnBreak ? "Break time · " + Settings.PomodoroBreak + " min" : "Focus · round " + (Rounds + 1), -1);
        }
        else { Left = TimeSpan.Zero; Running = false; tick.Stop(); Osd.Show("\uE916", "Timer done", -1); }
        Keep(); Fire();
    }

    public static string Label()
    {
        var t = Mode == Kind.Stopwatch ? Elapsed : Left;
        return (t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") : ((int)t.TotalMinutes).ToString()) + ":" + t.Seconds.ToString("00");
    }

    internal static string Exact(TimeSpan t) { return (t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") : t.Minutes.ToString()) + ":" + t.Seconds.ToString("00") + "." + (t.Milliseconds / 10).ToString("00"); }
    static void Fire() { Changed.Each(); }
}

// Tasks (with optional reminder time), notes and today's water count, saved in germu-notch\data.
static class Today
{
    public class TaskItem { public string Text; public bool Done; public DateTime? At; public string For; public bool Reminded, Treated; }
    public static readonly List<TaskItem> Tasks = new List<TaskItem>();
    static readonly string TasksFile = Path.Combine(Settings.DataDir, "tasks.txt");
    static readonly string WaterFile = Path.Combine(Settings.DataDir, "water.txt");
    static readonly DispatcherTimer check = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };

    public static void Start()
    {
        Settings.Load(TasksFile, (l, late) => { Tasks.InsertRange(0, l.Select(Read).Where(t => t != null)); if (late) Save(); });
        check.Tick += (s, e) => Remind(); check.Start();
    }

    public static void Save()
    {
        foreach (var t in Tasks.Where(t => t.Done && !t.Treated)) { t.Treated = true; Treats.Give("task " + t.Text); }
        Settings.Write(TasksFile, Tasks.Select(Line));
    }
    // done, time, text, and for a topic the big day it belongs to (see Planner)
    internal static string Line(TaskItem t) { return (t.Done ? "1" : "0") + "\t" + (t.At.HasValue ? t.At.Value.ToString("s", CultureInfo.InvariantCulture) : "") + "\t" + t.Text.Replace("\t", " ").Replace("\n", " ") + (t.For != null ? "\t" + t.For : ""); }
    internal static TaskItem Read(string line)
    {
        var p = line.Split('\t'); if (p.Length < 3) return null; DateTime at; bool hasAt = DateTime.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out at);
        return new TaskItem { Done = p[0] == "1", Treated = p[0] == "1", At = hasAt ? at : (DateTime?)null, Text = p[2], For = p.Length > 3 && p[3].Length > 0 ? p[3] : null, Reminded = hasAt && at < DateTime.Now };
    }

    // "Call mom 18:30" -> reminder at 18:30 today (or tomorrow if that time has passed).
    public static TaskItem Add(string input) { var t = Parse(input, DateTime.Now); Tasks.Add(t); Save(); return t; }

    // also "call mom at 5 pm", "pay rent tomorrow at 9", "check the oven in 10 minutes"
    public static TaskItem Parse(string input, DateTime now)
    {
        var t = new TaskItem { Text = input.Trim() }; var o = RegexOptions.IgnoreCase; var m = Regex.Match(t.Text, @"^(.+?)\s+in\s+(\d{1,3}|an?|half an)\s*(min|mins|minutes?|h|hours?)$", o);
        if (m.Success) { string n = m.Groups[2].Value.ToLowerInvariant(); double x = n.StartsWith("half") ? .5 : n.StartsWith("a") ? 1 : int.Parse(n); t.Text = m.Groups[1].Value; t.At = now.AddMinutes(x * (char.ToLowerInvariant(m.Groups[3].Value[0]) == 'h' ? 60 : 1)); return t; }
        m = Regex.Match(t.Text, @"^(.+?)(?:\s+(tomorrow|today|tonight|(?:on |next )?(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)))?\s*(?<=\s)(@\s*|at\s+)?(\d{1,2})(?:[:.](\d{2}))?\s*(?:([ap])\.?m\.?)?(?:\s+(tomorrow|today|tonight|(?:on |next )?(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)))?$", o); if (!m.Success || !m.Groups[3].Success && !m.Groups[5].Success && !m.Groups[6].Success) return t;
        string day = (m.Groups[2].Value + m.Groups[7].Value).ToLowerInvariant(), half = m.Groups[6].Value.ToLowerInvariant(); int h = int.Parse(m.Groups[4].Value), min = m.Groups[5].Success ? int.Parse(m.Groups[5].Value) : 0; if (h > 23 || min > 59 || half.Length > 0 && (h < 1 || h > 12)) return t;
        if (half.Length > 0) h = h % 12 + (half == "p" ? 12 : 0); else if (day == "tonight" && h < 12) h += 12;
        var at = now.Date.AddHours(h).AddMinutes(min); int on = day.Length == 0 ? -1 : Array.FindIndex(Enum.GetNames(typeof(DayOfWeek)), x => day.EndsWith(x.ToLowerInvariant())); if (day == "tomorrow") at = at.AddDays(1); else if (on >= 0) { at = at.AddDays((on - (int)now.DayOfWeek + 7) % 7); if (at <= now) at = at.AddDays(7); } else if (at < now) at = at.AddHours(half.Length == 0 && !m.Groups[5].Success && h > 0 && h < 12 && at.AddHours(12) > now ? 12 : 24);   // "at 5", said at noon, is this afternoon
        t.Text = m.Groups[1].Value.Trim(); t.At = at; return t;
    }

    static void Remind()
    {
        foreach (var t in Tasks.Where(t => t.For == null && !t.Done && !t.Reminded && t.At.HasValue && t.At.Value <= DateTime.Now).ToList())
        {
            t.Reminded = true;
            System.Media.SystemSounds.Asterisk.Play();
            Osd.Show("\uE7ED", t.Text, -1);
        }
    }

    public static int Water
    {
        get
        {
            if (!File.Exists(WaterFile)) return 0;
            var p = File.ReadAllText(WaterFile).Split(' ');
            int n; return p.Length == 2 && p[0] == DateTime.Today.ToString("yyyy-MM-dd") && int.TryParse(p[1], out n) ? n : 0;
        }
        set { File.WriteAllText(WaterFile, DateTime.Today.ToString("yyyy-MM-dd") + " " + Math.Max(0, value)); if (value >= Settings.WaterGoal) Treats.Give("water"); }
    }
}

// Apps you used most recently (by which app window was in front), newest first; saved in data\recent.txt.
// The dock's right half shows these: open apps always, closed ones only while there is room.
static class RecentApps
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "recent.txt");
    public static readonly List<string> Order = File.Exists(File_) ? File.ReadAllLines(File_).Where(p => p.Length > 0).ToList() : new List<string>();

    // Returns true when the order changed.
    public static bool Touch(string exe)
    {
        if (exe == null) return false;
        if (Order.Count > 0 && string.Equals(Order[0], exe, StringComparison.OrdinalIgnoreCase)) return false;
        Order.RemoveAll(p => string.Equals(p, exe, StringComparison.OrdinalIgnoreCase));
        Order.Insert(0, exe);
        if (Order.Count > 40) Order.RemoveRange(40, Order.Count - 40);
        try { File.WriteAllLines(File_, Order); } catch (IOException) { }
        return true;
    }

    // Which apps the right half shows, left to right: recently used first; open apps are never dropped,
    // closed ones fill up to `max` icons; open apps never brought to the front yet go last.
    public static List<string> Pick(IList<string> order, ICollection<string> running, ICollection<string> pinned, int max, Func<string, bool> exists)
    {
        var cmp = StringComparer.OrdinalIgnoreCase;
        var list = new List<string>();
        foreach (var e in order)
        {
            if (pinned.Contains(e, cmp) || list.Contains(e, cmp)) continue;
            bool open = running.Contains(e, cmp);
            if (open || (list.Count < max && exists(e))) list.Add(e);
        }
        foreach (var r in running.OrderBy(x => x, cmp)) if (!pinned.Contains(r, cmp) && !list.Contains(r, cmp)) list.Add(r);
        return list;
    }
}

// Files parked on the notch. Only the paths are stored; the files stay where they are.
static class Shelf
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "shelf.txt");
    static readonly string[] saved = Settings.Lines(File_);
    public static List<string> Items = saved.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
    static List<string> away = saved.Where(Away).ToList();   // on a drive that isn't plugged in now: back at the next start with it
    internal static bool Away(string p) { return p.Length > 3 && !Directory.Exists(p.Substring(0, 3)); }
    public static event Action Changed;

    public static void Add(IEnumerable<string> paths)
    {
        foreach (var p in paths) if (!Items.Contains(p, StringComparer.OrdinalIgnoreCase)) Items.Add(p);
        Save(); Osd.Show("\uE7B8", "Shelf · " + Items.Count + (Items.Count == 1 ? " item" : " items"), -1);
    }
    public static void Put(string p) { Items.Remove(p); Items.Add(p); Save(); }   // without the words in the notch
    public static void Remove(string p) { Items.Remove(p); Save(); }
    public static void Clear() { Items.Clear(); away.Clear(); Save(); }
    static void Save() { Settings.Write(File_, Items.Concat(away.Except(Items))); Changed.Each(); }
}
