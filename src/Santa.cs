using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Santa travels with midnight: he starts where the 25th begins first and goes west with the night, one time zone an hour.
static class Santa
{
    static readonly Dictionary<double, string> Lands = new Dictionary<double, string> { { 14, "the islands of Kiribati" }, { 13, "New Zealand" }, { 12, "Fiji" }, { 11, "the Solomon Islands" }, { 10, "Australia" }, { 9, "Japan" }, { 8, "China and the Philippines" }, { 7, "Thailand and Vietnam" }, { 6, "Bangladesh" }, { 5.5, "India" }, { 5, "Pakistan" }, { 4, "the Emirates" }, { 3, "Kenya and Turkey" }, { 2, "Egypt and Finland" }, { 1, "Germany, France and Italy" }, { 0, "Britain and Portugal" }, { -1, "Cape Verde" }, { -2, "Greenland" }, { -3, "Brazil and Argentina" }, { -4, "the Caribbean" }, { -5, "New York" }, { -6, "Mexico and Chicago" }, { -7, "the Rocky Mountains" }, { -8, "California" }, { -9, "Alaska" }, { -10, "Hawaii" }, { -11, "Samoa" } };
    // how far ahead of UTC the clocks are where it strikes twelve now; null when he isn't out
    internal static double? Zone(DateTime utc) { double h = (utc - new DateTime(utc.Year, 12, 24)).TotalHours; return h < 10 || h > 35 ? (double?)null : 24 - h; }
    static string Long(TimeSpan t) { return t.TotalMinutes < 1 ? "a moment" : t.TotalHours < 1 ? (int)t.TotalMinutes + " min" : t.TotalHours < 48 ? (int)t.TotalHours + " h" + (t.Minutes > 0 ? " " + t.Minutes + " min" : "") : (int)t.TotalDays + " days"; }
    public static string Where(DateTime utc, DateTime here)
    {
        var z = Zone(utc); if (z == null) { var start = new DateTime(utc.Year, 12, 24, 10, 0, 0); if (utc > start) return "Santa is back at the North Pole, fast asleep"; return "Santa is loading the sleigh. He starts in " + Long(start - utc); }
        string land = Lands.OrderBy(p => Math.Abs(p.Key - z.Value)).First().Value; var mine = new DateTime(here.Year, 12, 25); return "Santa is over " + land + (here < mine ? ", with you in " + Long(mine - here) : here < mine.AddMinutes(45) ? ", and with you right now" : ". He has been with you");
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(where(?:'?s| is) santa|santa ?track(er)?|track santa)\\??$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE707", Text = Where(DateTime.UtcNow, DateTime.Now), Kind = "Watch him on the globe", Act = Standby.Santa }; }
}
