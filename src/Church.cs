using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// The Christian day and year: customary hours of prayer in three traditions, the feasts, and a verse for each day (King James Version, public domain).
// The hours are custom, not reckoned from the sun; a parish or monastery may keep others. Feasts by the Western calendar, Easter in the East on request.
static class Church
{
    public static readonly string[] Ways = { "Christian hours", "Catholic", "Syriac seven hours" }; public static int Way { get { return (int)Settings.Num("prayer.church", 0, 0, 3); } }   // 0: not chosen, else 1 to 3
    static readonly string[][] names = { new[] { "Morning prayer", "Third hour", "Midday prayer", "Ninth hour", "Evening prayer", "Night prayer" }, new[] { "Angelus", "Angelus at noon", "Hour of Mercy", "Evening Angelus", "Rosary", "Night prayer" }, new[] { "Midnight (Lilyo)", "Morning (Saphro)", "Third hour", "Sixth hour", "Ninth hour", "Evening (Ramsho)", "Night (Soutoro)" } };
    static readonly double[][] hours = { new[] { 6.0, 9, 12, 15, 18, 21 }, new[] { 6.0, 12, 15, 18, 19.5, 21 }, new[] { 0.0, 6, 9, 12, 15, 18, 21 } };
    public static string[] Names(int way) { return names[way - 1]; } public static double[] Hours(int way) { return hours[way - 1]; }
    // the next one after this hour; past the last it is tomorrow's first
    internal static int Next(double[] at, double now) { int i = Array.FindIndex(at, h => h > now); return i < 0 ? 0 : i; }

    public class Feast { public string Name; public DateTime Day; }
    // Easter in the East: reckoned by the old calendar, said in ours
    internal static DateTime EasterEast(int y) { int a = y % 4, b = y % 7, c = y % 19, d = (19 * c + 15) % 30, e = (2 * a + 4 * b - d + 34) % 7, m = (d + e + 114) / 31, n = (d + e + 114) % 31 + 1; return new DateTime(y, m, n).AddDays(13); }
    internal static List<Feast> Year(int y)
    {
        var e = TitleCard.Easter(y); var x = new DateTime(y, 12, 25); var advent = x.AddDays(-((int)x.DayOfWeek == 0 ? 7 : (int)x.DayOfWeek) - 21); Func<string, DateTime, Feast> f = (n, d) => new Feast { Name = n, Day = d };
        return new List<Feast> { f("Epiphany", new DateTime(y, 1, 6)), f("Ash Wednesday", e.AddDays(-46)), f("Palm Sunday", e.AddDays(-7)), f("Maundy Thursday", e.AddDays(-3)), f("Good Friday", e.AddDays(-2)), f("Easter", e), f("Ascension", e.AddDays(39)), f("Pentecost", e.AddDays(49)), f("Saint Thomas", new DateTime(y, 7, 3)), f("Assumption of Mary", new DateTime(y, 8, 15)), f("All Saints", new DateTime(y, 11, 1)), f("First Sunday of Advent", advent), f("Christmas", x) }.OrderBy(q => q.Day).ToList();
    }
    internal static List<Feast> Coming(DateTime day, int many) { return Year(day.Year).Concat(Year(day.Year + 1)).Where(f => f.Day >= day.Date).Take(many).ToList(); }
    internal static string When(DateTime day, DateTime today) { int n = (day - today.Date).Days; return n == 0 ? "today" : n == 1 ? "tomorrow" : n < 21 ? "in " + n + " days" : day.ToString("d MMMM"); }

    static readonly string[] verses = { "The LORD is my shepherd; I shall not want.|Psalm 23:1", "Be still, and know that I am God.|Psalm 46:10", "Rejoice evermore.|1 Thessalonians 5:16", "Pray without ceasing.|1 Thessalonians 5:17", "I can do all things through Christ which strengtheneth me.|Philippians 4:13", "For with God nothing shall be impossible.|Luke 1:37", "Blessed are the peacemakers: for they shall be called the children of God.|Matthew 5:9", "Blessed are the pure in heart: for they shall see God.|Matthew 5:8", "We love him, because he first loved us.|1 John 4:19", "Let all your things be done with charity.|1 Corinthians 16:14", "Thy word is a lamp unto my feet, and a light unto my path.|Psalm 119:105", "This is the day which the LORD hath made; we will rejoice and be glad in it.|Psalm 118:24", "Trust in the LORD with all thine heart; and lean not unto thine own understanding.|Proverbs 3:5", "A soft answer turneth away wrath: but grievous words stir up anger.|Proverbs 15:1", "In the beginning God created the heaven and the earth.|Genesis 1:1", "Come unto me, all ye that labour and are heavy laden, and I will give you rest.|Matthew 11:28", "Thou shalt love thy neighbour as thyself.|Matthew 22:39", "Casting all your care upon him; for he careth for you.|1 Peter 5:7", "If God be for us, who can be against us?|Romans 8:31", "Heaven and earth shall pass away, but my words shall not pass away.|Matthew 24:35", "The LORD is my light and my salvation; whom shall I fear?|Psalm 27:1", "Weeping may endure for a night, but joy cometh in the morning.|Psalm 30:5" };
    // its own words at Christmas and Easter, else one after the other
    internal static string[] Verse(DateTime d) { string v = d.Month == 12 && d.Day >= 24 && d.Day <= 26 ? "Glory to God in the highest, and on earth peace, good will toward men.|Luke 2:14" : d.Date == TitleCard.Easter(d.Year) ? "He is not here: for he is risen, as he said.|Matthew 28:6" : verses[(int)(d.Date - DateTime.MinValue).TotalDays % verses.Length]; return v.Split('|'); }

    public static IEnumerable<Orders.Order> Say(string q)
    {
        var today = DateTime.Today; Action<string> copy = s => { try { System.Windows.Clipboard.SetText(s); Osd.Show("\uE8C8", "Copied", -1); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy, try again", -1); } };
        if (Regex.IsMatch(q, "^(bible|bible verse|verse|verse of the day|daily verse)$", RegexOptions.IgnoreCase)) { var v = Verse(today); yield return new Orders.Order { Emoji = 0x1F4D6, Text = v[0], Kind = v[1] + ", Enter copies it", Act = () => copy(v[0] + " (" + v[1] + ")") }; }
        if (Regex.IsMatch(q, "^(church|church feasts?|feasts?|christian (feasts?|holidays)|next feast)$", RegexOptions.IgnoreCase)) foreach (var f in Coming(today, 6)) { var g = f; yield return new Orders.Order { Emoji = 0x26EA, Text = g.Name + ", " + When(g.Day, today), Kind = g.Day.ToString("dddd, d MMMM yyyy"), Act = () => copy(g.Name + ", " + g.Day.ToString("d MMMM yyyy")) }; }
        var m = Regex.Match(q, @"^(orthodox |eastern )?easter(?: (\d{4}))?$", RegexOptions.IgnoreCase); int y = today.Year; if (m.Success && (m.Groups[2].Length == 0 || int.TryParse(m.Groups[2].Value, out y) && y >= 1900 && y < 2100)) { bool east = m.Groups[1].Length > 0; Func<int, DateTime> of = n => east ? EasterEast(n) : TitleCard.Easter(n); if (m.Groups[2].Length == 0 && of(y) < today) y++; string d = of(y).ToString("dddd, d MMMM yyyy"); yield return new Orders.Order { Emoji = 0x1F54A, Text = d, Kind = east ? "Easter in the Eastern churches" : "Easter", Act = () => copy(d) }; }
    }
}
